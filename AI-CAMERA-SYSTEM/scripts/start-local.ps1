$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$docker = Get-Command docker -ErrorAction SilentlyContinue
$dockerPath = if ($docker) { $docker.Source } else { 'C:\Program Files\Docker\Docker\resources\bin\docker.exe' }

if (!(Test-Path -LiteralPath $dockerPath)) {
    throw 'Docker Desktop is not installed.'
}
if (!(Test-Path -LiteralPath (Join-Path $projectRoot '.env'))) {
    throw 'Create .env from .env.example and configure credentials first.'
}

Push-Location $projectRoot
try {
    & $dockerPath info --format '{{.ServerVersion}}'
    if ($LASTEXITCODE -ne 0) {
        throw 'Docker Engine is unavailable. Restart Windows after enabling WSL, then open Docker Desktop and wait for its engine to start.'
    }
    & $dockerPath compose -f docker-compose.yml -f docker-compose.override.yml config --quiet
    if ($LASTEXITCODE -ne 0) { throw 'Docker Compose configuration is invalid.' }
    & $dockerPath compose -f docker-compose.yml -f docker-compose.override.yml up -d --build --wait --wait-timeout 300
    if ($LASTEXITCODE -ne 0) { throw 'Startup failed. Inspect services with docker compose ps and docker compose logs.' }
    Write-Host 'Dashboard: http://localhost'
    Write-Host 'AI API: http://localhost:8000/docs'
} finally {
    Pop-Location
}
