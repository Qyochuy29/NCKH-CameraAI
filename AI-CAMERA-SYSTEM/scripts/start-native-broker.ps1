$ErrorActionPreference = 'Stop'
if (Get-NetTCPConnection -State Listen -LocalPort 5672 -ErrorAction SilentlyContinue) {
    Write-Host 'AMQP already has a listener on port 5672; leaving it running.'
    return
}
$projectRoot = Split-Path -Parent $PSScriptRoot
$settings = @{}
foreach ($line in Get-Content (Join-Path $projectRoot '.env')) {
    if ($line -match '^([A-Z][A-Z0-9_]*)=([^#\r\n]*)') {
        $settings[$matches[1]] = $matches[2].Trim()
    }
}
$broker = Join-Path $projectRoot 'tmp/native/rabbitmq_server-4.4.0/sbin/rabbitmq-server.bat'
if (!(Test-Path -LiteralPath $broker)) { throw 'The native RabbitMQ archive has not been installed.' }
$env:ERLANG_HOME = Join-Path $env:ProgramFiles 'Erlang OTP'
if (!(Test-Path -LiteralPath (Join-Path $env:ERLANG_HOME 'bin/erl.exe'))) { throw 'Erlang OTP is not installed.' }
$env:RABBITMQ_BASE = Join-Path $projectRoot 'tmp/native/rabbit-state'
New-Item -ItemType Directory -Path $env:RABBITMQ_BASE -Force | Out-Null
$env:RABBITMQ_CONFIG_FILE = Join-Path $env:RABBITMQ_BASE 'rabbitmq.conf'
$env:RABBITMQ_NODENAME = 'ai_camera@localhost'
$env:ERL_EPMD_ADDRESS = '127.0.0.1'
$env:RABBITMQ_SERVER_ADDITIONAL_ERL_ARGS = '+S 2:2'
$config = @(
    'listeners.tcp.default = 127.0.0.1:5672',
    "default_user = $($settings['RABBITMQ_USER'])",
    "default_pass = $($settings['RABBITMQ_PASSWORD'])",
    "default_vhost = $($settings['RABBITMQ_VHOST'])"
)
[IO.File]::WriteAllLines($env:RABBITMQ_CONFIG_FILE, $config, (New-Object Text.UTF8Encoding($false)))
& $broker -detached
if ($LASTEXITCODE -ne 0) { throw 'RabbitMQ did not start; inspect tmp/native/rabbit-state/log.' }
Write-Host 'RabbitMQ startup requested on 127.0.0.1:5672.'
