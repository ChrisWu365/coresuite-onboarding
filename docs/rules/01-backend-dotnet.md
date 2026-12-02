# Backend Engineering Rules (.NET 10)

## 1. Locked Tech Stack
- **Runtime & Language**: .NET 10 (LTS) / C# 14 with `<Nullable>enable</Nullable>` and `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.
- **Web Framework**: ASP.NET Core **Controllers** (`[ApiController]`), kept strictly thin (≤ 15 lines per action).
  - Controllers are ONLY responsible for HTTP routing, `[Authorize]` policy enforcement, model binding, and delegating execution to the vertical slice `Handler`.
  - **NEVER** put business logic, `DbContext` queries, or state transitions inside a Controller.
  - Every action MUST declare explicit return types (`ActionResult<TResponse>`) so the generated OpenAPI specification is 100% accurate for the frontend.
- **AuthN / AuthZ**: **OpenIddict** embedded in `CoreSuite.Api`, backed by PostgreSQL (OAuth2 / OIDC Authorization Code Flow + PKCE).
- **Persistence**: EF Core 10 + Npgsql (PostgreSQL 16).
- **Validation & State Machines**: `FluentValidation` for request validation; `Stateless` for domain state transitions.

## 2. Architecture: Modular Monolith with Vertical Slices
Traditional N-Layer (Controller-Service-Repository) architecture is prohibited. Enforce this exact structure:
```text
backend/
├── CoreSuite.slnx
├── src/
│   ├── CoreSuite.Api/                  # Entrypoint, OpenIddict setup, global error handling, OpenAPI export
│   ├── CoreSuite.SharedKernel/         # Base entities, Result<T>, domain event dispatcher, audit interceptors
│   └── Modules/                        # Isolated business modules (NO cross-module SQL joins!)
│       ├── CoreSuite.Modules.Identity/ # Users, roles, permissions
│       └── CoreSuite.Modules.[Name]/   # Domain module (e.g., Inventory, Sales, Hr)
│           └── Features/               # Vertical slices
│               └── CreateOrder/        # Self-contained: Endpoint + Command + Validator + Handler
└── tests/
    ├── CoreSuite.UnitTests/
    └── CoreSuite.IntegrationTests/
```
- **Strict Module Boundaries**: Module A must NEVER access Module B's `DbContext` or tables directly. Cross-module communication is allowed ONLY via public query interfaces (`IModuleBQueries`) or domain events.
- **Audit Trail**: Core business entities must inherit from `AuditableEntity` (`CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy` in UTC).
