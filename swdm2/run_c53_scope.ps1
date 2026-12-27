Set-Location 'swdm2'
if (-not (Test-Path '.dtmp')) { New-Item -ItemType Directory -Path '.dtmp' | Out-Null }
$env:TMP = (Get-Item '.').FullName + '\.dtmp'
$env:TEMP = $env:TMP
& dotnet build tests\CoreTestsDriver\CoreTestsDriver.csproj -warnaserror 2>&1 | Tee-Object -FilePath 'out_c53_scope.txt' | Out-Null
Write-Output ('SCOPE_BUILD_EXITCODE=' + $LASTEXITCODE)
