# =============================================================================
# AI-CAMERA-SYSTEM — Backend Dockerfile (ASP.NET Core)
# =============================================================================
# Multi-stage build:
#   build       — Restore & publish the application
#   development — Development image with SDK + dotnet watch
#   production  — Lean runtime-only image
# =============================================================================

# ── Stage 1: Build ────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:8.0-alpine AS build
WORKDIR /src

# Copy solution and project files first to leverage Docker layer caching
COPY AI-CAMERA-SYSTEM.sln ./
COPY src/API/API.csproj                         ./src/API/
COPY src/Application/Application.csproj         ./src/Application/
COPY src/Domain/Domain.csproj                   ./src/Domain/
COPY src/Infrastructure/Infrastructure.csproj   ./src/Infrastructure/

# Restore NuGet packages
RUN dotnet restore AI-CAMERA-SYSTEM.sln

# Copy all remaining source files
COPY . .

# Publish production-optimised binaries
RUN dotnet publish src/API/API.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

# ── Stage 2: Development ──────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:8.0-alpine AS development
WORKDIR /app
RUN apk add --no-cache ffmpeg

# Install EF Core CLI tools for running migrations inside the container
RUN dotnet tool install --global dotnet-ef --version '8.0.*'
ENV PATH="${PATH}:/root/.dotnet/tools"

# Copy source (will be volume-mounted in docker-compose.override.yml for hot-reload)
COPY . .
RUN dotnet restore AI-CAMERA-SYSTEM.sln

EXPOSE 5000 5001
CMD ["dotnet", "watch", "run", "--project", "src/API", "--no-launch-profile"]

# ── Stage 3: Production ───────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:8.0-alpine AS production
WORKDIR /app
RUN apk add --no-cache ffmpeg

# Non-root user for security
RUN addgroup -S appgroup && adduser -S appuser -G appgroup
RUN mkdir -p /app/evidence && chown appuser:appgroup /app/evidence
USER appuser

COPY --from=build --chown=appuser:appgroup /app/publish .

EXPOSE 5000
ENV ASPNETCORE_URLS=http://+:5000
ENTRYPOINT ["dotnet", "API.dll"]
