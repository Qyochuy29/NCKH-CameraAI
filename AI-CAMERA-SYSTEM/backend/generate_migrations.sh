#!/bin/sh
dotnet tool install --global dotnet-ef
export PATH="/root/.dotnet/tools:$PATH"
export Jwt__SecretKey="dummy-secret-key-for-migrations-min-32-chars"
export POSTGRES_PASSWORD="dummy-password"
dotnet restore AI-CAMERA-SYSTEM.sln
cd src/API
dotnet ef migrations add Initial -p ../Infrastructure/Infrastructure.csproj -s API.csproj
