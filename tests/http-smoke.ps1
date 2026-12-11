$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
$app = Join-Path $PSScriptRoot '../src/Cs2MusicStop/bin/Release/net10.0-windows10.0.19041.0/Cs2MusicStop.dll'
$arguments = '"{0}" --headless' -f $app
$origin = 'http://127.0.0.1:32123'

function Assert-Status($expected, $method, $route, $body = $null, $contentType = 'application/json', $hostHeader = $null) {
    $request = [System.Net.Http.HttpRequestMessage]::new($method, "$origin$route")
    try {
        $request.Headers.ConnectionClose = $true
        if ($null -ne $body) {
            $request.Content = [System.Net.Http.StringContent]::new($body, [System.Text.Encoding]::UTF8, $contentType)
        }
        if ($hostHeader) {
            $request.Headers.Host = $hostHeader
        }
        Write-Verbose "$method $route (expect HTTP $expected)."
        $response = $client.SendAsync($request).GetAwaiter().GetResult()
        try {
            if ([int]$response.StatusCode -ne $expected) {
                throw "$method $route returned $([int]$response.StatusCode), expected $expected."
            }
        }
        finally {
            $response.Dispose()
        }
    }
    finally {
        $request.Dispose()
    }
}

$handler = [System.Net.Http.HttpClientHandler]::new()
$handler.UseProxy = $false
$client = [System.Net.Http.HttpClient]::new($handler)
$client.Timeout = [TimeSpan]::FromSeconds(5)
$logs = Split-Path -Parent $app
$process = $null
try {
    $process = Start-Process -FilePath 'dotnet' -ArgumentList $arguments -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput (Join-Path $logs 'http-smoke.stdout.log') `
        -RedirectStandardError (Join-Path $logs 'http-smoke.stderr.log')
    Start-Sleep -Milliseconds 500
    $ready = $false
    for ($attempt = 0; $attempt -lt 30; $attempt++) {
        if ($process.HasExited) { throw "The utility exited with code $($process.ExitCode)." }
        try {
            Assert-Status 405 'GET' '/gsi'
            $ready = $true
            break
        }
        catch [System.Net.Http.HttpRequestException] {
            Start-Sleep -Milliseconds 200
        }
    }
    if (!$ready) { throw 'The loopback endpoint did not become ready.' }

    Assert-Status 404 'POST' '/missing' '{}'
    Assert-Status 400 'POST' '/gsi' '{"round":'
    Assert-Status 400 'POST' '/gsi' '{"round":[]}'
    Assert-Status 400 'POST' '/gsi' '{"round":{"phase":"\ud800"}}'
    Assert-Status 400 'POST' '/gsi' '{}' 'application/json' 'example.invalid:32123'
    Assert-Status 413 'POST' '/gsi' (' ' * 65537)
    Assert-Status 415 'POST' '/gsi' '{}' 'text/plain'
    Assert-Status 204 'POST' '/gsi' '{"round":{"phase":"live"}}'
    Assert-Status 204 'POST' '/gsi' '{"round":{"phase":"over"}}'
    Write-Output '10 HTTP checks passed.'
}
finally {
    if ($process) {
        if (!$process.HasExited) { $process.Kill(); $process.WaitForExit() }
        $process.Dispose()
    }
    $client.Dispose()
}
