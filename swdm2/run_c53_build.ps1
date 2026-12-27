Set-Location 'swdm2'
if (-not (Test-Path '.dtmp')) { New-Item -ItemType Directory -Path '.dtmp' | Out-Null }
$env:TMP = (Get-Item '.').FullName + '\.dtmp'
$env:TEMP = $env:TMP
& dotnet build Swdm2.sln -warnaserror 2>&1 | Tee-Object -FilePath 'out_c53_build.txt' | Out-Null
Write-Output ('BUILD_EXITCODE=' + $LASTEXITCODE)
