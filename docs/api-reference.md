# ForgeStock API Reference

ForgeStock exposes a REST-style HTTP API for product and warehouse management, inventory history, reservations, transfers, and reporting.

## Base URL and API schema

All application routes are relative to the host's base URL. The examples below use `/api` paths; replace the host and port with those used by your local environment.

In the Development environment, the application exposes its generated OpenAPI document at:

`/openapi/v1.json`

The OpenAPI endpoint is enabled only in Development. The application does not configure a Swagger UI.

## Authentication

ForgeStock uses JWT bearer-token validation. Send the token in the standard HTTP header:

`Authorization: Bearer <access-token>`

The application validates tokens; it does not provide an endpoint for issuing tokens.

Authentication requirements vary by endpoint and are listed below. Protected endpoints require a valid token configured for the application's issuer, audience, signing key, and token lifetime rules.

## Common conventions

### Identifiers

Resource identifiers are GUIDs. Use the identifier returned when a resource is created.

### Pagination

Paginated list endpoints use:

| Parameter | Default | Rules |
|---|---:|---|
| `page` | `1` | Must be at least 1 |
| `pageSize` | `20` | Must be between 1 and 100 |

Paginated responses contain `items`, `page`, `pageSize`, `totalCount`, and `totalPages`.

### Date and time filters

Date-time filters accept ISO 8601 date-time values. Use explicit UTC values ending in `Z` for predictable results.

Check each endpoint's description for whether the upper time boundary is inclusive or exclusive.

### Errors

Validation failures return HTTP `400` with a validation-problem response. Other common responses include:

| Status | Meaning |
|---|---|
| `200 OK` | Request completed successfully |
| `201 Created` | Resource created |
| `400 Bad Request` | Invalid query parameters or request data |
| `401 Unauthorized` | A valid authentication token is required or was not supplied |
| `404 Not Found` | Requested resource does not exist |
| `409 Conflict` | Request conflicts with an existing resource or business rule |
| `500 Internal Server Error` | Unexpected server error |

Unhandled exceptions use a safe problem response and include a correlation ID. Internal exception details are logged server-side rather than returned to clients.

---

## Products

### `POST /api/products/`

Create a product. **Authentication required.**

Request body:

- `sku`
- `name`
- `reorderLevel`
- `standardUnitCost`

Returns `201 Created` with the created product and its location. Invalid data returns `400`; a conflicting SKU or other supported conflict returns `409`.

### `GET /api/products/`

List products. Authentication is not required.

Query parameters:

| Parameter | Description |
|---|---|
| `search` | Optional search matching SKU or name |
| `isActive` | Optional active-status filter |
| `page`, `pageSize` | Pagination |
| `sortBy` | `sku` or `name`; defaults to `sku` |
| `sortDirection` | `asc` or `desc`; defaults to `asc` |

Invalid pagination or sorting parameters return `400`.

### `GET /api/products/{id}`

Get a product by GUID. Authentication is not required. Returns `404` if it does not exist.

### `PUT /api/products/{id}`

Rename a product. **Authentication required.**

Request body:

- `name`

Returns the updated product. Invalid names return `400`; a missing product returns `404`.

### `PATCH /api/products/{id}/active`

Activate or deactivate a product. **Authentication required.**

Request body:

- `isActive` — Boolean

Returns the updated product or `404` if it does not exist.

### `PUT /api/products/{id}/stock-policy`

Update a product's stock policy. **Authentication required.**

Request body:

- `reorderLevel`
- `standardUnitCost`

Both values must comply with the application's validation rules. Returns the updated product, `400` for invalid values, `404` for a missing product, or `409` for a supported conflict.

---

## Warehouses

### `POST /api/warehouses/`

Create a warehouse. **Authentication required.**

Request body:

- `code`
- `name`

Returns `201 Created`. Invalid data returns `400`; a conflicting warehouse code returns `409`.

### `GET /api/warehouses/`

List warehouses. Authentication is not required.

Query parameters:

| Parameter | Description |
|---|---|
| `search` | Optional search matching code or name |
| `isActive` | Optional active-status filter |
| `page`, `pageSize` | Pagination |
| `sortBy` | `code` or `name`; defaults to `code` |
| `sortDirection` | `asc` or `desc`; defaults to `asc` |

### `GET /api/warehouses/{id}`

Get a warehouse by GUID. Authentication is not required. Returns `404` if it does not exist.

### `PUT /api/warehouses/{id}`

Rename a warehouse. **Authentication required.**

Request body:

- `name`

Returns the updated warehouse or the appropriate validation/not-found response.

### `PATCH /api/warehouses/{id}/active`

Activate or deactivate a warehouse. **Authentication required.**

Request body:

- `isActive` — Boolean

Returns the updated warehouse or `404` if it does not exist.

---

## Inventory balances and history

All endpoints in this section require authentication.

### `GET /api/inventory/balances/`

Return a paginated inventory-balance report.

Optional query parameters:

- `productId`
- `warehouseId`
- `page`
- `pageSize`

The report includes on-hand, reserved, and available quantities by product and warehouse.

### `GET /api/inventory/movements/`

List stock movement history, newest first.

Optional query parameters:

- `productId`
- `warehouseId`
- `type`
- `reference`
- `operationId`
- `occurredFromUtc`
- `occurredToUtc`
- `page`
- `pageSize`

Supported movement types are `Receipt`, `Shipment`, `Adjustment`, `TransferIn`, and `TransferOut`. Date bounds are inclusive. The start date cannot be later than the end date.

### `GET /api/inventory/reservations/`

List reservation history, newest first.

Optional query parameters:

- `productId`
- `warehouseId`
- `reference`
- `status`
- `createdFromUtc`
- `createdToUtc`
- `completedFromUtc`
- `completedToUtc`
- `page`
- `pageSize`

Supported statuses are `Active`, `Fulfilled`, and `Cancelled`. Date bounds are inclusive. Completion-date filters exclude reservations that have not completed.

---

## Inventory reports

All endpoints in this section require authentication.

### `GET /api/inventory/reports/low-stock`

Report persisted product/warehouse balances whose available quantity is at or below a positive product reorder level.

Optional query parameters:

- `productId`
- `warehouseId`
- `page`
- `pageSize`

A reorder level of zero disables low-stock alerts.

### `GET /api/inventory/reports/valuation`

Report inventory valuation using on-hand quantity multiplied by standard unit cost.

Optional query parameters:

- `productId`
- `warehouseId`
- `page`
- `pageSize`

The reported total covers all matching inventory balances, not only the current page. Reserved inventory remains included in valuation.

This is standard-unit-cost valuation, not FIFO, weighted-average costing, or multi-currency valuation.

### `GET /api/inventory/reports/movements/summary`

Summarize stock movements and signed quantity deltas by movement type.

Required query parameters:

- `fromUtc`
- `toUtc`

Optional query parameters:

- `productId`
- `warehouseId`

The date window is inclusive at both ends.

### `GET /api/inventory/reports/movements/trends`

Return daily UTC receipt and shipment trends.

Required query parameters:

- `fromUtc`
- `toUtc`

Optional query parameters:

- `productId`
- `warehouseId`

The time window is half-open: `fromUtc` is inclusive and `toUtc` is exclusive. Every UTC day in the range is returned, including days without matching movements. The start must be earlier than the end.

### `GET /api/inventory/reports/reservations/summary`

Summarize reservations over an inclusive UTC creation-time window.

Required query parameters:

- `fromUtc`
- `toUtc`

Optional query parameters:

- `productId`
- `warehouseId`

### `GET /api/inventory/reports/transfers/summary`

Summarize stock transfers by source and destination warehouse.

Required query parameters:

- `fromUtc`
- `toUtc`

Optional query parameters:

- `productId`
- `sourceWarehouseId`
- `destinationWarehouseId`

The date window is inclusive at both ends. Each transfer is counted once using its `TransferOut` movement. The source and destination warehouse filters must not refer to the same warehouse.

---

## Health and operational endpoints

These endpoints do not require authentication.

### `GET /health`

Returns a basic application health response.

### `GET /health/live`

Checks whether the HTTP process is responding. It deliberately does not depend on PostgreSQL.

### `GET /health/ready`

Checks database readiness. Returns `200` when the database can be reached and `503` when readiness cannot be established.

### `GET /health/database`

Compatibility alias for the database readiness check.

### `GET /health/reconciliation`

Returns the latest inventory reconciliation status snapshot, including the last start/completion timestamps, whether the last execution succeeded, the mismatch count, consecutive failures, and the last error timestamp.

A healthy reconciliation status returns `200`. A status of `not-run`, `failed`, or `degraded` returns `503`.

---

## Related documentation

- [Architecture](architecture.md)
- [Design decisions](design-decisions.md)
- [API request examples](api-examples.http)
- [Operational guide](operations.md)
