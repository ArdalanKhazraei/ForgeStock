# ForgeStock Operations Guide

This guide covers application configuration, database operations, authentication setup, health monitoring, and troubleshooting.

## Prerequisites

- .NET 10 SDK
- Docker with Docker Compose
- PostgreSQL 17, provided locally or through the repository's Compose configuration

Run commands from the repository root unless stated otherwise.

## Configuration

ForgeStock reads configuration through the standard .NET configuration system. Environment variables can override JSON configuration values.

Do not commit real credentials, JWT signing keys, or populated local environment files.

### Database connection

The application requires the `ConnectionStrings:DefaultConnection` configuration value.

When supplied as an environment variable, use:

`ConnectionStrings__DefaultConnection`

Example format (replace the placeholders with your local values):

`Host=localhost;Port=5432;Database=forgestock;Username=forgestock;Password=<your-local-password>`

The application fails during startup if this connection string is not configured.

### PostgreSQL with Docker Compose

The repository's `compose.yaml` starts PostgreSQL 17 and persists its data in a named Docker volume. The database port is bound to loopback rather than all network interfaces.

Compose requires `POSTGRES_PASSWORD` to be supplied through a local `.env` file or the shell environment.

Example `.env` entry:

`POSTGRES_PASSWORD=replace-with-a-local-development-password`

The `.env` file is ignored by Git. Keep the password local and do not commit it.

Start PostgreSQL:

```bash
docker compose up -d postgres
```

Check service status:

```bash
docker compose ps
```

Stop PostgreSQL without deleting its persisted data:

```bash
docker compose down
```

The named volume is retained by this command. Removing volumes deletes persisted database data and should be done only when that is intended.

### JWT bearer authentication

ForgeStock validates JWT bearer tokens. It does not issue tokens or provide a user-registration or login endpoint.

Configure these values through the standard .NET configuration system:

| Configuration key | Environment variable |
|---|---|
| `Authentication:Jwt:Issuer` | `Authentication__Jwt__Issuer` |
| `Authentication:Jwt:Audience` | `Authentication__Jwt__Audience` |
| `Authentication:Jwt:SigningKey` | `Authentication__Jwt__SigningKey` |

When a signing key is configured, both issuer and audience are required. The UTF-8 signing key must be at least 32 bytes long.

Tokens must be signed, include an expiration time, and pass issuer, audience, signature, and lifetime validation as configured. The configured clock skew is one minute.

Use a trusted token issuer and appropriate secret storage outside local development. Never put a real signing key in committed JSON files, documentation, shell history, or sample requests.

## Database migrations

Entity Framework Core migrations are maintained by the Infrastructure project. Use the Host project as the startup project.

List migrations:

```bash
dotnet ef migrations list \
  --project src/ForgeStock.Infrastructure \
  --startup-project src/ForgeStock.Host
```

Apply pending migrations:

```bash
dotnet ef database update \
  --project src/ForgeStock.Infrastructure \
  --startup-project src/ForgeStock.Host
```

**Important:** `database update` applies all pending migrations to the configured database. Verify the connection target before running it. Never point local test commands at a database containing important development or production data.

For a clean local setup, configure the connection string first, start PostgreSQL, and then apply migrations before exercising database-backed API functionality.

## Running and verifying the application

Restore dependencies:

```bash
dotnet restore ForgeStock.slnx
```

Build:

```bash
dotnet build ForgeStock.slnx --configuration Release
```

Run tests:

```bash
dotnet test ForgeStock.slnx --configuration Release
```

Verify formatting:

```bash
dotnet format ForgeStock.slnx --verify-no-changes --no-restore
```

Run the host:

```bash
dotnet run --project src/ForgeStock.Host
```

Use the address reported by the host or the configured launch profile as the base URL for requests.

In Development, the generated OpenAPI document is available at `/openapi/v1.json`. The application does not enable this endpoint in other environments.

## Health monitoring

| Endpoint | Purpose | Expected healthy response |
|---|---|---|
| `/health` | Basic HTTP health | `200 OK` |
| `/health/live` | Process liveness | `200 OK` |
| `/health/ready` | Database readiness | `200 OK` when PostgreSQL is reachable |
| `/health/database` | Compatibility alias for readiness | `200 OK` when PostgreSQL is reachable |
| `/health/reconciliation` | Most recent reconciliation outcome | `200 OK` when healthy |

Database readiness returns `503` if the database cannot be reached. The response intentionally avoids exposing database exception details.

### Inventory reconciliation

A hosted background service runs inventory reconciliation at the configured interval. The default interval is one hour.

Configuration key:

`BackgroundJobs:InventoryReconciliationInterval`

Environment variable:

`BackgroundJobs__InventoryReconciliationInterval`

Use a valid .NET `TimeSpan` value, for example `01:00:00` for one hour.

The reconciliation status endpoint reports the latest execution state:

- `healthy`: the last execution succeeded and reported no mismatches.
- `degraded`: the last execution succeeded but reported mismatches.
- `failed`: the last execution failed.
- `not-run`: no execution has completed successfully or failed yet.

Non-healthy states return `503`. Investigate the application's logs and database health when reconciliation remains degraded or failed.

Reconciliation is an operational diagnostic; it does not mean the application has automatically repaired inconsistent inventory data.

## Correlation IDs and error handling

ForgeStock accepts an `X-Correlation-ID` request header when it contains one valid value of up to 128 allowed ASCII characters. Otherwise, the application generates a new identifier.

The response includes the correlation ID in the same header. Application logs use the identifier to associate related log entries.

Unhandled exceptions return a safe `500 Internal Server Error` problem response with a correlation ID. The exception details are logged server-side and are not exposed in the response body.

When investigating a failed request, retain the timestamp, route, HTTP status, and correlation ID. Do not include bearer tokens or secrets in bug reports.

## Troubleshooting

### Application fails during startup because the connection string is missing

Configure `ConnectionStrings__DefaultConnection` for the host process and restart it.

### PostgreSQL is unavailable

Check `docker compose ps`, inspect the PostgreSQL container logs, and verify that the configured host, port, database, username, and password match the local database.

### Protected endpoints return `401 Unauthorized`

Confirm that a bearer token is supplied and that the configured issuer, audience, signing key, signature, and expiration are correct. ForgeStock validates tokens but does not create them.

### Readiness returns `503 Service Unavailable`

Check database connectivity and application logs. Readiness deliberately returns a generic failure rather than exposing database exception details.

### Reconciliation reports `degraded` or `failed`

Review the status snapshot and server logs, including the correlation ID where available. Confirm the database is healthy and investigate the reported mismatch or failed execution. The status endpoint reports the latest check; it is not an automatic repair mechanism.

### Formatting verification fails

Run:

```bash
dotnet format ForgeStock.slnx
```

Then review the resulting changes before committing them.

## Operational safety

- Never commit `.env` files containing real credentials.
- Never commit real JWT signing keys or bearer tokens.
- Confirm the active database target before applying migrations.
- Use the dedicated integration-test database for integration tests.
- Treat reconciliation mismatches as signals to investigate, not proof that the system has repaired data.
- Keep production health and diagnostic endpoints appropriately restricted at the hosting/network layer if the deployment environment requires it.
