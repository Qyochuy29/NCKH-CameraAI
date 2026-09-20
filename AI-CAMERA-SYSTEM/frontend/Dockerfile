# =============================================================================
# AI-CAMERA-SYSTEM — Frontend Dockerfile (React + TypeScript + Vite)
# =============================================================================
# Multi-stage build:
#   development — Vite dev server with HMR
#   builder     — Production build
#   production  — Nginx serving static files
# =============================================================================

# ── Stage 1: Development ──────────────────────────────────────────────────────
FROM node:20-alpine AS development
WORKDIR /app

COPY package*.json ./
RUN npm install

# Source will be volume-mounted via docker-compose.override.yml
EXPOSE 3000
CMD ["npm", "run", "dev", "--", "--host", "0.0.0.0", "--port", "3000"]

# ── Stage 2: Builder ──────────────────────────────────────────────────────────
FROM node:20-alpine AS builder
WORKDIR /app

COPY package*.json ./
# devDependencies (TypeScript, Vite) are required to build — do NOT use --omit=dev here.
# The production stage copies only /app/dist, so no dev tools reach the final image.
RUN npm ci

COPY . .
RUN npm run build

# ── Stage 3: Production ───────────────────────────────────────────────────────
FROM nginx:1.25-alpine AS production

# Copy built static files
COPY --from=builder /app/dist /usr/share/nginx/html

# SPA routing: 404s fall back to index.html
COPY nginx.conf /etc/nginx/conf.d/default.conf

EXPOSE 80
CMD ["nginx", "-g", "daemon off;"]
