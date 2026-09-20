# AI-CAMERA-SYSTEM — Network Design

## Docker Network Topology

```
═══════════════════════════════════════════════════════════════════════
                     HOST MACHINE
═══════════════════════════════════════════════════════════════════════
                     │ port 80/443
                     ▼
        ┌────────────────────────┐
        │        NGINX           │  ◄── acs_gateway (bridge)
        │   api gateway / TLS    │
        └────────────┬───────────┘
                     │
      ┌──────────────┴──────────────┐
      ▼                             ▼
┌──────────┐              ┌──────────────────┐
│ FRONTEND │              │    BACKEND API   │
│ React/TS │              │  ASP.NET Core 8  │
│ :3000    │              │    :5000         │
└──────────┘              └────────┬─────────┘
  acs_gateway               acs_gateway + acs_backend + acs_data
                                   │
          ┌───────────────┬─────────┼─────────────┐
          ▼               ▼         ▼               ▼
  ┌────────────┐  ┌──────────┐  ┌──────┐  ┌──────────────┐
  │ AI SERVICE │  │POSTGRESQL│  │REDIS │  │    NEO4J     │
  │  FastAPI   │  │   :5432  │  │:6379 │  │ :7474/:7687  │
  │  :8000     │  └──────────┘  └──────┘  └──────────────┘
  └─────┬──────┘  acs_data      acs_backend+   acs_data
        │         acs_backend    acs_ai
        │
  ┌─────▼──────┐
  │  RABBITMQ  │
  │ :5672/15672│
  └────────────┘
  acs_backend + acs_ai
═══════════════════════════════════════════════════════════════════════
```

## Network Definitions

| Network Name | Docker Name | Type | Internal | Members |
|---|---|---|---|---|
| gateway | acs_gateway | bridge | No | nginx, frontend, backend |
| backend-net | acs_backend | bridge | **Yes** | backend, ai-service, redis, rabbitmq |
| ai-net | acs_ai | bridge | **Yes** | ai-service, redis, rabbitmq |
| data-net | acs_data | bridge | **Yes** | backend, postgres, neo4j |

> **Internal networks** have no direct host route. Only the gateway network exposes ports to the host.

---

## Port Matrix

| Service | Container Port | Host Port (Dev) | Host Port (Prod) | Network(s) |
|---|---|---|---|---|
| nginx | 80, 443 | 80, 443 | 80, 443 | gateway |
| frontend | 3000 | 3000 | — (nginx only) | gateway |
| backend | 5000 | 5000 | — (nginx only) | gateway, backend-net, data-net |
| ai-service | 8000 | 8000 | — (internal only) | backend-net, ai-net |
| postgres | 5432 | 5432 | — (internal only) | data-net |
| neo4j (bolt) | 7687 | 7687 | — (internal only) | data-net |
| neo4j (http) | 7474 | 7474 | — (internal only) | data-net |
| redis | 6379 | 6379 | — (internal only) | backend-net, ai-net |
| rabbitmq (amqp) | 5672 | — | — | backend-net, ai-net |
| rabbitmq (mgmt) | 15672 | 15672 | — (locked down) | backend-net, ai-net |

---

## Security Posture

- **No service except Nginx** exposes ports in production (`ports: !reset []` in prod compose).
- **ai-service** is only reachable from `acs_backend` — never directly from the browser.
- **Nginx** restricts the `/ai/*` proxy location to Docker network CIDRs.
- **Neo4j browser** and **RabbitMQ management UI** are dev-only; production compose removes their port mappings.
