# ITAD rate-limit re-verification v03 (steamnet-lead-v2). Fresh window after the 01:45 429
# (Retry-After=203s, reset ~01:48:30; now ~01:50). One clean sequential run to first non-200.
# Purpose: confirm the fresh-window request cap that contradicts the documented 1000/5min
# (probe_02 hit 429 at request #137). STOP at first failure, never retry after 429.
# KEY DISCIPLINE: loaded from %LOCALAPPDATA%\SWDM\itad.key at runtime, sent as header only.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[System.Net.ServicePointManager]::SecurityProtocol = [System.Net.SecurityProtocolType]::Tls12
[System.Net.WebRequest]::DefaultWebProxy = $null

$keyFile = Join-Path $env:LOCALAPPDATA 'SWDM\itad.key'
$apiKey = $null
foreach ($ln in (Get-Content -LiteralPath $keyFile)) {
    if ($ln -match '^\s*api_key\s*=\s*(.+?)\s*$') { $apiKey = $Matches[1]; break }
}
$out = 'swdm2\docs\process\wave_2.1\itad_ratelimit_03.txt'
$log = @()
if ([string]::IsNullOrEmpty($apiKey)) {
    $log += 'ABORT key_missing'
    ($log -join "`r`n") | Out-File -FilePath $out -Encoding utf8
    exit 1
}

$gid = '018d937f-0a0e-7329-8025-9daca67610a4'
$uri = 'https://api.isthereanydeal.com/games/overview/v2?country=US'
$body = '["' + $gid + '"]'

$n = 0; $stop = $false; $t0 = [DateTime]::Now; $latencies = New-Object System.Collections.Generic.List[double]
while ($n -lt 300 -and -not $stop) {
    $t1 = [DateTime]::Now
    try {
        Invoke-WebRequest -Uri $uri -Method POST -Headers @{ 'ITAD-API-Key' = $apiKey; 'Accept' = 'application/json' } `
            -ContentType 'application/json; charset=utf-8' -Body $body -TimeoutSec 30 -UseBasicParsing | Out-Null
        $latencies.Add(([DateTime]::Now - $t1).TotalSeconds)
        $n++
    } catch {
        $stop = $true
        $fail = @{ where='sequential'; index=$n; message=$_.Exception.Message; status=$null; retryAfter=$null }
        try {
            $resp = $_.Exception.Response
            if ($resp) {
                $fail.status = [int]$resp.StatusCode
                try { $fail.retryAfter = [string]$resp.Headers['Retry-After'] } catch {}
            }
        } catch {}
        $log += "FIRST-FAILURE $($_.Exception.Message) status=$($fail.status) retryAfter=$($fail.retryAfter) index=$($fail.index)"
    }
}
$el = ([DateTime]::Now - $t0).TotalSeconds
$latUs = ($latencies | Sort-Object)[[math]::Floor($latencies.Count / 2)]
$log += "run done: count=$n elapsedSec=$([math]::Round($el,1)) avgRps=$([math]::Round($n/[math]::Max($el,0.001),2)) medianLatSec=$([math]::Round($latUs,3)) failed=$stop"
($log -join "`r`n") | Out-File -FilePath $out -Encoding utf8
($log -join "`r`n")
