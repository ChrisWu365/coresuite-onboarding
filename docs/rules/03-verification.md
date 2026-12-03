# Verifiability & Testing Standards

To guarantee zero-defect business logic, all code must satisfy the layers of verification below:

## 1. Compile-Time & State Machine Constraints
- **Make Illegal States Unrepresentable**: Use strongly-typed C# `enum` types for all document/workflow statuses. Raw strings are forbidden.
- **Explicit State Machines**: Any entity with lifecycle transitions (approvals, stock movements, ticket workflows) MUST use the `Stateless` library (`StateMachine<TState, TTrigger>`) with explicit guard clauses. Throw domain exceptions on invalid transitions.

## 2. Domain Invariants & Property-Based Testing
- Encapsulate state mutations inside domain entity methods and assert **domain invariants** at the end of every mutation.
- For core calculation engines (tax, discounts, proration, stock allocation, scheduling overlaps), write **Property-Based Tests** using **CsCheck** generating at least 1,000 randomized edge cases (zeros, negatives, tiny decimals, rounding boundaries) to prove invariants hold universally.

## 3. Real Database Integration Tests (Testcontainers)
- Write end-to-end API integration tests using **xUnit** + **Testcontainers.PostgreSql**.
- **EF Core InMemory provider is strictly forbidden** (it masks SQL transaction isolation, row locks, and constraint violations).
- Every critical vertical slice must include: (1) Happy path test, (2) Invalid state transition test, and (3) Unauthorized/Forbidden (403) access test.

## 4. Browser End-to-End Tests (Playwright)
- E2E tests live in `frontend/e2e/` and use `@playwright/test` (Chromium only). They run against the **real Compose stack** through Caddy (`https://localhost`), never against mocks or the Vite dev server.
- Keep this layer thin: **one happy-path journey per user-facing slice** plus the access-control journey (sign in, sign out). Business rules, validation and edge cases belong in unit and integration tests, which are faster and more precise.
- Locate elements by role, label or visible text (`getByRole`, `getByLabel`, `getByText`), not by CSS classes or test ids.
- Tests share one database and one seeded admin, so they run with a single worker and must create uniquely named data rather than depend on a clean database.
- Credentials come from `ADMIN_EMAIL` / `ADMIN_PASSWORD`; never hard-code them in a spec.
- Run locally with `cd frontend && npm run e2e` against a running stack. CI runs the same command in the `e2e` job, and deployment waits for it.

## 5. Static Analysis (SonarCloud)
- The SonarCloud quality gate in CI (`sonar` job) is the single authority. Nothing is deployed when it fails.
- In CI the backend and frontend unit / integration tests run **once**, with coverage, inside the `sonar` job (Vitest in the background alongside the backend build). The `backend` job is the `-warnaserror` build; the `backend` / `frontend` jobs run the tests themselves only for fork pull requests, which get no Sonar secret. Documentation-only changes (`docs/**`, `*.md`) do not trigger the pipeline.
- Local feedback is advisory and comes from **SonarQube for IDE** in connected mode, so the editor applies the same rules as the server. The binding is committed in `.vscode/settings.json`; each developer installs the recommended extension and signs in once (the token stays in the IDE's secret storage, never in the repository).
- Do not run `sonar-scanner` locally and do not add a blocking pre-commit hook: a full scan is slow, needs a token on every machine, and duplicates the CI gate.
- The gate requires 80% coverage on new code. Backend coverage comes from `dotnet test`, frontend coverage from Vitest (`npm run test:coverage`, lcov). Playwright tests do not count toward coverage. Never exclude application code from coverage to pass the gate.
- IDE analysis covers only open files and does not compute coverage or duplication, so a clean editor does not guarantee a green gate.

## 6. Acceptance Criteria Traceability
- Acceptance Criteria live in each slice doc (`docs/slices/NN-*.md`, section `## Acceptance Criteria`) with stable IDs `AC-NN.n` in Given-When-Then form. They are the checklist for tests and implementation; IDs are never renumbered (a dropped AC is struck through, a new one gets the next number).
- Each AC is covered by at least one automated test at the cheapest layer that proves it (domain / unit, then integration, then E2E). Name the AC ID in the test: a `[Trait("AC", "AC-03.4")]` attribute in xUnit, the ID at the start of the Vitest / Playwright test title (`it('AC-03.4 rejects …')`). One test may cover several ACs; list them all.
- A cycle's Human Gate 2 report lists every AC in scope with its covering test(s). An AC without a test is a gap, never silently accepted.
- Known gaps in implemented slices are listed under `### Gaps` (IDs `GAP-NN.n`) in the slice doc; each is either scheduled into a plan or explicitly accepted by the human there.

