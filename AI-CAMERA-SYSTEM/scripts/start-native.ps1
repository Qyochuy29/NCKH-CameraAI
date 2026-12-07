$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$settings = @{}
foreach ($line in Get-Content (Join-Path $projectRoot '.env')) {
    if ($line -match '^([A-Z][A-Z0-9_]*)=([^#\r\n]*)') {
        $settings[$matches[1]] = $matches[2].Trim()
    }
}
$logDir = Join-Path $projectRoot 'logs/native'
New-Item -ItemType Directory -Path $logDir -Force | Out-Null

if (!(Get-NetTCPConnection -State Listen -LocalPort 5432 -ErrorAction SilentlyContinue)) {
    $pgCtl = Join-Path $projectRoot 'tmp/native/pgsql/bin/pg_ctl.exe'
    $pgData = Join-Path $projectRoot 'local-data/postgres'
    if (!(Test-Path -LiteralPath $pgCtl) -or !(Test-Path -LiteralPath (Join-Path $pgData 'PG_VERSION'))) {
        throw 'Start the PostgreSQL service or initialize the project-local PostgreSQL cluster first.'
    }
    & $pgCtl start -D $pgData -l (Join-Path $logDir 'postgres.log') -o '-h 127.0.0.1 -p 5432' -w -t 45
    if ($LASTEXITCODE -ne 0) { throw 'PostgreSQL did not start. See logs/native/postgres.log.' }
}

& (Join-Path $PSScriptRoot 'start-native-broker.ps1')
$brokerDeadline = (Get-Date).AddSeconds(45)
while (!(Get-NetTCPConnection -State Listen -LocalPort 5672 -ErrorAction SilentlyContinue)) {
    if ((Get-Date) -ge $brokerDeadline) { throw 'RabbitMQ did not open port 5672. See tmp/native/rabbit-state/log.' }
    Start-Sleep -Milliseconds 500
}

function Start-NativeProcess($name, $port, $executable, $arguments, $directory) {
    if (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue) {
        Write-Host "$name already has a listener on port $port; leaving it running."
        return
    }
    $process = Start-Process -FilePath $executable -ArgumentList $arguments -WorkingDirectory $directory `
        -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput (Join-Path $logDir "$name.stdout.log") `
        -RedirectStandardError (Join-Path $logDir "$name.stderr.log")
    Write-Host "$name started (PID $($process.Id)), port $port. Logs: $logDir"
}

$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'http://127.0.0.1:5000'
$env:ConnectionStrings__PostgreSQL = "Host=127.0.0.1;Port=5432;Database=$($settings['POSTGRES_DB']);Username=$($settings['POSTGRES_USER']);Password=$($settings['POSTGRES_PASSWORD'])"
# Redis is optional in the current backend; local authentication uses PostgreSQL.
$env:ConnectionStrings__Redis = ''
$env:ConnectionStrings__RabbitMQ = "amqp://$($settings['RABBITMQ_USER']):$($settings['RABBITMQ_PASSWORD'])@127.0.0.1:5672/$($settings['RABBITMQ_VHOST'])"
$env:RABBITMQ_URL = $env:ConnectionStrings__RabbitMQ
$env:Jwt__SecretKey = $settings['JWT_SECRET_KEY']
$env:Jwt__Issuer = $settings['JWT_ISSUER']
$env:Jwt__Audience = $settings['JWT_AUDIENCE']
$env:AiService__BaseUrl = 'http://127.0.0.1:8000'
if (!$settings['AI_EVENT_INGEST_SECRET']) {
    $secretBytes = New-Object byte[] 48
    $secretGenerator = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $secretGenerator.GetBytes($secretBytes) } finally { $secretGenerator.Dispose() }
    $settings['AI_EVENT_INGEST_SECRET'] = [Convert]::ToBase64String($secretBytes)
    Add-Content -LiteralPath (Join-Path $projectRoot '.env') -Value "`nAI_EVENT_INGEST_SECRET=$($settings['AI_EVENT_INGEST_SECRET'])" -Encoding UTF8
}
$env:Webcam__IngestSecret = $settings['AI_EVENT_INGEST_SECRET']
$env:AI_EVENT_INGEST_SECRET = $settings['AI_EVENT_INGEST_SECRET']
$env:PHONE_CONFIRMATION_SECONDS = if ($settings['PHONE_CONFIRMATION_SECONDS']) { $settings['PHONE_CONFIRMATION_SECONDS'] } else { '2.0' }
$env:Webcam__ConfirmationSeconds = $env:PHONE_CONFIRMATION_SECONDS
$env:BACKEND_BASE_URL = 'http://127.0.0.1:5000'
$env:Evidence__Directory = Join-Path $projectRoot 'local-data/evidence'
$env:ALERT_OUTBOX_DIRECTORY = Join-Path $projectRoot 'local-data/ai-outbox'
$env:JWT_SECRET_KEY = $settings['JWT_SECRET_KEY']
$env:JWT_ISSUER = $settings['JWT_ISSUER']
$env:JWT_AUDIENCE = $settings['JWT_AUDIENCE']
$modelName = if ($settings['YOLO_MODEL_PATH']) { Split-Path $settings['YOLO_MODEL_PATH'] -Leaf } else { 'yolov8n.pt' }
$env:YOLO_MODEL_PATH = Join-Path $projectRoot "ai-service/weights/$modelName"
$env:YOLO_DEVICE = if ($settings['YOLO_DEVICE']) { $settings['YOLO_DEVICE'] } else { 'cpu' }
foreach ($key in 'INFERENCE_IMAGE_SIZE','PERSON_CONFIDENCE_THRESHOLD','PHONE_CONFIDENCE_THRESHOLD','PHONE_VERIFIER_THRESHOLD') {
    if ($settings[$key]) { [Environment]::SetEnvironmentVariable($key, $settings[$key], 'Process') }
}
if ($settings['PHONE_VERIFIER_MODEL_PATH']) {
    $verifierName = Split-Path $settings['PHONE_VERIFIER_MODEL_PATH'] -Leaf
    $env:PHONE_VERIFIER_MODEL_PATH = Join-Path $projectRoot "ai-service/weights/$verifierName"
}

$ffmpeg = Join-Path $projectRoot 'tmp/native/ffmpeg/bin/ffmpeg.exe'
if (Test-Path -LiteralPath $ffmpeg) {
    $env:ExamCameras__FFmpegPath = $ffmpeg
}

$dotnet = Join-Path $env:ProgramFiles 'dotnet/dotnet.exe'
$apiDirectory = Join-Path $projectRoot 'backend/src/API'
$apiDll = Join-Path $apiDirectory 'bin/Debug/net8.0/API.dll'
if (!(Test-Path -LiteralPath $apiDll)) { throw 'Build the backend before running this script.' }
Start-NativeProcess 'backend' 5000 $dotnet @('"' + $apiDll + '"') $apiDirectory

$python = Join-Path $projectRoot 'ai-service/.venv/Scripts/python.exe'
if ($env:YOLO_DEVICE.StartsWith('cuda')) {
    $python = Join-Path $projectRoot 'ai-service/.venv-gpu/Scripts/python.exe'
    if (!(Test-Path -LiteralPath $python)) { throw 'The CUDA Python environment has not been installed.' }
    $localDriverLoader = Join-Path $projectRoot 'tmp/native/cuda-driver/nvcuda.dll'
    if (Test-Path -LiteralPath $localDriverLoader) {
        $env:AI_CUDA_DRIVER_DLL = $localDriverLoader
    }
}
Start-NativeProcess 'ai' 8000 $python @('-m', 'uvicorn', 'app.main:app', '--host', '127.0.0.1', '--port', '8000') (Join-Path $projectRoot 'ai-service')

$env:VITE_API_BASE_URL = '/api'
$env:VITE_WS_BASE_URL = '/api/ws'
$env:VITE_API_PROXY_TARGET = 'http://127.0.0.1:5000'
$env:VITE_WS_PROXY_TARGET = 'http://127.0.0.1:5000'
$env:VITE_AI_PROXY_TARGET = 'http://127.0.0.1:8000'
$mediaExecutable = Join-Path $projectRoot 'tmp/native/mediamtx/mediamtx.exe'
if (Test-Path -LiteralPath $mediaExecutable) {
    $mediaConfig = Join-Path $PSScriptRoot 'mediamtx-native.yml'
    Start-NativeProcess 'mediamtx' 8889 $mediaExecutable @('"' + $mediaConfig + '"') $projectRoot
}
$node = (Get-Command node -CommandType Application -ErrorAction SilentlyContinue).Source
if (!$node) { $node = Join-Path $env:ProgramFiles 'nodejs/node.exe' }
if (!(Test-Path -LiteralPath $node)) { throw 'Install Node.js before starting the frontend.' }
Start-NativeProcess 'frontend' 3000 $node @('node_modules/vite/bin/vite.js', '--host', '127.0.0.1', '--port', '3000', '--strictPort') (Join-Path $projectRoot 'frontend')
Write-Host 'Dashboard: http://localhost:3000 (startup continues in the background).'
