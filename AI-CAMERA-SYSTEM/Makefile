# =============================================================================
# AI-CAMERA-SYSTEM — Developer Makefile
# =============================================================================
# Usage: make <target>
# Requires: Docker, Docker Compose v2, GNU Make

COMPOSE        := docker compose
COMPOSE_DEV    := $(COMPOSE) -f docker-compose.yml -f docker-compose.override.yml
COMPOSE_PROD   := $(COMPOSE) -f docker-compose.yml -f docker-compose.prod.yml

.PHONY: help
help: ## Show this help message
	@grep -E '^[a-zA-Z_-]+:.*?## .*$$' $(MAKEFILE_LIST) | \
		awk 'BEGIN {FS = ":.*?## "}; {printf "  \033[36m%-22s\033[0m %s\n", $$1, $$2}'

# ---- Development -------------------------------------------------------

.PHONY: up
up: ## Start all services in development mode (detached)
	$(COMPOSE_DEV) up -d --build

.PHONY: down
down: ## Stop and remove all dev containers
	$(COMPOSE_DEV) down

.PHONY: restart
restart: down up ## Restart all services

.PHONY: logs
logs: ## Tail logs from all services
	$(COMPOSE_DEV) logs -f

.PHONY: logs-backend
logs-backend: ## Tail backend logs only
	$(COMPOSE_DEV) logs -f backend

.PHONY: logs-ai
logs-ai: ## Tail AI service logs only
	$(COMPOSE_DEV) logs -f ai-service

.PHONY: ps
ps: ## Show running containers and their status
	$(COMPOSE_DEV) ps

.PHONY: shell-backend
shell-backend: ## Open a shell in the running backend container
	$(COMPOSE_DEV) exec backend sh

.PHONY: shell-ai
shell-ai: ## Open a shell in the running AI-service container
	$(COMPOSE_DEV) exec ai-service bash

.PHONY: shell-postgres
shell-postgres: ## Open psql in the running postgres container
	$(COMPOSE_DEV) exec postgres psql -U $${POSTGRES_USER:-ai_camera_user} -d $${POSTGRES_DB:-ai_camera_db}

.PHONY: shell-redis
shell-redis: ## Open redis-cli in the running redis container
	$(COMPOSE_DEV) exec redis redis-cli -a $${REDIS_PASSWORD}

# ---- Database ----------------------------------------------------------

.PHONY: db-migrate
db-migrate: ## Apply EF Core migrations inside the backend container
	$(COMPOSE_DEV) exec backend dotnet ef database update --project src/Infrastructure --startup-project src/API

.PHONY: db-migration-add
db-migration-add: ## Add a new EF Core migration: make db-migration-add NAME=InitialCreate
	$(COMPOSE_DEV) exec backend dotnet ef migrations add $(NAME) --project src/Infrastructure --startup-project src/API

.PHONY: db-reset
db-reset: ## DROP and recreate the Postgres database (DESTRUCTIVE - dev only)
	$(COMPOSE_DEV) exec postgres psql -U $${POSTGRES_USER:-ai_camera_user} -c "DROP DATABASE IF EXISTS $${POSTGRES_DB:-ai_camera_db}; CREATE DATABASE $${POSTGRES_DB:-ai_camera_db};"
	$(MAKE) db-migrate

# ---- Testing -----------------------------------------------------------

.PHONY: test-backend
test-backend: ## Run .NET unit/integration tests
	$(COMPOSE_DEV) exec backend dotnet test

.PHONY: test-ai
test-ai: ## Run Python tests in the ai-service container
	$(COMPOSE_DEV) exec ai-service pytest tests/ -v

.PHONY: test-frontend
test-frontend: ## Run frontend Vitest suite
	$(COMPOSE_DEV) exec frontend npm run test

.PHONY: test
test: test-backend test-ai test-frontend ## Run all tests

# ---- Production --------------------------------------------------------

.PHONY: prod-up
prod-up: ## Start all services in production mode
	$(COMPOSE_PROD) up -d --build

.PHONY: prod-down
prod-down: ## Stop all production containers
	$(COMPOSE_PROD) down

# ---- Utilities ---------------------------------------------------------

.PHONY: clean
clean: ## Remove all stopped containers, dangling images, and build cache
	docker system prune -f
	docker volume prune -f

.PHONY: env-check
env-check: ## Verify .env exists
	@test -f .env || (echo "ERROR: .env not found. Copy .env.example to .env and fill in values." && exit 1)
	@echo ".env found."
