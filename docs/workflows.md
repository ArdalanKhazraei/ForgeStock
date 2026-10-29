# ForgeStock — Core Workflow Diagrams

This document explains how ForgeStock processes inventory operations, protects stock balances against concurrent updates, manages reservations, and monitors inventory consistency.

These diagrams describe the application's implementation rather than an idealized future architecture. The principal components are:

- **API:** HTTP endpoints and request validation.
- **Application:** use-case services that coordinate business operations.
- **Domain:** inventory entities and business invariants.
- **Infrastructure:** Entity Framework Core, PostgreSQL transactions, persistence constraints, and background reconciliation.

## 1. Stock operation lifecycle

Receipts, shipments, and adjustments are coordinated by the application layer through a transaction-backed persistence abstraction.

```mermaid
sequenceDiagram
    autonumber
    actor Client
    participant API as API Layer
    participant Service as InventoryOperationService
    participant Store as EF Operation Store
    participant DB as PostgreSQL
    participant Domain as Inventory Domain

    Client->>API: Submit stock operation
    API->>Service: Validate and execute request
    Service->>Store: Execute within transaction
    Store->>DB: Begin transaction

    opt Caller supplied OperationId
        Service->>DB: Look up idempotency record
        alt Matching operation already exists
            DB-->>Service: Existing operation key
            Service->>Service: Verify request matches original
            Service-->>API: Replay result or return conflict
        else No existing key
            DB-->>Service: Not found
        end
    end

    Service->>DB: Load product, warehouse and balance
    Service->>Domain: Apply receipt, shipment or adjustment
    Domain->>Domain: Enforce quantity invariants
    Domain-->>Service: Updated balance
    Service->>DB: Persist balance and movement
    DB-->>Store: Save successful
    Store->>DB: Commit transaction
    Store-->>Service: Operation result
    Service-->>API: Success or expected failure
    API-->>Client: HTTP response
```

### Important guarantees

- A stock operation and its movement-history record are persisted within the same transaction.
- A shipment cannot consume more than the available quantity.
- An adjustment may increase or decrease stock, but cannot reduce the balance below the domain or database constraints.
- An optional caller-supplied operation ID enables idempotent replay. Reusing that ID for a different request is a conflict, not a second stock mutation.
- The balance's application-managed GUID version is used as an optimistic concurrency token. Conflicting writes are detected and translated into an inventory concurrency failure.
- When no operation ID is supplied, the application generates an ID for the resulting movement, but does not establish a caller-keyed idempotency record.

A transaction ensures all-or-nothing persistence; optimistic concurrency and database uniqueness constraints address competing operations that a transaction alone would not prevent.

## 2. Warehouse-to-warehouse transfer

A transfer is a single business operation involving two inventory balances and two stock movements.

```mermaid
flowchart TD
    A["Receive transfer request"] --> B["Validate operation ID and warehouses"]
    B --> C["Begin database transaction"]
    C --> D{"Existing idempotency key?"}

    D -- Yes --> E["Verify original request"]
    E --> F{"Same operation details?"}
    F -- Yes --> G["Return replayed transfer result"]
    F -- No --> H["Return conflict"]

    D -- No --> I["Load active product and warehouses"]
    I --> J["Load or create source and destination balances"]
    J --> K["Claim caller-supplied operation ID"]
    K --> L["Decrease source on-hand quantity"]
    L --> M["Increase destination on-hand quantity"]
    M --> N["Create TransferOut movement"]
    N --> O["Create TransferIn movement"]
    O --> P["Save changes"]
    P --> Q{"All writes succeed?"}
    Q -- Yes --> R["Commit transaction"]
    Q -- No --> S["Roll back transaction"]
    R --> T["Return transfer result"]
    G --> T
```

### Transfer invariants

- The source and destination warehouses must be different.
- The product and both warehouses must exist and be active.
- The source must have enough available stock after accounting for reservations.
- Both movement records share the same operation ID and reference the other warehouse.
- The outbound movement has a negative quantity delta; the inbound movement has a positive quantity delta.
- Both balance updates and both movement records commit together. If persistence fails, the transaction is rolled back.
- A caller-supplied operation ID enables replay protection for a transfer.

The paired movement records preserve the transfer's audit trail while allowing the application to query movements by warehouse.

## 3. Reservation lifecycle

A reservation earmarks existing available stock without immediately reducing the on-hand quantity.

```mermaid
stateDiagram-v2
    [*] --> Active: Create reservation
    Active --> Fulfilled: Fulfill reservation
    Active --> Cancelled: Cancel reservation
    Fulfilled --> [*]
    Cancelled --> [*]
```

### Quantity changes

| Action | On-hand quantity | Reserved quantity | Available quantity |
|---|---:|---:|---:|
| Create reservation | Unchanged | Increases | Decreases |
| Cancel reservation | Unchanged | Decreases | Increases |
| Fulfill reservation | Decreases | Decreases | Unchanged by the reservation release itself |

Available quantity is calculated as:

`AvailableQuantity = OnHandQuantity - ReservedQuantity`

When a reservation is fulfilled, ForgeStock also creates a shipment movement with a negative quantity delta. The reservation state change, balance update, and movement record are performed within a transaction.

Reservations cannot be fulfilled or cancelled repeatedly after leaving the active state. The reservation lifecycle has three explicit statuses: `Active`, `Fulfilled`, and `Cancelled`.

## 4. Optimistic concurrency and idempotency

ForgeStock uses two complementary mechanisms.

### Optimistic concurrency

Each inventory balance has an application-managed GUID version. A successful domain mutation advances that version. Entity Framework Core uses it as a concurrency token when saving the balance.

If another operation changes the same balance first, the stale update fails rather than silently overwriting the newer balance.

The database also enforces uniqueness for the product/warehouse balance pair. This protects the case where concurrent requests attempt to create the first balance for the same pair.

### Idempotency

For stock operations and transfers, a caller can supply an operation ID.

```mermaid
flowchart TD
    A["Request includes OperationId"] --> B{"Key already claimed?"}
    B -- No --> C["Claim key in transaction"]
    C --> D["Perform stock mutation"]
    D --> E["Persist movement records"]
    E --> F["Commit key and stock changes"]
    B -- Yes --> G{"Request matches stored operation?"}
    G -- Yes --> H["Replay original result"]
    G -- No --> I["Return conflict"]
    C --> J{"Later write fails?"}
    J -- Yes --> K["Roll back key and stock changes"]
```

The key and stock mutation share a transaction. A failed operation does not leave behind a committed idempotency claim without its corresponding stock change.

When a matching operation has already committed, a retry can return the existing result instead of applying the stock change again. Reusing an operation ID with different operation details is rejected.

Idempotency and optimistic concurrency solve different problems: idempotency protects retries of the same logical request, while optimistic concurrency protects against competing updates to shared state.

## 5. Inventory reconciliation

The reconciliation checker compares the persisted on-hand balance with the aggregate movement quantity for each product/warehouse pair.

```mermaid
flowchart TD
    A["Scheduled reconciliation run"] --> B["Create scoped database context"]
    B --> C["Begin repeatable-read transaction"]
    C --> D["Read persisted on-hand balances"]
    C --> E["Aggregate movement deltas in PostgreSQL"]
    D --> F["Compare product/warehouse pairs"]
    E --> F
    F --> G{"Any mismatches?"}
    G -- No --> H["Record healthy result"]
    G -- Yes --> I["Record mismatch count and samples"]
    H --> J["Commit read transaction"]
    I --> J
    J --> K["Publish operational status"]
    K --> L["Expose reconciliation health endpoint"]
```

The checker uses a repeatable-read transaction so that the two queries observe a consistent database snapshot while stock operations may be running concurrently.

It considers pairs present in either the balance table or the movement aggregates. This allows it to detect both an incorrect persisted balance and movement history without a corresponding balance row.

The background service:

- Waits for the configured interval before its first run.
- Runs checks sequentially rather than overlapping its own executions.
- Logs discrepancies and exceptions.
- Continues after a failed run and tries again at the next interval.

The reconciliation check is diagnostic: it reports inconsistencies but does not automatically repair inventory data.

## 6. Operational health

ForgeStock separates process liveness, database readiness, and reconciliation health.

| Endpoint | What it establishes |
|---|---|
| `/health/live` | The HTTP process is responding |
| `/health/ready` | PostgreSQL can be reached |
| `/health/database` | Compatibility alias for database readiness |
| `/health/reconciliation` | The latest reconciliation outcome is healthy |

A running process does not necessarily mean PostgreSQL is available or inventory is reconciled. Monitoring should distinguish these conditions rather than treating one successful health check as proof of overall correctness.

## Related documentation

- [Architecture](architecture.md)
- [Design decisions](design-decisions.md)
- [API reference](api-reference.md)
- [Operations guide](operations.md)
- [API request examples](api-examples.http)
