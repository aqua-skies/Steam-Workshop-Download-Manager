# Local publish + Velopack packaging only. No tool install, app install or upload.
# ASCII-only for Windows PowerShell 5.1. See docs/packaging_2.0.md.
[CmdletBinding()]
param(
    [string]$Version,
    [switch]$Baseline,
    [string]$PackId = 'Swdm2',
    [string]$MainExe = 'Swdm2.App.exe',
    [string]$RepoRoot = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)),
    [string]$VpkDll,
    [string]$OutputRoot
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Get-NormalizedPath([string]$Path, [string]$BasePath) {
    if ([string]::IsNullOrWhiteSpace($Path)) { throw 'An empty path is not allowed.' }
    if (-not [IO.Path]::IsPathRooted($Path)) { $Path = Join-Path $BasePath $Path }
    return [IO.Path]::GetFullPath($Path).TrimEnd([IO.Path]::DirectorySeparatorChar)
}

function Assert-ContainedPath([string]$Path, [string]$ParentPath) {
    $prefix = $ParentPath.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    if (-not ($Path.Equals($ParentPath, [StringComparison]::OrdinalIgnoreCase) -or
        $Path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase))) {
        throw "Path must stay inside '$ParentPath': $Path"
    }
}

function Assert-WorkspacePath([string]$Path) {
    Assert-ContainedPath $Path $script:WorkspaceRoot
    # Reject existing junctions/symlinks, including an ancestor of a new target.
    $current = $Path
    while ($true) {
        if (Test-Path -LiteralPath $current) {
            $item = Get-Item -LiteralPath $current -Force
            if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
                throw "Workspace targets cannot traverse a reparse point: $current"
            }
        }
        if ($current.Equals($script:WorkspaceRoot, [StringComparison]::OrdinalIgnoreCase)) { break }
        $current = Split-Path -Parent $current
    }
}

function New-RunDirectory([string]$Path) {
    Assert-ContainedPath $Path $script:RunRoot
    Assert-WorkspacePath $Path
    if (Test-Path -LiteralPath $Path) { throw "Refusing to reuse an existing run directory: $Path" }
    [void](New-Item -ItemType Directory -Path $Path)
}

function Assert-VelopackVersion([string]$Path) {
    $toolVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo($Path).ProductVersion
    if ($toolVersion -notmatch '^1\.2\.161(?:\+[0-9A-Za-z.-]+)?$') {
        throw "Velopack 1.2.161 is required; found '$toolVersion' at $Path"
    }
}

function Assert-CleanPayload([string]$Path) {
    $invalid = @()
    foreach ($item in Get-ChildItem -LiteralPath $Path -Recurse -Force) {
        Assert-ContainedPath $item.FullName $Path
        if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
            throw "Published payload contains a reparse point: $($item.FullName)"
        }
        $relative = $item.FullName.Substring($Path.Length + 1)
        $forbiddenDirectory = $relative -match '(?i)(^|[\\/])(tests?|testartifacts|testresults|[^\\/]*cache[^\\/]*|logs?|steamcmd|steamapps|downloads)([\\/]|$)'
        $forbiddenFile = -not $item.PSIsContainer -and (
            $item.Name -match '(?i)^(config\.json|credentials(?:\..*)?|swdm2\.portable|portable\.marker)$' -or
            $item.Name -match '(?i)\.(portable|pdb|log|tmp|bak|cache|db|sqlite3?|trx|coverage|cs|csproj|sln|ps1)$' -or
            $item.Name -match '(?i)(testhost|testplatform|xunit|nunit|mstest|flaui|coverlet|tests?[.]|uitests)' -or
            $item.Name -match '(?i)(cache|credentials?|logs?).*\.(json|bin|dat|xml|txt)$'
        )
        if ($forbiddenDirectory -or $forbiddenFile) { $invalid += $relative }
    }
    if ($invalid.Count -gt 0) {
        throw ("Refusing to package runtime data or test files:`n" + ($invalid -join "`n"))
    }
}

$WorkspaceRoot = Get-NormalizedPath $RepoRoot (Get-Location).Path
Assert-WorkspacePath $WorkspaceRoot
$ProductRoot = Get-NormalizedPath 'swdm2' $WorkspaceRoot
$Project = Get-NormalizedPath 'src\Swdm2.App\Swdm2.App.csproj' $ProductRoot
$Props = Get-NormalizedPath 'Directory.Build.props' $ProductRoot
foreach ($path in @($Project, $Props)) {
    Assert-WorkspacePath $path
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Workspace source missing: $path" }
}

[xml]$versionProps = Get-Content -LiteralPath $Props -Raw
$sourceVersionNode = $versionProps.SelectSingleNode('/Project/PropertyGroup/Version')
if ($null -eq $sourceVersionNode) { throw "Version is missing in $Props" }
$SourceVersion = $sourceVersionNode.InnerText.Trim()
if ([string]::IsNullOrWhiteSpace($Version)) { $Version = $SourceVersion }
if ($Version -notmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?$') {
    throw "Version must be major.minor.patch, optionally followed by a prerelease label: $Version"
}
$versionParts = @([int]$Matches[1], [int]$Matches[2], [int]$Matches[3])
if (@($versionParts | Where-Object { $_ -gt 65534 }).Count -gt 0) { throw 'Assembly version components must be <= 65534.' }
$BinaryVersion = '{0}.{1}.{2}.0' -f $versionParts[0], $versionParts[1], $versionParts[2]
$PackTitle = 'SWDM {0}.{1} - Steam Workshop Download Manager' -f $versionParts[0], $versionParts[1]
if ($PackId -notmatch '^[A-Za-z][A-Za-z0-9._-]*$') { throw "Invalid PackId: $PackId" }
if ([IO.Path]::GetFileName($MainExe) -cne $MainExe -or $MainExe -notmatch '^[A-Za-z0-9._-]+\.exe$') {
    throw 'MainExe must be an executable filename, without a directory.'
}

[xml]$projectXml = Get-Content -LiteralPath $Project -Raw
$velopackReference = $projectXml.SelectSingleNode('/Project/ItemGroup/PackageReference[@Include="Velopack"]')
if ($null -eq $velopackReference -or $velopackReference.GetAttribute('Version') -ne '1.2.161') {
    throw 'The application must retain the pinned Velopack 1.2.161 dependency.'
}
if ([string]::IsNullOrWhiteSpace($VpkDll)) {
    $VpkDll = Join-Path $ProductRoot '.dtmp\vpk\ext2\tools\net8.0\any\vpk.dll'
}
# VpkDll is read-only and may explicitly point outside this workspace.
$VpkDll = Get-NormalizedPath $VpkDll $WorkspaceRoot
if (-not (Test-Path -LiteralPath $VpkDll -PathType Leaf)) {
    throw "vpk.dll missing: $VpkDll. Supply -VpkDll for an existing vpk 1.2.161 tool; this script does not install tools."
}
Assert-VelopackVersion $VpkDll

$ArtifactsRoot = Get-NormalizedPath 'artifacts' $WorkspaceRoot
if ([string]::IsNullOrWhiteSpace($OutputRoot)) { $OutputRoot = $ArtifactsRoot }
$OutputRoot = Get-NormalizedPath $OutputRoot $WorkspaceRoot
Assert-ContainedPath $OutputRoot $ArtifactsRoot
Assert-WorkspacePath $OutputRoot
$channel = if ($Baseline) { 'win-baseline' } else { 'win' }
$runName = '{0}-{1}-{2}-{3}-{4}' -f $PackId, $Version, $channel,
    [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssZ'), [Guid]::NewGuid().ToString('N')
$RunRoot = Get-NormalizedPath $runName $OutputRoot
Assert-ContainedPath $RunRoot $ArtifactsRoot
Assert-WorkspacePath $RunRoot
if (Test-Path -LiteralPath $RunRoot) { throw "Run directory already exists: $RunRoot" }
[void](New-Item -ItemType Directory -Path $RunRoot)
$StagingRoot = Get-NormalizedPath 'staging' $RunRoot
$PublishDir = Get-NormalizedPath 'publish' $StagingRoot
$BuildRoot = Get-NormalizedPath 'build' $StagingRoot
$TempRoot = Get-NormalizedPath 'tmp' $StagingRoot
$PackageDir = Get-NormalizedPath 'packages' $RunRoot
foreach ($path in @($StagingRoot, $PublishDir, $BuildRoot, $TempRoot, $PackageDir)) { New-RunDirectory $path }

# Scope temp redirection to this invocation and preserve the caller's proxy.
$savedTemp = [Environment]::GetEnvironmentVariable('TEMP', 'Process')
$savedTmp = [Environment]::GetEnvironmentVariable('TMP', 'Process')
try {
    $env:TEMP = $TempRoot
    $env:TMP = $TempRoot
    Write-Host "-- publish current source: $PackId $Version (source version $SourceVersion) --"
    & dotnet publish $Project -c Release -r win-x64 --self-contained true `
        --artifacts-path $BuildRoot --output $PublishDir --nologo -v minimal `
        -p:PublishTrimmed=false -p:Version=$Version -p:AssemblyVersion=$BinaryVersion `
        -p:FileVersion=$BinaryVersion -p:InformationalVersion=$Version `
        -p:IncludeSourceRevisionInInformationalVersion=false -p:DebugType=None -p:DebugSymbols=false
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed: exit $LASTEXITCODE" }

    Assert-CleanPayload $PublishDir
    $exe = Get-NormalizedPath $MainExe $PublishDir
    $assembly = Get-NormalizedPath ([IO.Path]::ChangeExtension($MainExe, '.dll')) $PublishDir
    foreach ($required in @($exe, $assembly, (Join-Path $PublishDir 'coreclr.dll'),
        (Join-Path $PublishDir 'hostfxr.dll'), (Join-Path $PublishDir 'hostpolicy.dll'),
        (Join-Path $PublishDir 'PresentationFramework.dll'), (Join-Path $PublishDir 'appsettings.json'))) {
        if (-not (Test-Path -LiteralPath $required -PathType Leaf)) { throw "Required publish file missing: $required" }
    }
    Assert-VelopackVersion (Join-Path $PublishDir 'Velopack.dll')
    $productAssemblies = @(@((Get-Item -LiteralPath $assembly)) +
        @(Get-ChildItem -LiteralPath $PublishDir -Recurse -File -Filter 'Swdm2.*.dll') |
        Sort-Object -Property FullName -Unique)
    $verified = @()
    foreach ($file in @((Get-Item -LiteralPath $exe)) + $productAssemblies) {
        $fileInfo = [Diagnostics.FileVersionInfo]::GetVersionInfo($file.FullName)
        if ($fileInfo.FileVersion -ne $BinaryVersion -or $fileInfo.ProductVersion -ne $Version) {
            throw "Published file version mismatch: $($file.FullName): FileVersion=$($fileInfo.FileVersion), ProductVersion=$($fileInfo.ProductVersion); expected $BinaryVersion / $Version"
        }
        $assemblyVersion = $null
        if ($file.Extension -eq '.dll') {
            $assemblyVersion = [Reflection.AssemblyName]::GetAssemblyName($file.FullName).Version.ToString()
            if ($assemblyVersion -ne $BinaryVersion) { throw "AssemblyVersion mismatch: $($file.FullName): $assemblyVersion; expected $BinaryVersion" }
        }
        $verified += [pscustomobject]@{
            File = $file.FullName.Substring($PublishDir.Length + 1)
            AssemblyVersion = $assemblyVersion
            FileVersion = $fileInfo.FileVersion
            ProductVersion = $fileInfo.ProductVersion
            Sha256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
        }
    }

    $manifestPath = Get-NormalizedPath 'package-verification.json' $RunRoot
    Assert-WorkspacePath $manifestPath
    [pscustomobject]@{
        Version = $Version
        SourceVersion = $SourceVersion
        BinaryVersion = $BinaryVersion
        Runtime = 'win-x64'
        SelfContained = $true
        PublishTrimmed = $false
        Velopack = '1.2.161'
        Channel = $channel
        CreatedUtc = [DateTime]::UtcNow.ToString('o')
        SourceProject = $Project
        PublishDirectory = $PublishDir
        PackageDirectory = $PackageDir
        VerifiedFiles = $verified
    } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $manifestPath -Encoding UTF8

    # Only this fresh publish payload is packed; previous artifact directories are untouched.
    Write-Host "-- vpk pack: local packages only ($channel) --"
    Assert-CleanPayload $PublishDir
    & dotnet $VpkDll pack --packId $PackId --packVersion $Version --packDir $PublishDir `
        --mainExe $MainExe --packAuthors 'aqua-skies' `
        --packTitle $PackTitle `
        --channel $channel --delta none --outputDir $PackageDir
    if ($LASTEXITCODE -ne 0) { throw "vpk pack failed: exit $LASTEXITCODE" }
    Write-Host "-- local package directory: $PackageDir --"
    Get-ChildItem -LiteralPath $PackageDir -Recurse -File | Select-Object Name, Length, FullName
    Write-Host "-- version verification: $manifestPath --"
}
finally {
    [Environment]::SetEnvironmentVariable('TEMP', $savedTemp, 'Process')
    [Environment]::SetEnvironmentVariable('TMP', $savedTmp, 'Process')
}
