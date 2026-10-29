
### 5. `docs/design-decisions.md`

Create this file to make the important business and engineering decisions explicit.

```markdown
# Design Decisions and Known Limitations

This document describes the current implementation's intended behavior.
The code, database constraints, and tests remain authoritative.

## 1. Inventory quantities

- Inventory quantities use `decimal`, with a maximum scale of three decimal
  places for stock quantities.
- On-hand and reserved quantities must remain nonnegative.
- Reserved quantity must not exceed on-hand quantity.
- Available quantity is `on-hand quantity - reserved quantity`.
- Shipping and reserving stock must not exceed available quantity.
- Product reorder levels are nonnegative and support three decimal places.
- Standard unit costs are nonnegative and support four decimal places.

Important invariants are validated in the Domain layer and reinforced by
PostgreSQL constraints where appropriate.

## 2. Transactions and persistence

Operations that change multiple related records must preserve atomicity.
A stock operation must not persist only part of its balance changes or audit
records.

PostgreSQL is used for relational integrity and integration testing.
The integration tests use a dedicated database whose name ends in `_test`;
the test database setup refuses an unsafe database name.

Foreign keys for core inventory and audit records use restrictive deletion
behavior. Product or warehouse deletion must not silently erase historical
inventory records.

## 3. Concurrency

Inventory balances use an application-managed GUID concurrency token.
A successful balance mutation advances the token, allowing EF Core to detect
stale writes.

A transaction alone is not sufficient to prevent concurrent lost updates.
Concurrency handling and database uniqueness constraints are part of the
correctness strategy.

Concurrency failures should be translated into predictable application/API
outcomes rather than leaking database implementation details.

## 4. Stock movement history

Stock movements are audit records with signed quantity deltas:

- Receipt and TransferIn movements have positive deltas.
- Shipment and TransferOut movements have negative deltas.
- Adjustment movements may add or remove stock.
- Transfer movements identify a different related warehouse.
- Movement references and operation identifiers support traceability.

Stock movements are treated as immutable history by the application.
Database constraints validate important sign and transfer relationships.

## 5. Idempotency

Supported inventory operations accept operation identifiers to detect
replays. The persisted idempotency record captures identifying request data,
including the transfer destination when applicable.

A replay with matching request data should not apply the same operation a
second time. Reusing an identifier for incompatible operation data must be
handled as a conflict.

Idempotency behavior is scoped to the operations implemented by the current
application; it should not be assumed for arbitrary future endpoints.

## 6. Reservation lifecycle

Reservations support these states:

- `Active`
- `Fulfilled`
- `Cancelled`

Only active reservations can be completed or cancelled. Completed
reservations have a completion timestamp; active reservations do not.

Reservation operations must keep reserved and on-hand quantities consistent
with the reservation lifecycle.

## 7. Product stock policy and reporting

Low-stock reporting follows the current product-level policy:

- A product is considered low-stock when available quantity is less than or
  equal to its positive reorder level.
- A reorder level of zero disables low-stock alerts.
- The reorder level is shared across warehouses for a product.
- Only persisted inventory-balance rows are reported.

Inventory valuation uses on-hand quantity multiplied by standard unit cost.
Reserved inventory remains included in this value. The total covers all
matching balances, not just the current page.

The current implementation does not provide multi-currency conversion,
forecasting, FIFO costing, weighted-average costing, or historical cost
layers. The valuation report is a standard-unit-cost estimate, not a full
accounting valuation ledger.

## 8. Reporting date ranges

Reporting endpoints use UTC timestamps.

- Summary endpoints document inclusive time bounds.
- Movement trends use a half-open interval: start inclusive, end exclusive.
- Half-open trend intervals allow adjacent windows to be combined without
  counting a movement twice at a shared boundary.

Clients should send explicit UTC timestamps, for example
`2026-10-01T00:00:00Z`.

## 9. Authentication and authorization

The Host configures JWT bearer validation using issuer, audience, and signing
key settings.

The application validates tokens; it does not currently issue tokens or
provide user registration and login endpoints. Token issuance is expected to
be provided by a trusted issuer configured to match the API's validation
settings.

Catalog read endpoints are public in the current implementation. Catalog
write operations and inventory history/report endpoints require authorization.
Verify the specific endpoint configuration before changing access policy.

Secrets must be provided through local user secrets, environment variables,
or an appropriate deployment secret manager. Never commit signing keys or
production credentials.

## 10. Background reconciliation

The hosted reconciliation service runs at a configurable interval, defaulting
to one hour. It waits for the first interval before its initial run and does
not overlap its own executions.

Each run uses a fresh dependency-injection scope. Failures are logged and
do not permanently stop the worker; another attempt is made after the next
interval. Cancellation during host shutdown is propagated.

The reconciliation health endpoint exposes the last execution state,
mismatch count, and failure information. A non-healthy status does not
necessarily mean the HTTP process is down.

## 11. Error handling and diagnostics

The Host registers Problem Details and a global exception handler. Request
correlation middleware provides a correlation ID for diagnostics.

Detailed exception information should remain in server logs and must not be
exposed to API clients. Readiness endpoints should return safe responses
without disclosing database connection details.

## 12. Known limitations

- No built-in JWT issuance or user-management API.
- No frontend application is included.
- No multi-tenant data isolation is implemented.
- No multi-currency valuation or advanced costing method is implemented.
- The background reconciliation service is periodic, not a distributed job
  scheduler.
- The CI workflow is committed locally but executes on GitHub only after the
  repository is pushed and the workflow runs there.

Optional features such as suppliers, purchase orders, lot/expiry tracking,
serial numbers, notifications, and an outbox should be added only after
their business requirements and consistency guarantees are defined.