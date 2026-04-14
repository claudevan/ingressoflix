# 🎟️ IngressoFlix

> **POC** de compra de ingressos para eventos (shows, teatros, etc.) — demonstrando boas práticas arquiteturais em .NET 10.

---

## 📋 Índice
- [Contexto](#-contexto)
- [Arquitetura](#-arquitetura)
- [Stack de Tecnologias](#-stack-de-tecnologias)
- [Estrutura do Repositório](#-estrutura-do-repositório)
- [Funcionalidades](#-funcionalidades)
- [Requisitos Funcionais e Não Funcionais](#-requisitos)
- [Como Executar](#-como-executar)
- [Como Testar](#-como-testar)
- [Observabilidade](#-observabilidade)
- [Decisões Arquiteturais](#-decisões-arquiteturais)

---

## 🎯 Contexto

Esta POC é baseada no vídeo [Nick Chapsas — Clean Architecture](https://www.youtube.com/watch?v=3XSijmIZxXU) e tem como objetivo demonstrar para o time:

- Como **Clean Architecture** e **Vertical Slice** coexistem sem conflito
- Como prevenir **venda dupla de ingressos** (concorrência distribuída)
- **Busca fuzzy** tolerante a erros de digitação via `pg_trgm`
- **Cache-aside** com Redis para garantir latência < 200ms
- **Observabilidade** de ponta a ponta com OpenTelemetry + Jaeger

---

## 🏛️ Arquitetura

```
┌─────────────────────────────────────────────────────────────────┐
│                        API Layer (.NET 10)                       │
│  Endpoints/EventEndpoints.cs   Endpoints/TicketEndpoints.cs     │
│  (Minimal API RESTful + OpenAPI Scalar)                         │
└─────────────────────────────┬───────────────────────────────────┘
                              │  envia Commands/Queries via MediatR
┌─────────────────────────────▼───────────────────────────────────┐
│               Application Layer (Vertical Slices)               │
│  Features/Events/GetEvents/      Features/Events/SearchEvents/  │
│  Features/Events/GetEventById/   Features/Events/CreateEvent/   │
│  Features/Tickets/PurchaseTicket/                               │
│  Pipeline: ValidationBehavior → LoggingBehavior → Handler       │
└──────────┬──────────────────────────┬──────────────────────────┘
           │ usa interfaces            │ usa interfaces
┌──────────▼──────────┐    ┌──────────▼──────────────────────────┐
│   Domain Layer       │    │      Infrastructure Layer           │
│ Event (Aggregate)   │    │  AppDbContext (EF Core + Npgsql)    │
│ Seat (Entity)       │    │  EventRepository (pg_trgm search)   │
│ Order (Aggregate)   │    │  OrderRepository + SeatRepository   │
│ Ticket (Entity)     │    │  RedisCacheService                  │
│ Domain Events       │    │  UnitOfWork (transactions)          │
│ ErrorOr Results     │    │  OpenTelemetry (OTLP → Jaeger)      │
└─────────────────────┘    └─────────────────────────────────────┘
```

### Clean Architecture + Vertical Slice: como coexistem?

| Conceito           | Onde fica              | Por quê                                  |
|--------------------|------------------------|------------------------------------------|
| **Domain**         | `IngressoFlix.Domain`  | Invariantes de negócio, sem dependências |
| **Application**    | `IngressoFlix.Application/Features/<Slice>/` | Cada feature é autocontida com Command/Query/Handler/Response |
| **Infrastructure** | `IngressoFlix.Infrastructure` | Implementa interfaces definidas em Application |
| **API**            | `IngressoFlix/Endpoints/` | Mapeia HTTP → MediatR, sem lógica de negócio |

---

## 🛠️ Stack de Tecnologias

| Camada           | Tecnologia                     | Motivo                                         |
|------------------|--------------------------------|------------------------------------------------|
| Plataforma       | .NET 10 Minimal API            | Performance, redução de boilerplate             |
| ORM              | Entity Framework Core 9        | Migrations, type-safe queries                   |
| Banco de dados   | **PostgreSQL 16**              | `pg_trgm` para fuzzy search, `xmin` para concorrência otimista |
| Cache            | **Redis 7**                    | Cache-aside, TTL, invalidação por prefixo       |
| CQRS             | MediatR 12                     | Desacoplamento handlers, pipeline behaviors     |
| Validação        | FluentValidation 11            | Regras declarativas, integração com MediatR     |
| Result pattern   | ErrorOr 2                      | Evita exceções para fluxos de negócio           |
| OpenAPI          | Scalar (via `Microsoft.AspNetCore.OpenApi`) | UI moderna, melhor que Swagger UI |
| Tracing          | OpenTelemetry → Jaeger         | Traces distribuídos, correlation IDs            |
| Logs             | Serilog (JSON compacto)        | Structured logging, enriquecimento automático   |
| Testes unitários | xUnit + FluentAssertions + NSubstitute | Mocks, assertions expressivas       |
| Testes integração| Testcontainers (PostgreSQL + Redis) | Containers reais, sem mocks de infra    |
| Performance      | k6                             | Scripts de carga + concorrência                 |
| Infra local      | Docker Compose + LocalStack    | Simula AWS (S3, SQS, SNS, SecretsManager)       |

> **Por que PostgreSQL e não MySQL?**
> O `pg_trgm` extension do PostgreSQL oferece `similarity()` nativa + índices GIN que permitem
> fuzzy search em < 50ms. O MySQL não tem equivalente nativo. Além disso, o PostgreSQL expõe
> `xmin` como token de concorrência otimista no EF Core, e `SELECT FOR UPDATE SKIP LOCKED`
> para filas de processamento.

---

## 📁 Estrutura do Repositório

```
IngressoFlix/
├── IngressoFlix/                    # Web API (host)
│   ├── Endpoints/
│   │   ├── EventEndpoints.cs        # GET/POST /api/v1/events
│   │   └── TicketEndpoints.cs       # POST /api/v1/tickets/purchase
│   ├── Extensions/
│   │   └── ErrorOrExtensions.cs     # ErrorOr → IResult (HTTP)
│   ├── Dockerfile
│   └── Program.cs
│
├── IngressoFlix.Application/        # Casos de uso (Vertical Slices)
│   ├── Abstractions/                # Interfaces: IEventRepository, ICacheService...
│   ├── Features/
│   │   ├── Events/
│   │   │   ├── GetEvents/           # Query + Handler + Response
│   │   │   ├── GetEventById/
│   │   │   ├── SearchEvents/        # Fuzzy search (pg_trgm)
│   │   │   └── CreateEvent/         # Command + Validator + Handler
│   │   └── Tickets/
│   │       └── PurchaseTicket/      # Command + Validator + Handler (pessimistic lock)
│   └── DependencyInjection.cs       # MediatR + ValidationBehavior + LoggingBehavior
│
├── IngressoFlix.Domain/             # Modelo de domínio puro
│   ├── Common/                      # Entity, AggregateRoot, IDomainEvent
│   ├── Events/                      # Event (aggregate), Seat, EventErrors
│   └── Orders/                      # Order (aggregate), Ticket, OrderErrors
│
├── IngressoFlix.Infrastructure/     # Implementações externas
│   ├── Persistence/
│   │   ├── AppDbContext.cs
│   │   ├── Configurations/          # EF Core Fluent API (índices pg_trgm, xmin)
│   │   └── UnitOfWork.cs
│   ├── Repositories/                # EventRepository, OrderRepository, SeatRepository
│   ├── Cache/                       # RedisCacheService
│   └── DependencyInjection.cs       # PostgreSQL + Redis + OpenTelemetry + Serilog
│
├── IngressoFlix.UnitTests/
│   ├── Domain/                      # EventAggregateTests, SeatStateTests
│   └── Application/                 # GetEventsHandlerTests, PurchaseTicketHandlerTests
│
├── IngressoFlix.IntegrationTests/
│   ├── IngressoFlixWebFactory.cs    # WebApplicationFactory + Testcontainers
│   └── Endpoints/                   # EventEndpointsTests
│
├── k6/
│   ├── events-load-test.js          # Smoke / Load / Stress (P95 < 200ms)
│   └── purchase-concurrency-test.js # 20 VUs → 1 assento (valida exclusão mútua)
│
├── docker/
│   ├── postgres/init.sql            # CREATE EXTENSION pg_trgm
│   └── localstack/init-aws.sh       # SQS, SNS, S3, SecretsManager
│
└── docker-compose.yml               # API + PostgreSQL + Redis + Jaeger + LocalStack
```

---

## ✅ Requisitos

### Funcionais
| # | Requisito | Implementação |
|---|-----------|---------------|
| 1 | Visualizar eventos | `GET /api/v1/events?page=1&pageSize=20` |
| 2 | Pesquisar eventos | `GET /api/v1/events/search?term=rock` |
| 3 | Comprar ingresso | `POST /api/v1/tickets/purchase` |
| 4 | Impedir venda dupla | `SELECT FOR UPDATE` + unique constraint |
| 5 | REST padrão | Verbos HTTP corretos + status codes semânticos |

### Não Funcionais
| # | Requisito | Solução |
|---|-----------|---------|
| 1 | Latência < 200ms P95 | Redis cache-aside + índices GIN |
| 2 | Fuzzy search | `pg_trgm` + `similarity()` + índice GIN |
| 3 | Consistência concorrente | Pessimistic lock + unique constraint |
| 4 | AWS + LocalStack | docker-compose + LocalStack com S3/SQS/SNS |
| 5 | Observabilidade | OpenTelemetry + Jaeger + Serilog JSON |
| 6 | Testes de performance | k6 (smoke, load, stress) |
| 7 | Testes unitários | xUnit + NSubstitute |
| 8 | Testes integração | Testcontainers (PostgreSQL + Redis reais) |

---

## 🚀 Como Executar

### Pré-requisitos
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (4.0+)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [k6](https://k6.io/docs/get-started/installation/) (para testes de performance)

### 1. Subir a infraestrutura

```bash
# Na raiz do projeto (onde está docker-compose.yml)
docker compose up -d

# Verificar saúde dos serviços
docker compose ps
```

### 2. Aplicar migrations do banco

```bash
cd IngressoFlix

# Criar migration inicial (já gerado)
dotnet ef migrations add InitialCreate \
  --project IngressoFlix.Infrastructure \
  --startup-project IngressoFlix

# Aplicar ao banco
dotnet ef database update \
  --project IngressoFlix.Infrastructure \
  --startup-project IngressoFlix
```

### 3. Executar a API

```bash
dotnet run --project IngressoFlix
```

A API estará disponível em:
- **API:** http://localhost:5001
- **Scalar (OpenAPI):** http://localhost:5001/scalar
- **Health:** http://localhost:5001/health
- **Jaeger UI:** http://localhost:16686

---

## 🧪 Como Testar

### Testes Unitários

```bash
dotnet test IngressoFlix.UnitTests --logger "console;verbosity=detailed"
```

### Testes de Integração (requer Docker)

```bash
dotnet test IngressoFlix.IntegrationTests --logger "console;verbosity=detailed"
```

> Os testes de integração sobem containers reais de PostgreSQL e Redis automaticamente via Testcontainers.

### Testes de Performance (k6)

```bash
# Smoke test (5 VUs / 10s) — valida que a API responde
k6 run --env SCENARIO=smoke k6/events-load-test.js

# Load test (ramp até 100 VUs / 3min) — carga sustentada
k6 run --env SCENARIO=load k6/events-load-test.js

# Teste de concorrência — 20 usuários tentam comprar o mesmo assento
k6 run \
  --env EVENT_ID=<uuid-do-evento> \
  --env SEAT_ID=<uuid-do-assento> \
  k6/purchase-concurrency-test.js
```

**Thresholds configurados:**
| Métrica | Threshold |
|---------|-----------|
| P95 latência (listagem) | < 200ms ✅ |
| P95 latência (busca) | < 200ms ✅ |
| Taxa de erros | < 1% ✅ |
| Compras bem-sucedidas por assento | = 1 ✅ |

### Testar via Scalar / curl

```bash
# Criar evento
curl -X POST http://localhost:5001/api/v1/events \
  -H "Content-Type: application/json" \
  -d '{
    "title": "Show do Metallica",
    "description": "Master of Puppets Tour",
    "location": "Allianz Parque, SP",
    "startsAt": "2026-12-01T20:00:00Z",
    "endsAt": "2026-12-01T23:00:00Z",
    "category": "Show",
    "seats": [
      { "seatNumber": "A1", "section": "Pista", "price": 250.00 },
      { "seatNumber": "B1", "section": "VIP",   "price": 600.00 }
    ]
  }'

# Buscar eventos (fuzzy)
curl "http://localhost:5001/api/v1/events/search?term=mettalica"

# Comprar ingresso (com idempotência)
curl -X POST http://localhost:5001/api/v1/tickets/purchase \
  -H "Content-Type: application/json" \
  -H "Idempotency-Key: req-$(uuidgen)" \
  -d '{
    "eventId": "<EVENT_ID>",
    "seatId": "<SEAT_ID>",
    "buyerEmail": "joao@example.com",
    "buyerName": "João Silva"
  }'
```

---

## 📊 Observabilidade

### Jaeger — Tracing Distribuído
Acesse http://localhost:16686 e selecione o serviço **IngressoFlix**.

Cada request gera um trace com spans para:
- Recepção HTTP
- Handler MediatR
- Query/Command no banco de dados
- Operações no Redis

### Correlation ID
O `TraceId` do OpenTelemetry é propagado em todos os logs via Serilog (`EnrichDiagnosticContext`).
No Jaeger, filtre por `TraceId` para seguir uma requisição end-to-end.

### Logs Estruturados
Os logs são emitidos em JSON compacto (Serilog CompactJsonFormatter) com os campos:
```json
{
  "@t": "2026-04-13T15:30:00Z",
  "@m": "Concluído PurchaseTicketCommand em 12ms",
  "Service": "IngressoFlix",
  "TraceId": "abc123...",
  "RequestPath": "/api/v1/tickets/purchase"
}
```

---

## 🧠 Decisões Arquiteturais

### Concorrência na Compra de Ingressos

**Problema:** dois usuários tentam comprar o mesmo assento ao mesmo tempo.

**Solução em camadas:**
1. `SELECT FOR UPDATE` (pessimistic lock) no assento — garante exclusão mútua no banco
2. `unique constraint` em `tickets(seat_id) WHERE status = 'Active'` — safety net no banco
3. `xmin` (optimistic concurrency token) no EF Core — detecta conflitos em updates
4. `Idempotency-Key` no header HTTP — evita duplicatas em retentativas de rede

### Cache-aside com Redis

```
Request → Redis? → HIT → retorna em ~1ms
                → MISS → consulta Postgres → popula Redis (TTL 5min) → retorna
```

Invalidação: ao criar/atualizar evento, remove chaves `events:list:*` e `events:detail:<id>`.

### Fuzzy Search com pg_trgm

```sql
-- Retorna eventos similares a "mettalica" (erro de digitação)
SELECT * FROM events
WHERE similarity(title, 'mettalica') > 0.2
   OR title ILIKE '%mettalica%'
ORDER BY similarity(title, 'mettalica') DESC
LIMIT 20;
```

O índice `GIN (title gin_trgm_ops)` garante que essa query rode em < 50ms mesmo com 100k+ eventos.

---

## 📹 Referência

Este projeto é baseado no vídeo: https://www.youtube.com/watch?v=3XSijmIZxXU

