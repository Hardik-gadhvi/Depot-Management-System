# DMS — Depot Management System

Inventory and procurement for a bus-depot network: purchase requests flow through
approval into orders, goods are received against those orders, and every stock
movement is recorded so a balance can be reconciled back to the document that
produced it.

.NET 8 · PostgreSQL · Angular 18 · Redis

---

## What it does

| Module | |
|---|---|
| **Procurement** | Purchase requests (draft → submitted → approved/rejected/cancelled), purchase orders raised against approved requests, goods receipts posted to the ledger |
| **Inventory** | Stock balances, movement ledger, stock issue, parts catalogue, category tree |
| **Tyres** | Tyre register with fit / remove / scrap lifecycle, swap-on-fit, installation history per vehicle |
| **Reports** | Stock summary by depot or category, procurement over a period, low stock — each exportable to CSV |
| **Administration** | Users, role assignment scoped to a division or depot, roles, divisions, depots |
| **Account** | Profile with photo, phone, email and password change; per-user preferences |
| **Everywhere** | Global search (Ctrl K), an attention bell computed from live state, light/dark theming |

---

## Architecture

```
API              controllers, middleware, filters, auth, Swagger
  ↓
Application      DTOs · interfaces · validators · specifications
  ↓
Infrastructure   EF Core, repositories, services, caching, seeding
  ↓
Core             entities · enums · exceptions · workflow      (no dependencies)
```

`Core` has no project references at all — the domain, including the purchase
request state machine, does not know that a database or an HTTP request exists.

**Where things live, and why**

| Concern | Location | Reason |
|---|---|---|
| Workflow rules | `Core/Workflow` | A business rule, not a persistence or transport concern |
| Query shapes | `Application/Specifications` | Reusable, testable, keeps the repository generic |
| `SpecificationEvaluator` | `Infrastructure` | The only place that knows a specification becomes EF Core calls |
| `ICurrentUserService` impl | `API` | Reads `HttpContext`, which is an API concern |

---

## Running it

### Locally

Needs PostgreSQL on `localhost:5432`. Redis is **optional** — without a
`ConnectionStrings:Redis` value the cache falls back to an in-process store, so
the app runs unchanged.

```bash
dotnet ef database update --project Infrastructure --startup-project API
dotnet run --project API
```

```bash
cd Client && npm install && npm start
```

API on `https://localhost:5001`, client on `http://localhost:4200`,
Swagger at `/swagger`.

The seeder creates the three roles and one administrator on first run —
credentials in `API/appsettings.Development.json`.

### With Docker

```bash
cp .env.example .env    # then set JWT_KEY — compose refuses to start without it
docker compose up --build
```

Everything on `http://localhost:8080`. nginx serves the client and proxies
`/api` to the API, so the two share an origin — which is why the refresh cookie
can use `SameSite=Strict` in this configuration and needs `None` locally.

---

## Security

- **Access tokens live in memory only.** Never in `localStorage`, so an XSS
  payload cannot read one. A page reload starts with no token and performs a
  silent refresh during bootstrap.
- **Refresh tokens are httpOnly cookies**, stored as a SHA-256 hash. A database
  disclosure cannot be replayed.
- **Rotation with reuse detection.** Every refresh issues a new token. Presenting
  one that was already rotated is treated as theft and revokes every session for
  that user.
- **CSRF**: `/api/auth/refresh` and `/logout` require a non-simple header, which
  forces a CORS preflight answered against an explicit origin allow-list.
- **Separation of duties**: the person who raises a purchase request cannot
  approve it. Administrators are not exempt.
- **Row-level scoping.** A depot manager sees their depot, a division manager
  every depot in their division, an administrator everything. The scope rides in
  the token as claims and is applied by the specifications, so a list, its detail
  view, its export, the reports, the dashboard and the search box are all filtered
  by the same rule. Writes are guarded separately, because a write names its depot
  outright rather than being filtered into place.
- **Lock-out guards.** The last role cannot be withdrawn from a user, nobody can
  deactivate their own account or drop their own administrator role, and the last
  active administrator cannot be removed by any route.
- **Uploads are identified by content, not by header.** A profile photo's type is
  read from its bytes; the browser's `Content-Type` is ignored, so a document
  cannot be stored as an image and served back as something executable.
- The acting user always comes from the validated token, never the request body.

---

## Stock integrity

The part of the system that most needs to be right.

- Receipts and issues share one `StockPoster`, so the balance, the audit row and
  the running total are produced by a single piece of code.
- `StockLedgerHistory.BalanceAfter` makes the ledger **self-verifying**: replaying
  the movements for a part must land on its current balance.
- A `CHECK` constraint enforces non-negative stock. The service checks first so
  the caller gets a useful message; the constraint is the guarantee.
- `xmin` is the concurrency token, so two simultaneous receipts cannot silently
  lose one another's update.
- Duplicate posting is blocked twice: an idempotency key makes an identical retry
  safe, and cumulative-received-versus-ordered stops double submission generally.

---

## Testing

```bash
dotnet test
```

221 tests. The workflow state machines, the authorization rules and the
validators are pure functions and are tested exhaustively. Everything touching
data runs against **SQLite rather than EF's InMemory provider** — InMemory
ignores foreign keys, transactions and unique indexes, so it would pass tests the
real schema rejects. Several tests exist specifically to prove a query
*translates*: a `GROUP BY` EF cannot turn into SQL fails at runtime, not at build.

What SQLite cannot reproduce is called out on the tests that would need it, and
verified against PostgreSQL instead: the `xmin` concurrency token, the `CHECK`
constraint, `SUM` and `ORDER BY` over `decimal`, and sequences. Where a feature
depends on one of those — document numbering — the fallback path is the one the
suite exercises, and that is stated in the code rather than left to be
discovered.

---

## API conventions

Every non-2xx response uses one shape:

```json
{ "success": false, "message": "...", "errors": [], "traceId": "..." }
```

`traceId` matches the `X-Correlation-Id` response header and the server log
entry, so a user's report can be looked up directly.

| Status | Meaning |
|---|---|
| 401 | Not authenticated, or the session expired |
| 403 | Authenticated but not permitted |
| 404 | The referenced record does not exist |
| 409 | Duplicate, or a concurrent modification |
| 422 | Validation failure or a business rule refusal |

List endpoints return `PagedResponse<T>` and accept `pageNumber`, `pageSize`
(capped at 100), `search`, `sortBy` and `sortDescending`. Sort columns are
whitelisted per specification — an arbitrary property name is neither translatable
nor safe to accept.

---

## Known gaps

Every screen the sidebar advertises is built. What is deliberately absent:

- **No mail transport.** So a password reset is performed by an administrator
  rather than emailed, and changing your own email costs your current password
  instead of a confirmation link. The screens say so rather than implying a
  message was sent.
- **No vehicle master data.** A tyre installation records a vehicle registration
  as text rather than a foreign key, because inventing a reference that resolves
  to nothing would be worse than recording what is actually known.
- **Search is `contains`, so no index serves it.** Fine at this size; the answer
  at scale is a PostgreSQL trigram index or a full-text column, and that is a
  change inside one service.
- **Notifications are computed, not stored.** There is nothing to deliver them
  to a user who is not looking at the application, and a stored count goes stale
  the moment somebody acts.

**Deliberately not done:** moving service implementations from `Infrastructure`
into `Application`. They use `DbContext` and EF LINQ directly, and `Application`
references only `Core` — so the move would mean either giving `Application` a
persistence dependency, which defeats the layering, or rewriting services that
genuinely need the context. The boundary is already where it matters: `Core`
depends on nothing and `Application` has no EF reference.
