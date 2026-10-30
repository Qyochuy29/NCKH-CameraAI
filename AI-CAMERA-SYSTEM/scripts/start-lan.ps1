param([string]$Address)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
if (!$Address) {
    $Address = Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway } |
        ForEach-Object { $_.IPv4Address.IPAddress } | Select-Object -First 1
}
$parsed = $null
if (![System.Net.IPAddress]::TryParse($Address, [ref]$parsed) -or
    $parsed.AddressFamily -ne [System.Net.Sockets.AddressFamily]::InterNetwork) {
    throw 'Specify the PC LAN IPv4 address with -Address.'
}
. (Join-Path $PSScriptRoot 'start-native.ps1')
$python = Join-Path $projectRoot 'ai-service/.venv/Scripts/python.exe'
& $python (Join-Path $PSScriptRoot 'create-lan-cert.py') $Address
if ($LASTEXITCODE -ne 0) { throw 'Certificate creation failed.' }
$tlsDir = Join-Path $projectRoot 'tmp/native/lan-tls'
$logDir = Join-Path $projectRoot 'logs/native'
$env:VITE_HTTPS_CERT = Join-Path $tlsDir 'server.crt'
$env:VITE_HTTPS_KEY = Join-Path $tlsDir 'server.key'
$node = (Get-Command node -ErrorAction Stop).Source
Start-NativeProcess 'frontend-lan' 3443 $node @('node_modules/vite/bin/vite.js', '--host', $Address, '--port', '3443', '--strictPort') (Join-Path $projectRoot 'frontend')
$publicDir = Join-Path $tlsDir 'public'
Start-NativeProcess 'lan-certificate' 3080 $python @('-m', 'http.server', '3080', '--bind', $Address, '--directory', ('"' + $publicDir + '"')) $projectRoot
Write-Host "Laptop web: https://$($Address):3443"
Write-Host "Laptop CA download: http://$($Address):3080/ai-camera-root-ca.crt"
