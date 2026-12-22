# Tests, briefs and planning checks

Main Session: read before Gate 1b and before writing a sub-agent brief. Sub-agents: read before writing tests.

Moved here from `.ai/current-plan.md` on 2026-12-18, wording unchanged. Dates and slice numbers say when a fact was recorded: check it against the code before relying on it.

- E2E: `context.clearCookies()` does not sign the SPA out (its tokens are in session storage); a step that needs a signed-out browser opens a new context (slice 32, `auth.setup.ts`). Every member signs in with two factors: specs use `e2e/support/sign-in.ts`, and a code step is accepted once, so a second code sign-in waits for the next 30-second step.
- E2E: a page can hold several `nav` landmarks (`Main`, `Breadcrumb`, `Status filter`); scope navigation queries by name (Slice 21 gate 4).
- E2E time budget: `activation.spec.ts` took 23.6 s of the 30 s test timeout in a local run (2026-12-12). If it times out in CI, give that journey `test.slow()` rather than raising the global timeout.
- Slice 17 debt: about 50 contract / outbox tests use `NewLegacyEmployeeAsync` (`OnboardingInProgress`, no H&S rows) while real employees are always `Active`; move some to `NewActiveEmployeeAsync` when contract or outbox rules start depending on lifecycle status. Integration suite ~5.5 min locally since the three parallel collections (2026-12-13; was ~17 min serially). `Candidate.Activation.cs:28` still says "converted to an employee" (pinned by two tests).
- Tests: every `WithWebHostBuilder` host builds an EF service provider; more than 20 in one test process fail with `ManyServiceProvidersCreatedWarning`. New tests reuse one host (`fix/16-portal-rate-limit`, run 47999896570 green 2026-12-08).
- Phase 3 briefs: `backend-dev` skipped test-first in Slice 16 (handlers before tests); ask for the failing run in its report. A freeze that seeds a lookup row: grep the tests for the old count (Slice 16 gate 2 caught `DocumentStorageTests` / `MigrationDataCleanupTests`). Sub-agents writing files on Windows may leave CRLF: check before the commit.
- Contract-freeze briefs: state that every new enum in a response carries `[JsonConverter(typeof(JsonStringEnumConverter<T>))]` (Slice 15 froze `HsSourceFormat` as a number and had to re-freeze).
- Test data: `AuditInterceptor` stamps `CreatedAt` / `UpdatedAt` of every `AuditableEntity` with the save time (a preset value is overwritten). A test that orders rows by those columns sets them apart after the save (`ExecuteUpdateAsync`), never relying on the Guid tie-break (`fix/23-ready-order`: run 49033202080 failed in the `sonar` job on that tie).
- Known flaky (unrelated, not fixed): `employee-form-sheet.test.tsx` "ignores Escape and the overlay until the request has finished" failed once and passed on re-run (Slice 04).
- Auditor brief: ask `code-auditor` to check `03-verification.md` §3 lock-test coverage and mutation evidence for every new `Lock*Async` call (missed in Slice 04).
- Planning brief: when a design narrows the guard on the only path that creates an entity (Convert creates every employee), check what still reaches it before Gate 1b (Slice 13, AC-13.23).
- Planning brief: when a slice changes a landing route, grep for hard-coded redirects to the old route (`routes/auth/callback.tsx`) and E2E URL assertions up front (Slice 06).
- Briefs: every sub-agent run has a budget of 45 minutes or 60 tool calls (`.claude/agents/backend-dev.md`, `frontend-dev.md` item 8); a brief may name another one. Slice 42: a resumed fix agent ran over two hours without a report on a failure it could not reproduce.
