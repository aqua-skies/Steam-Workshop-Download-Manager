# ITAD probe 01 (steamnet-lead-v2) 2026-10-10
# Purpose: (task 1) real-key POST /games/overview/v2 country=CN vs US -> decide currency fallback;
#          (task 3 sample) GET /games/history/v2 since=now-30d country=CN.
# KEY DISCIPLINE: api_key is read from %LOCALAPPDATA%\SWDM\itad.key at runtime, sent only as the
# ITAD-API-Key request header. It is never echoed, logged, or written to any file.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$out = 'swdm2\docs\process\wave_2.1\itad_probe_01.txt'
$log = @()

$keyFile = Join-Path $env:LOCALAPPDATA 'SWDM\itad.key'
if (-not (Test-Path -LiteralPath $keyFile)) {
    $log += "ABORT key_file_missing path=$keyFile"
    ($log -join "`r`n") | Out-File -FilePath $out -Encoding utf8
    exit 1
}
$apiKey = $null
foreach ($ln in (Get-Content -LiteralPath $keyFile)) {
    if ($ln -match '^\s*api_key\s*=\s*(.+?)\s*$') { $apiKey = $Matches[1]; break }
}
if ([string]::IsNullOrEmpty($apiKey)) {
    $log += 'ABORT api_key_line_not_found'
    ($log -join "`r`n") | Out-File -FilePath $out -Encoding utf8
    exit 1
}
$log += 'key_loaded=true (sent as ITAD-API-Key header only; value never logged)'
# Host runs Windows PowerShell 5.1: no -NoProxy switch; force direct connection at the .NET layer
# (ITAD direct-reachable is a verified topology fact) and use basic parsing to avoid IE-engine prompts.
[System.Net.WebRequest]::DefaultWebProxy = $null
$useBasic = @{ UseBasicParsing = $true }

$gid = '018d937f-0a0e-7329-8025-9daca67610a4'   # app/4000 bridge uuid from predecessor lookup test
$base = 'https://api.isthereanydeal.com'
$hdr = @{ 'ITAD-API-Key' = $apiKey; 'Accept' = 'application/json' }

foreach ($c in 'CN','US') {
    # OpenAPI: body = bare JSON array of game ids; country is a QUERY parameter.
    $body = '["' + $gid + '"]'
    try {
        $r = Invoke-WebRequest -Uri "$base/games/overview/v2?country=$c" -Method POST -Headers $hdr `
            -ContentType 'application/json; charset=utf-8' -Body $body -TimeoutSec 40 @useBasic
        $log += "overview/v2 country=$c status=$($r.StatusCode) bytes=$($r.RawContentLength)"
        $n = [Math]::Min(700, $r.Content.Length)
        $log += "RAW[$c] $($r.Content.Substring(0, $n))"
    } catch {
        $log += "overview/v2 country=$c EXCEPTION $($_.Exception.Message)"
        try {
            $resp = $_.Exception.Response
            if ($resp) {
                $sr = New-Object System.IO.StreamReader($resp.GetResponseStream())
                $rb = $sr.ReadToEnd(); $sr.Close()
                $n2 = [Math]::Min(400, $rb.Length)
                $log += "ERRBODY[$c] $($rb.Substring(0, $n2))"
            }
        } catch { $log += "ERRBODY[$c] unreadable" }
    }
}

$since = [DateTimeOffset]::UtcNow.AddDays(-30).ToString('yyyy-MM-ddTHH:mm:ssZ')
try {
    $r2 = Invoke-WebRequest -Uri "$base/games/history/v2?id=$gid&country=CN&since=$since" `
        -Method GET -Headers $hdr -TimeoutSec 40 @useBasic
    $log += "history/v2 status=$($r2.StatusCode) bytes=$($r2.RawContentLength) since=$since (now-30d) PARAM=id"
    $n3 = [Math]::Min(900, $r2.Content.Length)
    $log += "RAWHIST $($r2.Content.Substring(0, $n3))"
} catch {
    $log += "history/v2 EXCEPTION $($_.Exception.Message) PARAM=id since=ISO-date"
    try {
        $resp2 = $_.Exception.Response
        if ($resp2) {
            $sr2 = New-Object System.IO.StreamReader($resp2.GetResponseStream())
            $rb2 = $sr2.ReadToEnd(); $sr2.Close()
            $n4 = [Math]::Min(400, $rb2.Length)
            $log += "ERRBODY-HIST $($rb2.Substring(0, $n4))"
        }
    } catch { $log += 'ERRBODY-HIST unreadable' }
}

($log -join "`r`n") | Out-File -FilePath $out -Encoding utf8
($log -join "`r`n")
