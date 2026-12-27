# ITAD rate-limit calibration v02 (steamnet-lead-v2, task 2 of onboarding live tasks)
# Progressive pressure against POST /games/overview/v2 with the REAL key (anonymous does
# not consume quota): sequential burst -> concurrent batches. STOPS at the FIRST non-200
# and never retries afterwards (bypassing the limit risks a ban; we only probe once).
# KEY DISCIPLINE: api_key is read from %LOCALAPPDATA%\SWDM\itad.key at runtime and sent
# only as the ITAD-API-Key header. Never echoed, never written to a file.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$log = @()
$state = @{ step='init'; at=[datetime]::Now.ToString('o'); completed=$false }
$log += ($state | ConvertTo-Json -Compress -Depth 4)

[System.Net.ServicePointManager]::SecurityProtocol = [System.Net.SecurityProtocolType]::Tls12

$keyFile = Join-Path $env:LOCALAPPDATA 'SWDM\itad.key'
$apiKey = $null
foreach ($ln in (Get-Content -LiteralPath $keyFile)) {
    if ($ln -match '^\s*api_key\s*=\s*(.+?)\s*$') { $apiKey = $Matches[1]; break }
}
if ([string]::IsNullOrEmpty($apiKey)) {
    $state.step = 'aborted:key_missing'
    $log += ($state | ConvertTo-Json -Compress -Depth 4)
    ($log -join "`r`n") | Out-File -FilePath 'swdm2\docs\process\wave_2.1\itad_ratelimit_02.txt' -Encoding utf8
    exit 1
}
[System.Net.WebRequest]::DefaultWebProxy = $null   # ITAD is direct-reachable; avoid proxy auth prompts
$gid = '018d937f-0a0e-7329-8025-9daca67610a4'
$uri = 'https://api.isthereanydeal.com/games/overview/v2?country=US'
$body = '["' + $gid + '"]'

# --- Phase S: sequential burst, cap 300 or first failure ---
$stop = $false; $n = 0; $t0 = [DateTime]::Now
while ($n -lt 300 -and -not $stop) {
    try {
        Invoke-WebRequest -Uri $uri -Method POST -Headers @{ 'ITAD-API-Key' = $apiKey; 'Accept' = 'application/json' } `
            -ContentType 'application/json; charset=utf-8' -Body $body -TimeoutSec 30 -UseBasicParsing | Out-Null
        $n++
    } catch {
        $stop = $true
        $fail = @{ where='phaseS'; index=$n; message=$_.Exception.Message; status=$null; retryAfter=$null }
        try {
            $resp = $_.Exception.Response
            if ($resp) {
                $fail.status = [int]$resp.StatusCode
                try { $fail.retryAfter = [string]$resp.Headers['Retry-After'] } catch {}
                try { $fail.rawHeaders = ($resp.Headers | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join ';' } catch {}
            }
        } catch {}
        $state.firstFailure = $fail
    }
}
$elS = ([DateTime]::Now - $t0).TotalSeconds
$state.step = 'phaseS-done'
$state.phaseS = @{ count=$n; elapsedSec=[math]::Round($elS,1); avgRps=[math]::Round($n/[math]::Max($elS,0.001),2); failed=$stop }
if ($stop) { $state.completed=$true; $state.step='done:phaseS-first-failure' }
$log += ($state | ConvertTo-Json -Depth 5 -Compress)

# --- Phase P: concurrent batches (50/batch, 10 in flight structure via 50 tasks), cumulative cap 1500 ---
if (-not $stop) {
    Add-Type -AssemblyName System.Net.Http
    $client = New-Object System.Net.Http.HttpClient
    $client.Timeout = [TimeSpan]::FromSeconds(60)
    $client.DefaultRequestHeaders.Add('ITAD-API-Key', $apiKey)
    $cum = 0; $batch = 0
    while ($cum -lt 1500 -and -not $stop) {
        $tasks = New-Object 'System.Collections.Generic.List[System.Threading.Tasks.Task[System.Net.Http.HttpResponseMessage]]'
        for ($i = 0; $i -lt 50; $i++) {
            $content = New-Object System.Net.Http.StringContent($body, [System.Text.Encoding]::UTF8, 'application/json')
            $tasks.Add($client.PostAsync($uri, $content))
        }
        $tb = [DateTime]::Now
        try { [System.Threading.Tasks.Task]::WaitAll($tasks.ToArray()) } catch { $log += 'WaitAll EXCEPTION ' + $_.Exception.Message }
        $elB = ([DateTime]::Now - $tb).TotalSeconds
        $statuses = @{}; $firstFailBatch = $null
        foreach ($t in $tasks) {
            $cum++
            $code = -1
            try { $code = [int]$t.Result.StatusCode } catch { $code = -2 }
            if (-not $statuses.ContainsKey($code)) { $statuses[$code] = 0 }
            $statuses[$code]++
            if ($code -ne 200 -and -not $firstFailBatch) {
                $firstFailBatch = @{ index=$cum; status=$code; retryAfter=$null }
                try { $firstFailBatch.retryAfter = [string]$t.Result.Headers['Retry-After'] } catch {}
            }
        }
        $batch++
        $state.phaseP = @{ batch=$batch; cumulative=$cum; batchElapsedSec=[math]::Round($elB,1); statuses=$statuses }
        $state.step = "phaseP-batch$batch"
        $log += ($state | ConvertTo-Json -Depth 5 -Compress)
        if ($firstFailBatch) {
            $stop = $true; $state.completed=$true; $state.step="done:phaseP-batch$batch-first-failure"
            $state.firstFailure = @{ where="phaseP-batch$batch"; index=$firstFailBatch.index; status=$firstFailBatch.status; retryAfter=$firstFailBatch.retryAfter }
        } elseif ($batch % 2 -eq 0) { Start-Sleep -Seconds 2 }
    }
    if (-not $stop) { $state.completed=$true; $state.step='done:no-failure-within-cap' }
}

$state.finishedAt = [datetime]::Now.ToString('o')
$log += ($state | ConvertTo-Json -Depth 5 -Compress)
($log -join "`r`n") | Out-File -FilePath 'swdm2\docs\process\wave_2.1\itad_ratelimit_02.txt' -Encoding utf8
