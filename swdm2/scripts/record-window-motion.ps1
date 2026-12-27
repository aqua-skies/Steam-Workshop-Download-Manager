#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$FFmpegPath,
    [string]$FFprobePath,
    [Parameter(Mandatory)][ValidateRange(1,2147483647)][int]$TargetPID,
    [Parameter(Mandatory)][string]$ExpectedExe,
    [Parameter(Mandatory)][string]$OutputFile,
    [ValidateRange(1,120)][int]$Seconds = 30,
    [switch]$ValidateOnly
)
$ErrorActionPreference = 'Stop'
$result = [ordered]@{ requestedAtUtc = [DateTime]::UtcNow.ToString('o'); pid = $TargetPID; expectedExe = $ExpectedExe; videoPath = $OutputFile; secondsLimit = $Seconds; maxCaptureFps = 60; independentFramesPerSecondGuaranteed = $false; validateOnly = [bool]$ValidateOnly; exitCode = $null; status = 'failed'; sourceDocumentation = @('https://ffmpeg.org/ffmpeg-filters.html#gfxcapture','https://www.ffmpeg.org/doxygen/8.1/vsrc__gfxcapture_8c_source.html'); ownedPopupCoverage = 'Separate owned windows may not be included.' }
$metadataPath = $null
$encoder = $null
function Assert-AbsoluteLiteralPath([string]$Value) {
    if (-not [IO.Path]::IsPathFullyQualified($Value) -or $Value.IndexOfAny([char[]]'*?[]') -ge 0) { throw "An absolute literal path is required: $Value" }
}
function Get-VerifiedTarget {
    $target = Get-Process -Id $TargetPID -ErrorAction Stop
    $target.Refresh()
    $exe = [IO.Path]::GetFullPath($target.Path)
    $started = $target.StartTime.ToUniversalTime().ToString('o')
    $handle = $target.MainWindowHandle.ToInt64()
    if (-not [StringComparer]::OrdinalIgnoreCase.Equals($exe, $script:expectedFull)) { throw 'Target executable path does not match.' }
    if ($handle -le 0) { throw 'Target has no nonzero main window handle.' }
    return @{ exe = $exe; started = $started; hwnd = $handle }
}
function New-EncoderProcess([string[]]$Arguments, [string]$Executable = $script:ffmpegFull) {
    $info = [Diagnostics.ProcessStartInfo]::new()
    $info.FileName = $Executable
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardInput = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    foreach ($argument in $Arguments) { $info.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $info
    if (-not $process.Start()) { throw 'Could not start FFmpeg.' }
    return $process
}
try {
    foreach ($value in @($FFmpegPath,$ExpectedExe,$OutputFile)) { Assert-AbsoluteLiteralPath $value }
    $ffmpegFull = [IO.Path]::GetFullPath($FFmpegPath)
    if (-not $FFprobePath) { $FFprobePath = Join-Path ([IO.Path]::GetDirectoryName($ffmpegFull)) 'ffprobe.exe' }
    Assert-AbsoluteLiteralPath $FFprobePath
    $ffprobeFull = [IO.Path]::GetFullPath($FFprobePath)
    if (-not (Test-Path -LiteralPath $ffprobeFull -PathType Leaf)) { throw 'FFprobe must exist to verify captured frames and duration.' }
    $expectedFull = [IO.Path]::GetFullPath($ExpectedExe)
    $outputFull = [IO.Path]::GetFullPath($OutputFile)
    if ([IO.Path]::GetExtension($outputFull) -ine '.mp4') { throw 'Output must be an .mp4 file.' }
    if (-not (Test-Path -LiteralPath $ffmpegFull -PathType Leaf) -or -not (Test-Path -LiteralPath $expectedFull -PathType Leaf)) { throw 'FFmpeg and target executable must exist.' }
    if (-not (Test-Path -LiteralPath ([IO.Path]::GetDirectoryName($outputFull)) -PathType Container)) { throw 'Output directory must already exist.' }
    $metadataPath = "$outputFull.json"
    foreach ($path in @($outputFull,$metadataPath,"$outputFull.log","$outputFull.validation.log")) { if (Test-Path -LiteralPath $path) { $metadataPath = $null; throw 'Output or evidence already exists; choose a fresh output path.' } }
    $result.videoPath = $outputFull
    $first = Get-VerifiedTarget
    $result.exe = $first.exe
    $result.processStartedAtUtc = $first.started
    $result.hwndDecimal = $first.hwnd.ToString([Globalization.CultureInfo]::InvariantCulture)
    $probe = New-EncoderProcess @('-hide_banner','-h','filter=gfxcapture')
    $probeOut = $probe.StandardOutput.ReadToEndAsync()
    $probeErr = $probe.StandardError.ReadToEndAsync()
    if (-not $probe.WaitForExit(15000)) { $probe.Kill(); throw 'FFmpeg filter validation timed out.' }
    $help = $probeOut.GetAwaiter().GetResult() + $probeErr.GetAwaiter().GetResult()
    [IO.File]::WriteAllText("$outputFull.validation.log", $help)
    if ($probe.ExitCode -ne 0 -or $help -notmatch '(?m)^Filter gfxcapture' -or $help -notmatch '\bhwnd\b') { throw 'FFmpeg gfxcapture with HWND is unavailable.' }
    $second = Get-VerifiedTarget
    if ($first.started -ne $second.started -or $first.hwnd -ne $second.hwnd) { throw 'Target identity changed during validation.' }
    if ($ValidateOnly) { $result.status = 'validated'; $result.exitCode = 0 }
    else {
        $filter = "gfxcapture=hwnd=$($result.hwndDecimal):max_framerate=60,hwdownload,format=bgra,setpts=PTS-STARTPTS,pad=ceil(iw/2)*2:ceil(ih/2)*2,format=yuv420p"
        $encoder = New-EncoderProcess @('-hide_banner','-n','-filter_complex',$filter,'-an','-t',$Seconds.ToString(),'-fps_mode','vfr','-c:v','libx264','-preset','ultrafast','-crf','18',$outputFull)
        $result.recordingStartedAtUtc = [DateTime]::UtcNow.ToString('o')
        $stdout = $encoder.StandardOutput.ReadToEndAsync()
        $stderr = $encoder.StandardError.ReadToEndAsync()
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $sentQuit = $false
        while (-not $encoder.WaitForExit(100)) {
            $quit = $false
            if (-not [Console]::IsInputRedirected -and [Console]::KeyAvailable) { $quit = [Console]::ReadKey($true).Key -eq [ConsoleKey]::Q }
            if (($quit -or $clock.Elapsed.TotalSeconds -ge $Seconds) -and -not $sentQuit) { $encoder.StandardInput.WriteLine('q'); $encoder.StandardInput.Flush(); $sentQuit = $true }
            if ($clock.Elapsed.TotalSeconds -gt ($Seconds + 15)) { $encoder.Kill(); throw 'Encoder did not finish within the bounded capture and finalization interval.' }
        }
        [IO.File]::WriteAllText("$outputFull.log", $stdout.GetAwaiter().GetResult() + $stderr.GetAwaiter().GetResult())
        $result.exitCode = $encoder.ExitCode
        if ($encoder.ExitCode -ne 0) { throw "FFmpeg failed with exit code $($encoder.ExitCode)." }
        if (-not (Test-Path -LiteralPath $outputFull) -or (Get-Item -LiteralPath $outputFull).Length -eq 0) { throw 'FFmpeg produced no video.' }
        $inspection = New-EncoderProcess -Executable $ffprobeFull -Arguments @('-v','error','-show_entries','format=duration:stream=nb_frames,width,height','-of','json',$outputFull)
        try {
            $inspectionOut = $inspection.StandardOutput.ReadToEndAsync()
            $inspectionErr = $inspection.StandardError.ReadToEndAsync()
            if (-not $inspection.WaitForExit(10000)) { $inspection.Kill(); throw 'Captured video inspection timed out.' }
            if ($inspection.ExitCode -ne 0) { throw ('Captured video inspection failed: ' + $inspectionErr.GetAwaiter().GetResult()) }
            $video = $inspectionOut.GetAwaiter().GetResult() | ConvertFrom-Json
            $result.videoDurationSeconds = [double]::Parse($video.format.duration, [Globalization.CultureInfo]::InvariantCulture)
            $result.videoFrameCount = [long]$video.streams[0].nb_frames
            $result.videoWidth = $video.streams[0].width
            $result.videoHeight = $video.streams[0].height
            if ($result.videoFrameCount -lt 2 -or $result.videoDurationSeconds -lt 0.1) { throw 'Capture contains no usable motion interval.' }
        }
        finally { $inspection.Dispose() }
        $result.status = 'recorded'
    }
}
catch {
    $result.error = $_.Exception.Message
    if ($null -eq $result.exitCode -or $result.exitCode -eq 0) { $result.exitCode = 1 }
    Write-Warning $result.error
}
finally {
    if ($encoder) {
        if (-not $encoder.HasExited) { $encoder.Kill(); $encoder.WaitForExit() }
        if ($stdout -and $stderr) { [IO.File]::WriteAllText("$outputFull.log", $stdout.GetAwaiter().GetResult() + $stderr.GetAwaiter().GetResult()) }
        $result.encoderExitCode = $encoder.ExitCode
        $encoder.Dispose()
    }
    $result.finishedAtUtc = [DateTime]::UtcNow.ToString('o')
    if ($metadataPath) { [IO.File]::WriteAllText($metadataPath, ($result | ConvertTo-Json -Depth 5)) }
}
exit $result.exitCode
