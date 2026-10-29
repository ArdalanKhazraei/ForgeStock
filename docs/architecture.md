# Architecture and Data Model

## Architectural style

ForgeStock is a modular monolith. The application is deployed as one
ASP.NET Core Host, with separate projects for domain rules, use cases,
HTTP contracts, and infrastructure.

```mermaid
flowchart TD
    Client[HTTP Client] --> Host[ForgeStock.Host]
    Host --> Api[ForgeStock.Api]
    Host --> Infra[ForgeStock.Infrastructure]
    Api --> App[ForgeStock.Application]
    Infra --> App
    App --> Domain[ForgeStock.Domain]
    Infra --> Domain
    Infra --> Db[(PostgreSQL)]
```

## Project responsibilities

| Project | Responsibility |
|---|---|
| `ForgeStock.Domain` | Domain entities, lifecycle rules, and business invariants |
| `ForgeStock.Application` | Use cases, application models, and persistence abstractions |
| `ForgeStock.Infrastructure` | EF Core, PostgreSQL stores, migrations, and reconciliation |
| `ForgeStock.Api` | HTTP endpoints, request/response contracts, and HTTP result mapping |
| `ForgeStock.Host` | Startup, dependency injection, middleware, authentication, health endpoints, and hosted services |

The dependency direction keeps the Domain independent of HTTP and EF Core.
The API depends on Application, not Infrastructure. Host composes API and
Infrastructure at startup.

## Persistence model

All application tables use the PostgreSQL `inventory` schema.

```mermaid
erDiagram
    PRODUCTS ||--o{ INVENTORY_BALANCES : has
    WAREHOUSES ||--o{ INVENTORY_BALANCES : stores
    PRODUCTS ||--o{ STOCK_MOVEMENTS : records
    WAREHOUSES ||--o{ STOCK_MOVEMENTS : movement_location
    WAREHOUSES o|--o{ STOCK_MOVEMENTS : related_transfer_location
    PRODUCTS ||--o{ STOCK_RESERVATIONS : reserved_for
    WAREHOUSES ||--o{ STOCK_RESERVATIONS : reserved_at
    PRODUCTS ||--o{ STOCK_OPERATION_IDEMPOTENCY : identifies
    WAREHOUSES ||--o{ STOCK_OPERATION_IDEMPOTENCY : operation_location
    WAREHOUSES o|--o{ STOCK_OPERATION_IDEMPOTENCY : related_location

    PRODUCTS {
        uuid id PK
        string sku UK
        string name
        boolean is_active
        decimal reorder_level
        decimal standard_unit_cost
    }

    WAREHOUSES {
        uuid id PK
        string code UK
        string name
        boolean is_active
    }

    INVENTORY_BALANCES {
        uuid id PK
        uuid product_id FK
        uuid warehouse_id FK
        decimal on_hand_quantity
        decimal reserved_quantity
        uuid version
    }

    STOCK_MOVEMENTS {
        uuid id PK
        uuid product_id FK
        uuid warehouse_id FK
        uuid related_warehouse_id FK
        int type
        decimal quantity_delta
        string reference
        uuid operation_id
        datetime occurred_at_utc
        string actor_id
    }

    STOCK_RESERVATIONS {
        uuid id PK
        uuid product_id FK
        uuid warehouse_id FK
        decimal quantity
        string reference
        int status
        datetime created_at_utc
        datetime completed_at_utc
    }

    STOCK_OPERATION_IDEMPOTENCY {
        uuid operation_id PK
        uuid product_id FK
        uuid warehouse_id FK
        uuid related_warehouse_id FK
        int type
        decimal quantity_delta
        string reference
        datetime created_at_utc
    }
```

This is a conceptual overview of the mapped entities and relationships.
EF Core configuration and migrations remain authoritative for exact column
types, constraint names, indexes, and nullability.

## Important relationships

- A product can have balances in multiple warehouses.
- A warehouse can store multiple products.
- Each inventory balance identifies a product/warehouse pair; that pair is
  unique in the database.
- Stock movements record signed quantity changes. Transfer movements also
  identify the related warehouse.
- Reservations track a quantity for a product and warehouse and move through
  the supported reservation lifecycle.
- Idempotency records store the identifying data used to detect replays and
  mismatched requests for supported inventory operations.

## Request flow

1. ASP.NET Core Host receives the HTTP request.
2. Correlation middleware establishes the request correlation ID.
3. Authentication and authorization middleware validate access where required.
4. API endpoints bind requests and map application outcomes to HTTP results.
5. Application services coordinate use-case behavior through abstractions.
6. Infrastructure implements persistence with EF Core and PostgreSQL.
7. Database constraints and concurrency controls protect important invariants.

## Operational components

- **Liveness:** `/health` and `/health/live`.
- **Database readiness:** `/health/ready` and `/health/database`.
- **Reconciliation diagnostics:** `/health/reconciliation`.
- **Background reconciliation:** a hosted service runs checks at a configured
  interval and records the latest status.

See [design-decisions.md](design-decisions.md) for business semantics and
known limitations.

## Workflow Diagrams

For sequence diagrams and detailed flows covering inventory operations, stock transfers, reservations, idempotency, concurrency, and reconciliation, see [Core Workflows and Transaction Diagrams](workflows.md).