# ForgeStock

**ForgeStock is a backend-focused inventory management platform built with .NET 10, ASP.NET Core, Entity Framework Core, and PostgreSQL.** It is designed to demonstrate reliable inventory workflows, relational integrity, concurrency control, audit history, reporting, authentication, and automated testing in a modular monolith.

## What it demonstrates

- Product and warehouse catalog management, including validation, activation, and deactivation.
- Inventory balances and immutable stock movement history.
- Stock reservations with active, fulfilled, and cancelled lifecycle states.
- Transactional inventory operations and warehouse transfer handling.
- Idempotency for supported inventory operations.
- Database constraints and optimistic concurrency protection.
- Paginated catalog and inventory history queries.
- Inventory balance, movement, reservation, transfer, low-stock, and valuation reports.
- JWT bearer authentication for protected endpoints.
- Periodic inventory reconciliation and operational health endpoints.
- PostgreSQL-backed integration tests and GitHub Actions CI.

This is a backend portfolio project, not a complete ERP system. Its current scope and deliberate limitations are described in [the design decisions](docs/design-decisions.md).

## Technology stack

| Area | Technology |
|---|---|
| Runtime and API | .NET 10, ASP.NET Core Minimal APIs |
| Application language | C# |
| Persistence | Entity Framework Core 10 |
| Database | PostgreSQL with Npgsql |
| Authentication | JWT bearer validation |
| API description | ASP.NET Core OpenAPI |
| Testing | xUnit, ASP.NET Core integration testing, PostgreSQL |
| CI | GitHub Actions |
| Local database | Docker Compose |

## Architecture

ForgeStock uses a modular-monolith structure. The Domain and Application layers are separated from HTTP concerns and persistence implementation details. The Host is the composition root.

```mermaid
flowchart TD
    Client[HTTP Client] --> Host[ForgeStock.Host]
    Host --> Api[ForgeStock.Api]
    Host --> Infra[ForgeStock.Infrastructure]
    Api --> App[ForgeStock.Application]
    Infra --> App
    Infra --> Domain[ForgeStock.Domain]
    App --> Domain
    Infra --> Db[(PostgreSQL)]
```

The intended dependency direction is:

- **Domain:** business entities, invariants, and domain rules; no project dependencies.
- **Application:** use cases and persistence abstractions; depends on Domain.
- **Infrastructure:** EF Core mappings, PostgreSQL stores, migrations, and operational services; depends on Application and Domain.
- **API:** HTTP endpoints, request/response contracts, and HTTP result mapping; depends on Application.
- **Host:** application startup, dependency injection, authentication, middleware, health endpoints, and background-service registration.

The API and Infrastructure projects do not reference each other. Host composes them.

See [docs/architecture.md](docs/architecture.md) for the architecture and data-model diagrams.

For a closer look at how core inventory operations work, see the [Core Workflows and Transaction Diagrams](docs/workflows.md), which illustrate stock operations, transfers, reservations, idempotency, concurrency, and reconciliation.

## Repository structure

```text
.
├── .github/workflows/ci.yml
├── docs/
│   ├── api-examples.http
│   ├── architecture.md
│   └── design-decisions.md
├── src/
│   ├── ForgeStock.Domain/
│   ├── ForgeStock.Application/
│   ├── ForgeStock.Infrastructure/
│   ├── ForgeStock.Api/
│   └── ForgeStock.Host/
├── tests/
│   ├── ForgeStock.Domain.Tests/
│   ├── ForgeStock.Application.Tests/
│   └── ForgeStock.IntegrationTests/
├── compose.yaml
├── dotnet-tools.json
├── .editorconfig
└── ForgeStock.slnx
```

## Prerequisites

Install:

- The .NET 10 SDK.
- Docker Engine and the Docker Compose plugin.
- Git.

The repository contains a local .NET tool manifest for `dotnet-ef`. Restore it before running EF Core commands.

## Run locally

Run these commands from the repository root.

### 1. Configure PostgreSQL

Create your local environment file from the example:

```bash
cp .env.example .env
```

Edit `.env` and replace the example password with a local development password. Do not commit `.env`.

Start PostgreSQL and wait for its health check:

```bash
docker compose up -d --wait
```

The database is exposed only on `127.0.0.1:5432` and persists in a Docker volume.

### 2. Configure the Host

Use .NET user secrets for local application configuration. Replace the password below with the same password you configured in `.env`.

```bash
dotnet user-secrets set \
  "ConnectionStrings:DefaultConnection" \
  "Host=localhost;Port=5432;Database=forgestock;Username=forgestock;Password=replace-with-your-local-password" \
  --project src/ForgeStock.Host/ForgeStock.Host.csproj
```

Configure JWT validation. The signing key must be at least 32 bytes. Generate a unique local development key and keep it private:

```bash
dotnet user-secrets set \
  "Authentication:Jwt:Issuer" \
  "ForgeStock.Local" \
  --project src/ForgeStock.Host/ForgeStock.Host.csproj

dotnet user-secrets set \
  "Authentication:Jwt:Audience" \
  "ForgeStock.Api" \
  --project src/ForgeStock.Host/ForgeStock.Host.csproj

dotnet user-secrets set \
  "Authentication:Jwt:SigningKey" \
  "REPLACE_WITH_A_PRIVATE_RANDOM_KEY_OF_AT_LEAST_32_BYTES" \
  --project src/ForgeStock.Host/ForgeStock.Host.csproj
```

Replace the signing-key placeholder before starting the application. Never use an example or development key in a deployed environment.

ForgeStock validates bearer tokens; it does not currently provide a login endpoint or issue JWTs itself. Protected API requests require a valid token from an issuer configured with the matching issuer, audience, and signing key.

### 3. Restore tools and dependencies

```bash
dotnet tool restore
dotnet restore ForgeStock.slnx
```

### 4. Apply database migrations

```bash
dotnet ef database update \
  --project src/ForgeStock.Infrastructure/ForgeStock.Infrastructure.csproj \
  --startup-project src/ForgeStock.Host/ForgeStock.Host.csproj
```

This applies pending migrations to the database selected by `ConnectionStrings:DefaultConnection`. Confirm that the configured connection points to your local development database before running it.

To inspect migration status:

```bash
dotnet ef migrations list \
  --project src/ForgeStock.Infrastructure/ForgeStock.Infrastructure.csproj \
  --startup-project src/ForgeStock.Host/ForgeStock.Host.csproj
```

### 5. Start the API

```bash
dotnet run \
  --project src/ForgeStock.Host/ForgeStock.Host.csproj \
  --launch-profile http
```

The HTTP launch profile uses `http://localhost:5079`.

Check liveness:

```bash
curl -i http://localhost:5079/health/live
```

Check database readiness:

```bash
curl -i http://localhost:5079/health/ready
```

The OpenAPI document is mapped in Development:

```text
http://localhost:5079/openapi/v1.json
```

There is no Swagger UI configured by default. Use the OpenAPI JSON document or the sample requests in [docs/api-examples.http](docs/api-examples.http).

## Run tests

ForgeStock has three test projects:

- `ForgeStock.Domain.Tests` — domain rules and invariants.
- `ForgeStock.Application.Tests` — application use cases and decision logic.
- `ForgeStock.IntegrationTests` — API and persistence behavior, including PostgreSQL-backed tests.

The integration tests require a dedicated PostgreSQL test database. Never point them at your development database.

Create the test database once, if it does not already exist:

```bash
docker compose exec postgres psql \
  -U forgestock \
  -d forgestock \
  -c "CREATE DATABASE forgestock_test;"
```

Configure the test connection for the current shell. Use the password configured for the local PostgreSQL container:

```bash
export FORGESTOCK_TEST_CONNECTION_STRING='Host=localhost;Port=5432;Database=forgestock_test;Username=forgestock;Password=replace-with-your-local-password'
```

The test database name must end in `_test`; the integration-test infrastructure checks this to reduce the risk of destructive test operations targeting another database.

Run the full suite:

```bash
dotnet test ForgeStock.slnx --configuration Release
```

Run a single test project when debugging:

```bash
dotnet test tests/ForgeStock.Domain.Tests/ForgeStock.Domain.Tests.csproj
dotnet test tests/ForgeStock.Application.Tests/ForgeStock.Application.Tests.csproj
dotnet test tests/ForgeStock.IntegrationTests/ForgeStock.IntegrationTests.csproj
```

Unset the test connection variable when finished:

```bash
unset FORGESTOCK_TEST_CONNECTION_STRING
```

## Formatting and build

Verify repository formatting:

```bash
dotnet format ForgeStock.slnx --verify-no-changes --no-restore
```

Build in Release:

```bash
dotnet build ForgeStock.slnx --configuration Release
```

Check EF Core model and migration consistency:

```bash
dotnet ef migrations has-pending-model-changes \
  --project src/ForgeStock.Infrastructure/ForgeStock.Infrastructure.csproj \
  --startup-project src/ForgeStock.Host/ForgeStock.Host.csproj
```

A successful migration check means the current EF Core model has no changes requiring a new migration. It does not prove that every historical migration is correct.

## API overview

The API uses Minimal APIs and JSON request/response contracts. The OpenAPI document is the authoritative, generated description of the endpoint contracts in the running Development environment.

| Area | Representative endpoints |
|---|---|
| Health | `GET /health`, `/health/live`, `/health/ready` |
| Reconciliation | `GET /health/reconciliation` |
| Products | `/api/products` |
| Warehouses | `/api/warehouses` |
| Inventory balances | `GET /api/inventory/balances` |
| Movement history | `GET /api/inventory/movements` |
| Reservation history | `GET /api/inventory/reservations` |
| Movement summaries | `GET /api/inventory/reports/movements/summary` |
| Movement trends | `GET /api/inventory/reports/movements/trends` |
| Reservation summaries | `GET /api/inventory/reports/reservations/summary` |
| Transfer summaries | `GET /api/inventory/reports/transfers/summary` |
| Low-stock report | `GET /api/inventory/reports/low-stock` |
| Inventory valuation | `GET /api/inventory/reports/valuation` |

Catalog read endpoints are available without authentication in the current implementation. Catalog write operations and inventory/history/report endpoints require authentication. Check each endpoint's OpenAPI metadata and authorization configuration before relying on this behavior in a deployment.

Sample requests are in [docs/api-examples.http](docs/api-examples.http).

## Operational endpoints

- `/health` and `/health/live` report process liveness without depending on PostgreSQL.
- `/health/ready` and `/health/database` check database connectivity.
- `/health/reconciliation` exposes the last reconciliation status, mismatch count, and failure information. It can report a non-healthy status before the first scheduled run or after a failed/discrepant run.

The inventory reconciliation worker runs periodically. Its default interval is one hour and can be configured through `BackgroundJobs:InventoryReconciliationInterval`. The first run occurs after the interval elapses.

## Continuous integration

The GitHub Actions workflow at `.github/workflows/ci.yml` runs on pushes, pull requests, and manual dispatch. It provisions PostgreSQL 17 and runs dependency restore, formatting verification, a Release build, and the full test suite.

The workflow runs remotely only after the repository is pushed to GitHub and the workflow is enabled there.

## Design decisions and limitations

See [docs/design-decisions.md](docs/design-decisions.md) for the key business invariants, transaction boundaries, concurrency approach, idempotency behavior, authentication assumptions, reporting semantics, and known limitations.

See [docs/architecture.md](docs/architecture.md) for the architecture and relational model diagrams.

## Security and repository hygiene

- Never commit `.env`, credentials, signing keys, production connection strings, or tokens.
- Use .NET user secrets for local application secrets.
- Use environment variables or a secret manager for deployment configuration.
- Integration tests must use a dedicated test database.
- Review staged changes and tracked files before pushing the repository.

## License

No license is currently declared. Unless a license is added, do not assume that the repository grants general permission to reuse or redistribute its contents.
