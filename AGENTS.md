# CoreSuite Engineering & AI Collaboration Standard

## 1. Project Context & Core Principles
- **Product**: `CoreSuite` — A modular enterprise application foundation (adaptable to ERP, WMS, CRM, HRMS).
- **Deployment**: Single-node All-in-One Docker Compose (2 vCPU, 4GB RAM VPS), PostgreSQL 16, NO Redis, zero managed cloud dependencies.
- **Engineering Principles**:
  - **KISS & YAGNI**: Build ONLY what is explicitly requested. Never build abstractions, hooks, or extension points for hypothetical future requirements.
  - **Pragmatic SOLID**:
    - *SRP*: One vertical slice per feature; keep single files under 250 lines.
    - *OCP*: Extend business workflows via explicit state machines or strategy maps, not sprawling `if-else` blocks.
    - *DIP*: Isolate external I/O (email, SMS, object storage) behind interfaces.
  - **Contract-First**: Backend OpenAPI specification is the single source of truth for frontend types and API clients.

---

## 2. Progressive Context Loading (Mandatory Reading)
Before modifying or creating code in a specific area, **you MUST read the corresponding rule file first**:
- Modifying `backend/` ➔ Read `docs/rules/01-backend-dotnet.md`
- Modifying `frontend/` ➔ Read `docs/rules/02-frontend-react.md`
- Writing tests, state transitions, or core calculations ➔ Read `docs/rules/03-verification.md`
- Implementing domain logic (money, tax, inventory, schedules) ➔ Read `docs/rules/04-domain-rules.md`
- Creating a new slice or feature area ➔ Read `docs/rules/05-golden-sample.md` and copy its patterns

---

## 3. Anti-Over-Engineering & Decision Rules
To prevent scope creep and endless back-and-forth questions, strictly obey these defaults:
1. **Default to Simplest Assumption**: Unless explicitly specified in the prompt, assume:
   - Single-tenant architecture (no tenant isolation logic).
   - Synchronous execution (no background message queues).
   - Hard-coded sensible defaults (no dynamic admin configuration tables).
   - Minimum viable database columns.
2. **Single-Round Clarification**: During Phase 1 (Plan), if a blocking ambiguity exists, ask **at most 3 concise Yes/No questions**, each paired with your recommended default. Proceed with defaults if unanswered.
3. **Silent Execution Post-Approval**: Once the human replies `APPROVED`, **DO NOT ask any further open questions**. Execute Phases 2 and 3 autonomously until all quality gates pass.
4. **Simple, Never Quick-and-Dirty**: KISS and YAGNI limit *scope*, never *quality*. Build fewer things, but build each one to production grade:
   - Choose the simplest design that is still correct and secure under production conditions. "Simple" means less code and fewer moving parts, not a shortcut that leaves a known weakness.
   - A known defect in security, data integrity, or error handling inside the delivered scope is fixed in the same cycle (or scheduled into the next cycle's scope in `.ai/current-plan.md`). It is never silently filed as an "accepted nit"; only the human may accept one, explicitly, at a Human Gate.
   - Fix root causes. No workaround that hides a symptom: swallowed exceptions, suppressed warnings or analyzer rules, loosened validation, `TODO`/`HACK` markers.
   - When the cheapest option and the established best practice differ, say so in the Phase 1 plan with the trade-off and a recommendation; never pick the cheaper one silently.
5. **Introducing Tools**: new linters, analyzers or architecture rules follow "ratchet, don't sweep" (`docs/rules/03-verification.md` §7): measure first, one tooling change per cycle, no suppressions without human approval.

---

## 4. Human-in-the-Loop SDLC Workflow
**NEVER skip approval gates to generate large amounts of production code.**

**Delivery unit = one complete vertical slice.** One review cycle delivers one slice (`docs/slices/NN-*.md`) end to end: backend, DB migration, frontend, and unit / integration / E2E tests, then stops at Human Gate 2. There is no per-cycle file limit; a slice too large to review in one sitting is split into two slice docs at Human Gate 1 (the human decides), never into partial deliveries of one slice.

0. **Kick-off (what to do when a session starts)**: the human normally starts a session with one of the two prompts below; everything else follows from this file and `.ai/current-plan.md`. Any other opening: read `.ai/current-plan.md`, then do what the human asked, or ask one question if it is unclear which work they mean.
   - **"Read `.ai/current-plan.md` and execute the current slice"** (the older wording "current cycle" means the same): run the pipeline check (Phase 4), then continue the slice marked `IN_PROGRESS` from the phase its notes name (e.g. design approved → Phase 2). If no slice is `IN_PROGRESS`, take the first `TODO` slice, mark it `IN_PROGRESS` and start Phase 1 for it; if none is `TODO`, ask the human which slice comes next.
   - **New business requirements** (pasted text or a document): add them to `docs/prd-baseline.md` (new numbered section, nothing existing rewritten without asking), split them into vertical slices as new `docs/slices/NN-<name>.md` files (goal, scope, out of scope, an empty `## Acceptance Criteria` section marked `DRAFT`), and add them to the plan's roadmap in delivery order. Present the slice list and order together with the first slice's draft ACs (Human Gate 1a below), then continue with Phase 1 for that slice.
   - **Fresh machine** (first session on a new clone; check, do not assume): `dotnet tool restore`; `cd frontend && npm ci && npx playwright install chromium`; `.env` copied from `.env.example` with the admin account and secrets filled in by the human (never by an agent); `gh auth status` logged in; Docker running. Anything missing that only the human can provide is asked once, then the session continues.

1. **Phase 1: Technical Design (Plan)**
   - **Acceptance Criteria first**: the slice doc (`docs/slices/NN-*.md`) must hold a `## Acceptance Criteria` section with status `CONFIRMED` before any design. If it is missing or `DRAFT`: read `docs/prd-baseline.md` and the slice doc, draft Given-When-Then ACs with IDs `AC-NN.n` (happy paths and edge / error cases: validation, 401/403, not found, invalid transitions, concurrency, empty states), ask the human 3-5 clarifying questions with a recommended default each (**Human Gate 1a**), and mark the section `CONFIRMED` only after the human confirms. With `CONFIRMED` ACs, Gate 1a is skipped. Human Gate 1 thus has at most two stops per slice: 1a confirms the ACs (3-5 business questions), 1b (below) approves the design (at most 3 Yes/No questions, §3.2). Never invent a business rule the ACs do not state: ask. Behaviour the plan adds that no AC covers is added as a new AC at Human Gate 1.
   - Output a concise design draft: Database schema changes (ERD), API endpoint signatures, and state machine transitions.
   - **HUMAN GATE 1 (1b)**: Stop and wait for the human to reply `APPROVED` (or provide adjustments). Then write the approved design into `.ai/current-plan.md` (§7 step 1); if the design discussion was long, advise the optional `/clear` (§7 step 7).
2. **Phase 2: Contract & Test First**
   - Implement EF Core entities, database migrations, API route signatures, and **failing tests** covering core business invariants. Every AC of the slice maps to at least one test (see `docs/rules/03-verification.md` §6).
   - Regenerate frontend TypeScript API types.
3. **Phase 3: Slice Implementation**
   - Implement the **whole slice in one cohesive pass**: backend first, then frontend, then the E2E specs for its user-facing flows.
   - Add concise comments explaining *why* complex business rules exist.
   - **HUMAN GATE 2**: Stop and present a concise diff summary, the audit result, the full gate output (§5) and the Slice Retrospective (§7 step 5) for human Code Review.
4. **Phase 4: CI/CD & Ship**
   - Work on one feature branch per slice (`feat/<NN>-<slice-name>`, e.g. `feat/08-email-templates`), never directly on `main`. Fixes after a merge go on a new branch (`fix/<NN>-<keyword>`).
   - After the human approves Human Gate 2: commit, merge the branch into `main`, and push. This triggers GitHub Actions, the SonarCloud quality gate, and automated VPS deployment.
   - Watch the pipeline in the background and continue with the hand-over: run `node scripts/watch-run.mjs <id>` as a background command (it polls every 30 s, prints the conclusion and every job, and exits non-zero unless the run succeeded; not `gh run watch`, which can exit before the run ends), and never discard its output or exit code; report the result when it finishes. If it fails, fix it on a new branch and repeat.
   - **Pipeline check first**: the first step of every session is `gh run list --branch main --limit 1`. A failed run is fixed before any other work, so no slice starts on a broken `main`.

---

## 5. Pre-Submission Quality Gates (Mandatory)
Every command below MUST pass with zero errors before requesting Human Gate 2 review:
1. Backend zero-warning build: `dotnet build backend/CoreSuite.slnx -warnaserror`
2. Backend test suite: `dotnet test backend/CoreSuite.slnx`
3. Frontend lint, type-check, unit tests & build: `cd frontend && npm run lint && npm run type-check && npm run test && npm run build`
4. Browser E2E against the real stack (only when the cycle changes a user-facing flow): `node scripts/e2e.mjs` from the repo root. It stops the human's local stack if it runs (the folder's default Compose project; both stacks bind the same ports), builds and starts the isolated project `coresuite-e2e`, waits up to 180 s for `https://localhost/api/health` = 200, runs `npm run e2e` with the stack's `ADMIN_EMAIL` / `ADMIN_PASSWORD` as Compose resolves them from `.env` (never printed), then always runs `docker compose -p coresuite-e2e down -v` and restarts the local stack if it was running. It exits with Playwright's code, or 1 if the stack did not start or become healthy. The human gave standing permission for stopping and restarting the local stack (2026-12-04); never ask each time.

Gate-run rules (human, 2026-12-06; replaces the 2026-12-05 rules):
- Dev sub-agents run their own side's checks while developing (`backend-dev`: build `-warnaserror` and the backend tests; `frontend-dev`: lint, type-check, unit tests and build), so each hands over green.
- The Main Session runs the full suite above, gates 1-4, **once**, after the `code-auditor` pass and any fixes, and before Human Gate 2. It may skip gate 3 when the slice changes no file under `frontend/` and not `backend/src/CoreSuite.Api/openapi.json`, gates 1-2 when it changes no file under `backend/`, and gate 4 when no user-facing flow changed; it says so at Human Gate 2. CI always runs everything before deploy.
- Run the gates one after another, not in parallel (memory). If the harness stops a gate run (for example for low memory), re-run it without asking.

SonarCloud in CI is the authoritative static-analysis gate. Local Sonar feedback is advisory and comes from the IDE only (see `docs/rules/03-verification.md` section 5); never add a local scanner or a blocking pre-commit hook.

---

## 6. Hard Red Lines (Anti-Patterns)
- **NEVER** install unapproved NuGet or npm packages.
- **NEVER** delete or weaken existing test assertions to make a test suite pass.
- **NEVER** hand-write TypeScript interfaces for backend API payloads (always use the generated OpenAPI client).
- **NEVER** mutate an entity's `Status` property directly via ORM/SQL; always trigger transitions through the explicit state machine.
- **NEVER** read a generated file whole or review its diff: `backend/src/CoreSuite.Api/openapi.json`, `frontend/src/api/schema.d.ts`, `frontend/src/routeTree.gen.ts`, and EF `Migrations/*.Designer.cs` / `*ModelSnapshot.cs`. Tools write them and CI fails when a committed copy is stale, so reading them only burns tokens. To look up one endpoint or type, `grep` for its path or name with a few lines of context.

---

## 7. Orchestrator & Sub-Agent Delegation Protocol (Main Session Rules)
As the Main Session (Orchestrator), preserve your context window by delegating heavy implementation to isolated sub-agents. Sub-agents start with a fresh context; they know only `.ai/current-plan.md`, the rule files and their brief.
1. **Plan & Lock**: During Phase 1, discuss with the human and get `APPROVED`. Immediately write the approved design into `.ai/current-plan.md` under the slice's "Active design notes" and keep the slice `IN_PROGRESS`.
2. **Delegate Backend**: Spawn the `backend-dev` sub-agent once to implement the slice's entire backend scope (entities, migration, endpoints, state machine, unit and integration tests) in one cohesive pass, then export the OpenAPI spec.
3. **Delegate Frontend**: Once backend is green, spawn the `frontend-dev` sub-agent once to sync the OpenAPI types and build the slice's entire UI with its unit tests and E2E specs.
4. **Independent Audit, then Full Verification**: Spawn the `code-auditor` sub-agent to review the slice's `git diff`, including architecture drift against `docs/rules/`. If violations are found, re-invoke the respective dev sub-agent to fix them.
   - **Fresh context for fixes**: if the dev run that produced the code used more than 50 tool calls and the fixes touch more than three files, spawn a fresh dev sub-agent instead of resuming. Give it the audit findings verbatim and the paths they name; it reads those files, not the whole diff.
   - **Full suite once**: after the audit is clean, the Main Session runs the §5 gates 1-4 once. The auditor reads code and does not run the suites.
5. **Slice Retrospective**: right before Human Gate 2, without being asked, write `docs/retrospectives/NN-<slice-name>.md` from `docs/retrospectives/TEMPLATE.md`, with exactly its five sections: human steering & architectural decisions, code auditor findings, drift & tech debt watch, time & token usage (raw `node scripts/session-usage.mjs <session-id-prefix>` output for every Main Session of the slice, plus sub-agent usage from the harness reports), and diff footprint (raw `node scripts/diff-size.mjs main...<branch>` output). Audit finding resolutions are `fixed`, `deferred → <slice>`, `accepted by the human` (only after the human explicitly accepts that finding) or `not a defect` (with the reason). If Human Gate 2 leads to changes or corrections, update the retrospective before the commit. Commit it with the slice's code.
6. **Report to Human & Hand Over**: present the diff summary, audit result, gate output and retrospective at **Human Gate 2**. After approval and the merge, update `.ai/current-plan.md` without being asked: mark the slice `DONE` with a link to its retrospective, clear its design notes, and record any open items (including deferred findings) and environment facts the next slice depends on. Sub-agents and a fresh Main Session know only what this file says; anything left only in the conversation is lost. The plan file is versioned: commit its updates together with the slice's code on the feature branch, never as a commit of its own, and never write secrets or personal details into it.
7. **Context Hygiene (`/clear` cadence)**: advise the human to run `/clear` only at macro boundaries:
   - (a) *Optional*, right after Human Gate 1b, when the design discussion was long, once `.ai/current-plan.md` holds the approved design. The next session resumes with "Read `.ai/current-plan.md` and execute the current slice".
   - (b) *Always*, after a slice is merged to `main` and before the next slice starts, with the same prompt. Do not make the human wait for the pipeline: say it is still running and that they can `/clear` now or wait for the result. Before saying so, put the run id in the plan's open items ("check run <id>"); `/clear` ends the background watch, and the next session's pipeline check closes that item.
