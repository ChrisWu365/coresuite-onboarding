# Verifiability & Testing Standards

To guarantee zero-defect business logic, all code must satisfy the layers of verification below:

## 1. Compile-Time & State Machine Constraints
- **Make Illegal States Unrepresentable**: Use strongly-typed C# `enum` types for all document/workflow statuses. Raw strings are forbidden.
- **Explicit State Machines**: Any entity with lifecycle transitions (approvals, stock movements, ticket workflows) MUST use the `Stateless` library (`StateMachine<TState, TTrigger>`) with explicit guard clauses. Throw domain exceptions on invalid transitions.

## 2. Domain Invariants & Property-Based Testing
- Encapsulate state mutations inside domain entity methods and assert **domain invariants** at the end of every mutation.
- For core calculations and guards (tax, discounts, proration, stock allocation, scheduling overlaps, activation readiness), write **Property-Based Tests** using **CsCheck** generating at least 1,000 randomized edge cases (zeros, negatives, tiny decimals, rounding boundaries) to prove invariants hold universally. CsCheck is approved for the unit test project only (central package version; first use `EmployeeActivationTests.cs`). Keep the logic under test a pure function (`ActivationReadiness.Evaluate`) so the property test needs no database.

## 3. Real Database Integration Tests (Testcontainers)
- Write end-to-end API integration tests using **xUnit** + **Testcontainers.PostgreSql**.
- **EF Core InMemory provider is strictly forbidden** (it masks SQL transaction isolation, row locks, and constraint violations).
- Every critical vertical slice must include: (1) Happy path test, (2) Invalid state transition test, and (3) Unauthorized/Forbidden (403) access test.
- **Lock tests**: every row lock has a test that holds the lock from a second connection and proves the request waits (`SendWhileRowIsLockedAsync`, `BlockedRequest.WaitAsync`). Each lock test is seen failing with the handler's lock removed; state that in the Human Gate 2 report. When the locked table is referenced by a foreign key, hold `FOR NO KEY UPDATE` in the test: a plain `FOR UPDATE` also blocks the FK's key-share lock and passes without the handler lock (`EmployeeUploadLockTests`). When the request itself updates the locked row without changing a key (a status transition), hold `FOR KEY SHARE`: `NO KEY UPDATE` also blocks the request's own UPDATE and passes without the handler lock (`ContractConcurrencyTests`, found 2026-12-05).
- **Test kits**: per-area helpers (`EmployeeTestKit`, `EmployeeSiteKit`, `ReviewTestKit`, `PortalTestKit`, `EmployeeActivationKit`, `EmployeeOffboardingKit`, `DashboardKit`) create data and wrap requests; add to the area's kit instead of repeating setup. Reach an entity status only through the entity (`ContractKit.MoveToAsync(status, id)` loads, fires the transitions, saves), never raw SQL on `status`. Email is faked by `RecordingEmailSender` (`ApiFactory.cs`): it records attachments and has `BeforeSend` / `BeforeSendBatch` hooks to gate or throw, `ShapeBatchResults` to alter batch results and a `BatchRequests` count, all reset in `finally` (safe because the shared collection runs serially). A forced save failure uses a fake `ICurrentUser` whose actor exceeds `audit_logs.actor` (100 characters). A unique-index catch is reached by an uncommitted raw insert under `SET LOCAL session_replication_role = replica` (foreign-key triggers off, so the handler gets past its lock and pre-check and meets the index; needs the Testcontainers superuser, see `EmployeeSiteConstraintTests`).
- **Resend sender tests**: wire the real `AddResendEmail` and swap the primary handler for a fake `HttpMessageHandler` (`ResendEmailSenderTests`, `ResendEmailBatchTests`); fake Resend responses need real UUIDs as `id` (the SDK parses them as `Guid`).
- **Outbox in tests**: integration tests share one database and the outbox worker is off (`ApiFactory`); call `factory.DrainOutboxAsync()` (`OutboxKit.cs`) before asserting outbox state. `RecordingEmailSender` fails for recipients containing `undeliverable` (`OutboxKit.NewUndeliverableEmployeeAsync`). Build outbox jobs in any status through the state machine (`EmailOutboxAdminKit.AddJobAsync`). A lock test for a request that must not overwrite a concurrent transition holds that transition uncommitted in the second connection (`A_job_the_sender_marks_sent_while_the_copy_waits_is_not_cancelled`).
- **Empty states in the shared database**: other tests leave rows behind, so a test that needs an empty table (a dashboard empty state) runs in a fresh migrated database that is dropped afterwards (`DashboardKit.InEmptyDatabaseAsync`); never empty the shared one or change statuses directly to hide rows.
- **Queued emails**: a test that assigns H&S documents to all employees queues link emails; call `factory.DrainOutboxAsync()` at its end, or the backlog pushes `EmailOutboxWorkerTests` past its time limit.
- **Pitfalls**: in-memory timestamps have 100 ns precision, PostgreSQL keeps microseconds (compare with a tolerance or reload); a test that corrupts stored data restores it in `finally`.

## 4. Browser End-to-End Tests (Playwright)
- E2E tests live in `frontend/e2e/` and use `@playwright/test` (Chromium only). They run against the **real Compose stack** through Caddy (`https://localhost`), never against mocks or the Vite dev server. The only difference from production is `docker-compose.e2e.yml`, which raises the public per-IP rate limits (every spec calls from one IP); rate limiting itself is tested in backend integration tests with small limits, never in E2E specs, and specs never retry on 429.
- Keep this layer thin: **one happy-path journey per user-facing slice** plus the access-control journey (sign in, sign out). Business rules, validation and edge cases belong in unit and integration tests, which are faster and more precise.
- Locate elements by role, label or visible text (`getByRole`, `getByLabel`, `getByText`), not by CSS classes or test ids.
- Tests share one database and one seeded admin, so they run with a single worker and must create uniquely named data rather than depend on a clean database.
- Credentials come from `ADMIN_EMAIL` / `ADMIN_PASSWORD`; never hard-code them in a spec.
- The E2E stack never sends mail (`scripts/e2e.mjs` sets `RESEND_API_KEY=''`): queued emails fail, so a spec cannot read a link from an email; it copies the link from the UI instead (`hs-portal.spec.ts`).
- **Locator pitfalls**: `getByLabel` / `getByText` match substrings by default (`'Email'` also matches "Send the link by email", `'Supervisor'` matches "Site Supervisor"): pass `{ exact: true }` for short labels and texts. A Radix Sheet / Dialog's accessible name is its title, so a locator by dialog name breaks when the title changes; re-scope after the change.
- Wait until the stack answers before running the specs: an API still starting fails the first spec. A new or changed spec is run against the stack before Human Gate 2 (by the dev sub-agent if it can, otherwise by the Main Session); locator bugs surface only there.
- Run the local gate with `node scripts/e2e.mjs` from the repo root: it runs `npm run e2e` against a fresh isolated stack and cleans up (AGENTS.md §5 gate 4). `cd frontend && npm run e2e` alone runs against whatever stack is already up. CI runs `npm run e2e` in the `e2e` job, and deployment waits for it.

## 5. Static Analysis (SonarCloud)
- The SonarCloud quality gate in CI (`sonar` job) is the single authority. Nothing is deployed when it fails.
- In CI the backend and frontend unit / integration tests run **once**, with coverage, inside the `sonar` job (Vitest in the background alongside the backend build). The `backend` job is the `-warnaserror` build; the `backend` / `frontend` jobs run the tests themselves only for fork pull requests, which get no Sonar secret. Documentation-only changes (`docs/**`, `*.md`) do not trigger the pipeline.
- Local feedback is advisory and comes from **SonarQube for IDE** in connected mode, so the editor applies the same rules as the server. The binding is committed in `.vscode/settings.json`; each developer installs the recommended extension and signs in once (the token stays in the IDE's secret storage, never in the repository).
- Do not run `sonar-scanner` locally and do not add a blocking pre-commit hook: a full scan is slow, needs a token on every machine, and duplicates the CI gate.
- The gate requires 80% coverage on new code. Backend coverage comes from `dotnet test`, frontend coverage from Vitest (`npm run test:coverage`, lcov). Playwright tests do not count toward coverage. Never exclude application code from coverage to pass the gate.
- IDE analysis covers only open files and does not compute coverage or duplication, so a clean editor does not guarantee a green gate.
- The gate also requires every new Security Hotspot to be reviewed, and only the human can review one in the SonarCloud UI. A new script that starts a child process by name (for example `execFileSync('git', …)` in `scripts/`) raises S4036 (PATH lookup) and fails the gate until it is reviewed: name it in the Human Gate 2 summary so the human can mark it before the merge.

## 6. Acceptance Criteria Traceability
- Acceptance Criteria live in each slice doc (`docs/slices/NN-*.md`, section `## Acceptance Criteria`) with stable IDs `AC-NN.n` in Given-When-Then form. They are the checklist for tests and implementation; IDs are never renumbered (a dropped AC is struck through, a new one gets the next number).
- Each AC is covered by at least one automated test at the cheapest layer that proves it (domain / unit, then integration, then E2E). Name the AC ID in the test: a `[Trait("AC", "AC-03.4")]` attribute in xUnit, the ID at the start of the Vitest / Playwright test title (`it('AC-03.4 rejects …')`). One test may cover several ACs; list them all.
- A cycle's Human Gate 2 report lists every AC in scope with its covering test(s). An AC without a test is a gap, never silently accepted.
- Known gaps in implemented slices are listed under `### Gaps` (IDs `GAP-NN.n`) in the slice doc; each is either scheduled into a plan or explicitly accepted by the human there.

## 7. Introducing Tools: Ratchet, Don't Sweep
1. **New code meets every rule immediately**, for every tool (as SonarCloud's new-code gate already does).
2. **Touched files are fixed in the same cycle**, but only for the rule the change involves. No drive-by reformatting: bulk style fixes get their own behaviour-free commit.
3. **Measure before introducing a tool.** Count violations per rule; under about 50 mechanical fixes, fix them all in one tooling cycle. Otherwise keep an explicit list of existing violations (a baseline file, or a per-rule `.editorconfig` severity with a removal date) and fail only on new ones; the list only ever shrinks.
4. **No suppressions** (`eslint-disable`, `#pragma warning disable`, `[SuppressMessage]`) without a written reason and human approval at a gate (AGENTS.md §3.4).
5. **One tooling change per cycle**, on its own branch, never mixed into a feature diff.
