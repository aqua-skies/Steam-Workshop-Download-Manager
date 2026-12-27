# Read-only version guard. Compatible with Windows PowerShell 5.1 and PowerShell 7.
[CmdletBinding()]
param(
    [string]$RepoRoot = (Join-Path $PSScriptRoot '..\..'),
    [string]$ExpectedVersion = '2.1.0',
    [ValidateSet('Audit', 'Release')][string]$Mode = 'Audit'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$checks = New-Object 'System.Collections.Generic.List[object]'
function Add-Check([string]$Name, [bool]$Passed, [string]$Detail) {
    $checks.Add([pscustomobject]@{ Check = $Name; Passed = $Passed; Detail = $Detail })
}
function Invoke-ReadOnlyGit([string[]]$GitArguments) {
    # Do not print paths, status entries, stderr, logs, or configuration.
    $output = @(& git --no-optional-locks -C $script:root @GitArguments 2>$null)
    $code = $LASTEXITCODE
    [pscustomobject]@{ Code = $code; Lines = $output }
}

$validExpected = $ExpectedVersion -cmatch '^\d+\.\d+\.\d+$'
Add-Check 'ExpectedVersion' $validExpected 'Expected version must be major.minor.patch.'
$root = $null
try {
    $base = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
    if ([IO.Path]::IsPathRooted($RepoRoot)) { $root = [IO.Path]::GetFullPath($RepoRoot) }
    else { $root = [IO.Path]::GetFullPath((Join-Path $base $RepoRoot)) }
    Add-Check 'RepoDirectory' (Test-Path -LiteralPath $root -PathType Container) 'Repository directory must exist.'
} catch { Add-Check 'RepoDirectory' $false 'Repository path could not be resolved.' }

$version = $null
$assembly = $null
$file = $null
try {
    if (-not $root) { throw 'Missing root' }
    $propsPath = Join-Path $root 'swdm2\Directory.Build.props'
    $xml = New-Object System.Xml.XmlDocument
    $xml.XmlResolver = $null
    $settings = New-Object System.Xml.XmlReaderSettings
    $settings.DtdProcessing = [System.Xml.DtdProcessing]::Prohibit
    $settings.XmlResolver = $null
    $reader = [System.Xml.XmlReader]::Create($propsPath, $settings)
    try { $xml.Load($reader) } finally { $reader.Dispose() }
    foreach ($name in @('Version', 'AssemblyVersion', 'FileVersion')) {
        $nodes = @($xml.SelectNodes('/Project/PropertyGroup/' + $name))
        if ($nodes.Count -ne 1) { throw 'Expected exactly one version property' }
        Set-Variable -Name (@{Version='version'; AssemblyVersion='assembly'; FileVersion='file'}[$name]) -Value $nodes[0].InnerText.Trim()
    }
    Add-Check 'PropsReadable' $true 'Exactly one of each version property was read.'
} catch { Add-Check 'PropsReadable' $false 'Props missing, malformed, unsafe XML, or duplicate/missing version properties.' }
Add-Check 'Version' ($validExpected -and $version -ceq $ExpectedVersion) 'Product Version must equal ExpectedVersion.'
$numericVersion = if ($validExpected) { $ExpectedVersion + '.0' } else { $null }
Add-Check 'AssemblyVersion' ($validExpected -and $assembly -ceq $numericVersion) 'AssemblyVersion must equal ExpectedVersion.0.'
Add-Check 'FileVersion' ($validExpected -and $file -ceq $numericVersion) 'FileVersion must equal ExpectedVersion.0.'
foreach ($entry in @(@('Version', $version), @('AssemblyVersion', $assembly), @('FileVersion', $file))) {
    $safeValue = if ($entry[1] -cmatch '^\d+\.\d+\.\d+(?:\.\d+)?$') { $entry[1] } else { '(missing or invalid)' }
    Write-Output ('Observed {0}={1}' -f $entry[0], $safeValue)
}
try {
    if (-not $root) { throw 'Missing root' }
    $changelog = [IO.File]::ReadAllText((Join-Path $root 'swdm2\CHANGELOG.md'))
    $found = $validExpected -and [regex]::IsMatch($changelog, '(?m)^##\s+\[' + [regex]::Escape($ExpectedVersion) + '\](?:\s|$)')
    Add-Check 'ChangelogSection' $found 'CHANGELOG must contain an exact level-two [ExpectedVersion] heading.'
} catch { Add-Check 'ChangelogSection' $false 'CHANGELOG could not be read.' }

$repoOk = $false
$head = $null
try {
    if (-not $root) { throw 'Missing root' }
    $repo = Invoke-ReadOnlyGit @('rev-parse', '--show-toplevel')
    $repoOk = $repo.Code -eq 0 -and $repo.Lines.Count -eq 1 -and
        [string]::Equals([IO.Path]::GetFullPath([string]$repo.Lines[0]).TrimEnd('\','/'), $root.TrimEnd('\','/'), [StringComparison]::OrdinalIgnoreCase)
    Add-Check 'GitRepository' $repoOk 'RepoRoot must be the Git worktree root; Git must be available.'
} catch { Add-Check 'GitRepository' $false 'Git unavailable or repository could not be read.' }
if ($repoOk) {
    try {
        $result = Invoke-ReadOnlyGit @('rev-parse', '--verify', 'HEAD^{commit}')
        if ($result.Code -eq 0 -and $result.Lines.Count -eq 1 -and $result.Lines[0] -match '^[0-9a-fA-F]{40,64}$') { $head = [string]$result.Lines[0] }
        Add-Check 'HeadCommit' ([bool]$head) $(if ($head) { 'HEAD=' + $head } else { 'HEAD commit could not be resolved.' })
    } catch { Add-Check 'HeadCommit' $false 'HEAD commit could not be resolved.' }
    try {
        if (-not $validExpected) { throw 'Invalid expected version' }
        $tag = Invoke-ReadOnlyGit @('rev-parse', '--verify', ('refs/tags/v' + $ExpectedVersion + '^{commit}'))
        $tagFound = $tag.Code -eq 0 -and $tag.Lines.Count -eq 1 -and $tag.Lines[0] -match '^[0-9a-fA-F]{40,64}$'
        Add-Check 'LocalTagExists' $tagFound 'Local vExpectedVersion tag must resolve to a commit (no fetch).'
        Add-Check 'LocalTagMatchesHead' ($tagFound -and [bool]$head -and $tag.Lines[0] -ceq $head) 'Local version tag must point to current HEAD; annotated tags are peeled.'
    } catch {
        Add-Check 'LocalTagExists' $false 'Local tag lookup failed or ExpectedVersion is invalid.'
        Add-Check 'LocalTagMatchesHead' $false 'Local tag and HEAD could not be compared.'
    }
    try {
        $status = Invoke-ReadOnlyGit @('status', '--porcelain=v1', '--untracked-files=all', '--ignore-submodules=none')
        Add-Check 'WorktreeClean' ($status.Code -eq 0 -and $status.Lines.Count -eq 0) 'Index and worktree must be clean, including untracked files and submodules; ignored files are excluded.'
    } catch { Add-Check 'WorktreeClean' $false 'Git status failed.' }
} else {
    foreach ($name in @('HeadCommit', 'LocalTagExists', 'LocalTagMatchesHead', 'WorktreeClean')) {
        Add-Check $name $false 'Not checked: repository unavailable or RepoRoot is not its root.'
    }
}
foreach ($check in $checks) {
    $label = if ($check.Passed) { 'PASS' } else { 'FAIL' }
    Write-Output ('[{0}] {1}: {2}' -f $label, $check.Check, $check.Detail)
}
$ready = @($checks | Where-Object { -not $_.Passed }).Count -eq 0
Write-Output ('VersionGuard: ' + $(if ($ready) { 'Ready' } else { 'NotReady' }))
Write-Output 'Scope: version guard only; no build, GUI, regression, packaging, or full release acceptance is established.'
if ($Mode -eq 'Release' -and -not $ready) { exit 1 }
exit 0
