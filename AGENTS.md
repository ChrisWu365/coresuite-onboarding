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

0. **Kick-off (what to do when a session starts)**: the human normally starts a session with one of the two prompts below; everything else follows from this file and `.ai/current-plan.md`. Any other opening: read `.ai/current-plan.md`, then do what the human asked, or ask one question if it is unclear which work they mean.
   - **"Read `.ai/current-plan.md` and execute the current cycle"**: run the pipeline check (Phase 4), then the cycle marked `CURRENT`. If the plan has no `CURRENT` cycle (it was just reset after an archive), take the first item of its roadmap section that is not marked done and start Phase 1 for it; if the roadmap is empty, ask the human which slice comes next.
   - **New business requirements** (pasted text or a document): add them to `docs/prd-baseline.md` (new numbered section, nothing existing rewritten without asking), split them into vertical slices as new `docs/slices/NN-<name>.md` files (goal, scope, out of scope, an empty `## Acceptance Criteria` section marked `DRAFT`), and add them to the plan's roadmap in delivery order. Present the slice list and order together with the first slice's draft ACs (Human Gate 1a below), then continue with Phase 1 for that slice.
   - **Fresh machine** (first session on a new clone; check, do not assume): `dotnet tool restore`; `cd frontend && npm ci && npx playwright install chromium`; `.env` copied from `.env.example` with the admin account and secrets filled in by the human (never by an agent); `gh auth status` logged in; Docker running. Anything missing that only the human can provide is asked once, then the session continues.

1. **Phase 1: Technical Design (Plan)**
   - **Acceptance Criteria first**: the slice doc (`docs/slices/NN-*.md`) must hold a `## Acceptance Criteria` section with status `CONFIRMED` before any design. If it is missing or `DRAFT`: read `docs/prd-baseline.md` and the slice doc, draft Given-When-Then ACs with IDs `AC-NN.n` (happy paths and edge / error cases: validation, 401/403, not found, invalid transitions, concurrency, empty states), ask the human 3-5 clarifying questions with a recommended default each (**Human Gate 1a**), and mark the section `CONFIRMED` only after the human confirms. With `CONFIRMED` ACs, Gate 1a is skipped. Human Gate 1 thus has at most two stops per slice: 1a confirms the ACs (3-5 business questions), 1b (below) approves the design (at most 3 Yes/No questions, §3.2). Never invent a business rule the ACs do not state: ask. Behaviour the plan adds that no AC covers is added as a new AC at Human Gate 1.
   - Output a concise design draft: Database schema changes (ERD), API endpoint signatures, and state machine transitions.
   - **HUMAN GATE 1 (1b)**: Stop and wait for the human to reply `APPROVED` (or provide adjustments).
2. **Phase 2: Contract & Test First**
   - Implement EF Core entities, database migrations, API route signatures, and **failing tests** covering core business invariants. Every AC of the cycle maps to at least one test (see `docs/rules/03-verification.md` §6).
   - Regenerate frontend TypeScript API types.
3. **Phase 3: Incremental Implementation**
   - Implement **one vertical slice per iteration** (keep changes focused: about 10 hand-written production files per review cycle at most; tests, generated files such as `openapi.json`, `schema.d.ts` and migrations, and docs do not count). Size the cycle at Human Gate 1: when the plan exceeds this, split the cycle along AC groups there, not at Gate 2.
   - Add concise comments explaining *why* complex business rules exist.
   - **HUMAN GATE 2**: Stop and present a concise diff summary and test execution output for human Code Review.
4. **Phase 4: CI/CD & Ship**
   - Work on a feature branch per review cycle (`feat/<slice>-<cycle>-<keyword>`, one to three kebab-case words naming the cycle's subject, e.g. `feat/robustness-4-security`), never directly on `main`.
   - After the human approves Human Gate 2: commit, merge the branch into `main`, and push. This triggers GitHub Actions, the SonarCloud quality gate, and automated VPS deployment.
   - Watch the pipeline in the background and continue with the hand-over: run `node scripts/watch-run.mjs <id>` as a background command (it polls every 30 s, prints the conclusion and every job, and exits non-zero unless the run succeeded; not `gh run watch`, which can exit before the run ends), and never discard its output or exit code; report the result when it finishes and record it in the cycle's quality record. If it fails, fix it on a new branch and repeat.
   - **Pipeline check first**: the first step of every cycle is `gh run list --branch main --limit 1`. A failed or unreported run is fixed (or recorded) before any other work, so no cycle starts on a broken `main`.

---

## 5. Pre-Submission Quality Gates (Mandatory)
Every command below MUST pass with zero errors before requesting Human Gate 2 review:
1. Backend zero-warning build: `dotnet build backend/CoreSuite.slnx -warnaserror`
2. Backend test suite: `dotnet test backend/CoreSuite.slnx`
3. Frontend lint, type-check, unit tests & build: `cd frontend && npm run lint && npm run type-check && npm run test && npm run build`
4. Browser E2E against the real stack (only when the cycle changes a user-facing flow): `node scripts/e2e.mjs` from the repo root. It stops the human's local stack if it runs (the folder's default Compose project; both stacks bind the same ports), builds and starts the isolated project `coresuite-e2e`, waits up to 180 s for `https://localhost/api/health` = 200, runs `npm run e2e` with the stack's `ADMIN_EMAIL` / `ADMIN_PASSWORD` as Compose resolves them from `.env` (never printed), then always runs `docker compose -p coresuite-e2e down -v` and restarts the local stack if it was running. It exits with Playwright's code, or 1 if the stack did not start or become healthy. The human gave standing permission for stopping and restarting the local stack (2026-12-04); never ask each time.

Gate-run rules (human, 2026-12-05):
- The dev sub-agent always runs every gate. The Main Session's re-run (§7 step 4) may skip gate 3 when the cycle changes no file under `frontend/` and not `backend/src/CoreSuite.Api/openapi.json`, and gates 1-2 when it changes no file under `backend/`; record a skipped gate as "skipped (no <side> change)" in the quality record. CI always runs everything before deploy.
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
As the Main Session (Orchestrator), preserve your context window by delegating heavy implementation to isolated sub-agents:
1. **Plan & Lock**: During Phase 1, discuss with the human and get `APPROVED`. Immediately write the approved specification to `.ai/current-plan.md`.
2. **Delegate Backend**: Spawn the `backend-dev` sub-agent to execute backend implementation and tests.
   - **Small runs**: when a cycle's scope is more than about 10 hand-written production files (counted as in §4 Phase 3), split it into two or three delegations along slice boundaries (each one ends with green gates) instead of one long run.
3. **Delegate Frontend**: Once backend passes, spawn the `frontend-dev` sub-agent to sync OpenAPI types and build the UI.
4. **Independent Audit**: Spawn the `code-auditor` sub-agent to review the `git diff`. If violations are found, re-invoke the respective dev sub-agent to fix them.
   - **Fresh context for fixes**: if the dev run that produced the code used more than 50 tool calls and the fixes touch more than three files, spawn a fresh dev sub-agent instead of resuming. Give it the audit findings verbatim and the paths they name; it reads those files, not the whole diff.
   - **Gates run twice, not three times**: the dev sub-agent runs the full gates before reporting and the Main Session re-runs them once before Human Gate 2. The auditor reads code and does not re-run the suites.
5. **Report to Human**: Present the final clean summary and audit result at **Human Gate 2**.
6. **Hand Over via the Plan File**: At the end of every review cycle, without being asked, update `.ai/current-plan.md`: mark the finished cycle done, mark the next cycle `CURRENT` with its concrete scope, and record the audit findings, deviations, and environment facts the next cycle depends on. Sub-agents and a fresh Main Session know only what this file says; anything left only in the conversation is lost. The plan file is versioned: commit its updates together with the cycle's code commit on the feature branch (like the interaction log), never as a commit of its own, and never write secrets or personal details into it.
6a. **Keep the Quality Record**: at the end of every review cycle, without being asked, write `docs/quality/cycles/YYYY-MM-DD-<branch>.md` from `docs/quality/TEMPLATE.md` (scope, agent runs with usage, every audit finding with severity, location and resolution, diff size, time split with speed-up proposals, test changes, gate counts, pipeline result) and add its row to `docs/quality/README.md`. Resolutions are `fixed`, `deferred → <cycle>`, `accepted by the human` (only after the human explicitly accepts that finding) or `not a defect` (with the reason the finding does not hold); nothing else. Sub-agent usage comes from the harness report, Main Session usage and the time split from `node scripts/session-usage.mjs <session-id-prefix>`, diff size from `node scripts/diff-size.mjs main...<branch>`. The plan file links to the record instead of repeating it. Commit it with the cycle's code commit.
7. **Archive the Finished Plan**: When the last review cycle of a plan is approved and merged, without being asked, copy `.ai/current-plan.md` to `docs/plans/YYYY-MM-DD-<slice-name>.md` (date of completion) and commit it with that final merge. The archive is a read-only record of what was decided and why; never edit an archived plan, and never archive a plan that is still in progress. After archiving, reset `.ai/current-plan.md` for the next plan (carry over any open roadmap section) instead of leaving the finished plan in place.
7a. **Promote Conventions on Archive**: in the same final commit, move every convention-type note of the plan ("Cycle N outcome", "Notes from cycle N": how code is written, structured or tested) into the matching `docs/rules/` file, and fix rule text the cycle made wrong. Archived plans are records, not rules: an agent must never need one to write correct code. Facts about the machine or environment (ports, local recipes, tool install paths, console language) stay in the plan's "Environment facts" and are carried into the next plan.
8. **Reset Context**: After each merged review cycle, advise the human to run `/clear` and start the next one with: "Read `.ai/current-plan.md` and execute the current cycle". Do not make them wait for the pipeline: while it is still running, say so and that they can `/clear` now (it saves time) or wait for the reported result. Before saying so, put the run id and the quality-record path in the plan's open items ("record run <id> in <record> and its README row"); `/clear` ends the background watch, and the next cycle's pipeline check closes that item.
9. **Keep the Interaction Log**: At the end of every turn, without being asked, append an entry to `docs/interaction-log/YYYY-MM-DD.md` (one file per day, numbered entries): the human's prompt verbatim, followed by a summary of the response in at most three sentences. Replace any secret, password, token, or key in a prompt with `[REDACTED]` before writing it. Commit the log together with the next code commit; do not create a commit or trigger the pipeline for the log alone.
