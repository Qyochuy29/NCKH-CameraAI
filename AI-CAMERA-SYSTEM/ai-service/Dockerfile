# =============================================================================
# AI-CAMERA-SYSTEM — AI Service Dockerfile (FastAPI + YOLO + OpenCV)
# =============================================================================
# Multi-stage build:
#   base        — Common Python dependencies
#   development — Adds dev tools (pytest, ipython) + Uvicorn --reload
#   production  — Lean production image
#
# GPU note: Swap base image to nvidia/cuda:12.3.0-runtime-ubuntu22.04
#           and set YOLO_DEVICE=cuda:0 for GPU inference.
# =============================================================================

# ── Stage 1: Base ─────────────────────────────────────────────────────────────
FROM python:3.11-slim AS base

# System dependencies for OpenCV
RUN apt-get update && apt-get install -y --no-install-recommends \
    libglib2.0-0 \
    libsm6 \
    libxext6 \
    libxrender-dev \
    libgomp1 \
    libgl1 \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app

# Install Python dependencies
COPY requirements.txt .
RUN pip install --no-cache-dir --upgrade pip && \
    pip install --no-cache-dir -r requirements.txt

# ── Stage 2: Development ──────────────────────────────────────────────────────
FROM base AS development

COPY requirements-dev.txt* ./
RUN if [ -f requirements-dev.txt ]; then pip install --no-cache-dir -r requirements-dev.txt; fi

# Code will be volume-mounted in docker-compose.override.yml
EXPOSE 8000
CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8000", "--reload", "--log-level", "debug"]

# ── Stage 3: Production ───────────────────────────────────────────────────────
FROM base AS production

# Non-root user
RUN groupadd -r aiuser && useradd -r -g aiuser aiuser

COPY --chown=aiuser:aiuser app/ ./app/
RUN mkdir -p /app/incident-outbox && chown aiuser:aiuser /app/incident-outbox

USER aiuser

EXPOSE 8000
CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8000", \
     "--workers", "1", "--log-level", "info", "--no-access-log"]
