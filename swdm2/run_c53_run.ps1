Set-Location 'swdm2'
if (-not (Test-Path '.dtmp')) { New-Item -ItemType Directory -Path '.dtmp' | Out-Null }
$env:TMP = (Get-Item '.').FullName + '\.dtmp'
$env:TEMP = $env:TMP
& dotnet run --project tests/CoreTestsDriver 2>&1 | Tee-Object -FilePath 'out_c53.txt' | Out-Null
Write-Output ('RUN_EXITCODE=' + $LASTEXITCODE)
