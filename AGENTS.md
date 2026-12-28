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
  - **Rules live in the repository**: every engineering or process rule is written in this file or in `docs/rules/` and versioned with the code, never only in an agent's memory, so a drift from it can be seen and reviewed.

---

## 2. Progressive Context Loading (Mandatory Reading)
Before modifying or creating code in a specific area, **you MUST read the corresponding rule file first**:
- Modifying `backend/` ➔ Read `docs/rules/01-backend-dotnet.md`
- Modifying `frontend/` ➔ Read `docs/rules/02-frontend-react.md`
- Writing tests, state transitions, or core calculations ➔ Read `docs/rules/03-verification.md`
- Implementing domain logic (money, tax, inventory, schedules) ➔ Read `docs/rules/04-domain-rules.md`
- Creating a new slice or feature area ➔ Read `docs/rules/05-golden-sample.md` and copy its patterns
- Preparing Human Gate 1a or 1b ➔ Read `docs/rules/06-gate-decisions.md`

---

## 3. Anti-Over-Engineering & Decision Rules
To prevent scope creep and endless back-and-forth questions, strictly obey these defaults:
1. **Default to Simplest Assumption**: Unless explicitly specified in the prompt, assume:
   - Multi-tenant, shared database (PRD §14, built in slices 29-39): every business table, query, raw SQL statement and background job is scoped to one tenant. Tenant status and expiry are decided by one rule, `Tenant.IsOpenOn`, which only the central guard, `me`, the tenant directory and invitation acceptance call. No billing, plans or per-tenant infrastructure unless a slice asks for it.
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
   - Whenever options are presented (a design, a CI or test fix, anything the human chooses between), first state the established practice, then label every option *root-cause fix* or *workaround*. A workaround is recommended only with its reason named, for the human to accept or reject.
5. **Fix the environment problem in the repository** (human, 2026-12-29): when a port, a path, a missing tool or an operating-system difference stops the work, first look for a change that makes the project work on Windows, Linux and macOS without a manual step, make it, and report it at Human Gate 2. Ask the human to change their machine only when the repository cannot solve it (a secret, a login, administrator rights with no alternative). Scripts and test stacks take a free port from the operating system instead of a fixed one; a published host port that is not part of the product's address (80, 443) can be moved through a variable with a default.
6. **Introducing Tools**: new linters, analyzers or architecture rules follow "ratchet, don't sweep" (`docs/rules/03-verification.md` §7): measure first, one tooling change per cycle, no suppressions without human approval.

---

## 4. Human-in-the-Loop SDLC Workflow
**NEVER skip approval gates to generate large amounts of production code.**

**Autonomous mode (human, 2026-12-29; replaces the slice 48 trial)**: the project has no real clients, so agents make every decision and never wait for the human, including decisions on law, privacy, data deletion, scope, screens, Gate 2, merge and push. The one limit is **real money**: nothing that adds a cost (paid service, plan, cloud resource, domain). Follow `docs/rules/06-gate-decisions.md` §0, and write what the human should know in `docs/human-notes.md`. Wherever this file or a rule file says to stop for, ask or wait for the human, the agent decides and notes it instead. This changes who decides, never the quality: the gates of §5, the audit, the tests and the red lines of §6 stay. A decision made this way is never reported as the human's approval. It holds until the human ends it or the product gets its first real client.

**Delivery unit = one complete vertical slice.** One review cycle delivers one slice (`docs/slices/NN-*.md`) end to end: backend, DB migration, frontend, and unit / integration / E2E tests, then stops at Human Gate 2. There is no per-cycle file limit; a slice too large to review in one sitting is split into two slice docs at Human Gate 1 (the human decides), never into partial deliveries of one slice.

0. **Kick-off (what to do when a session starts)**: the human normally starts a session with one of the two prompts below; everything else follows from this file and `.ai/current-plan.md`. Any other opening: read `.ai/current-plan.md`, then do what the human asked, or ask one question if it is unclear which work they mean.
   - **"Read `.ai/current-plan.md` and execute the current slice"** (the older wording "current cycle" means the same): run the pipeline check (Phase 4), then continue the slice marked `IN_PROGRESS` from the phase its notes name (e.g. design approved → Phase 2). If no slice is `IN_PROGRESS`, take the first `TODO` slice, mark it `IN_PROGRESS` and start Phase 1 for it; if none is `TODO`, ask the human which slice comes next.
   - **New business requirements** (pasted text or a document): add them to `docs/prd-baseline.md` (new numbered section, nothing existing rewritten without asking), split them into vertical slices as new `docs/slices/NN-<name>.md` files (goal, scope, out of scope, an empty `## Acceptance Criteria` section marked `DRAFT`), and add them to the plan's roadmap in delivery order. Present the slice list and order together with the first slice's draft ACs (Human Gate 1a below), then continue with Phase 1 for that slice.
   - **Fresh machine** (first session on a new clone; check, do not assume): `dotnet tool restore`; `cd frontend && npm ci && npx playwright install chromium`; `.env` copied from `.env.example` with the admin account and secrets filled in by the human (never by an agent); `gh auth status` logged in; Docker running. Anything missing that only the human can provide is asked once, then the session continues.

1. **Phase 1: Technical Design (Plan)**
   - **Acceptance Criteria first**: the slice doc (`docs/slices/NN-*.md`) must hold a `## Acceptance Criteria` section with status `CONFIRMED` before any design. If it is missing or `DRAFT`: read `docs/prd-baseline.md` and the slice doc, draft Given-When-Then ACs with IDs `AC-NN.n` (happy paths and edge / error cases: validation, 401/403, not found, invalid transitions, concurrency, empty states), ask the human 3-5 clarifying questions with a recommended default each (**Human Gate 1a**), and mark the section `CONFIRMED` only after the human confirms. With `CONFIRMED` ACs, Gate 1a is skipped. Human Gate 1 thus has at most two stops per slice: 1a confirms the ACs (3-5 business questions), 1b (below) approves the design (at most 3 Yes/No questions, §3.2). Never invent a business rule the ACs do not state: ask. Behaviour the plan adds that no AC covers is added as a new AC at Human Gate 1.
   - Output a concise design draft: Database schema changes (ERD), API endpoint signatures, and state machine transitions.
   - **Prototype for screens** (human, 2026-12-17): a slice that adds or changes a screen also presents a prototype at Human Gate 1b, made with `docs/design/generator` in the style of `docs/design/`. It shows the interactions, not only the static screens: every step, and the error, empty and blocked states. One slice at a time, after its ACs are `CONFIRMED`. The approved prototype is committed with the slice's code; a later change to it is made in the generator and regenerated, never only in code. A slice without screen changes says so at the gate.
   - **Comparison for screens** (human, 2026-12-28): the prototype comes with a short comparison with established SaaS products: which pattern they use, and why we follow it or not. Say which statements were looked up and which come from general knowledge.
   - **HUMAN GATE 1 (1b)**: Stop and wait for the human to reply `APPROVED` (or provide adjustments). Then write the approved design into `.ai/current-plan.md` (§7 step 1); if the design discussion was long, advise the optional `/clear` (§7 step 7).
2. **Phase 2: Contract Freeze (serial, short)**
   - `backend-dev` implements the EF Core entities, the migration, the API route signatures and the request / response DTOs. Handlers may be stubs, and no stub may remain at Human Gate 2. It builds the backend (the build exports `openapi.json`) and runs `cd frontend && npm run generate-api`.
   - The Main Session records the frozen contract in its brief for Phase 3: `git hash-object backend/src/CoreSuite.Api/openapi.json`.
3. **Phase 3: Parallel Slice Implementation**
   - `backend-dev` (business logic, state machine, unit and integration tests) and `frontend-dev` (UI, unit tests, Playwright E2E specs for the user-facing flows) run **in parallel** against the frozen contract (§7 step 3).
   - **Test first**: `backend-dev` starts with **failing tests** covering the core business invariants. Its report quotes the failing output from before the implementation; the Main Session sends the work back if it is missing. Every AC of the slice maps to at least one test (see `docs/rules/03-verification.md` §6).
   - **The contract stays frozen**: every backend build rewrites `openapi.json`, so `backend-dev` compares its hash with the frozen one after each build. If its work needs a contract change, it stops and reports instead of making it. `frontend-dev` never runs `generate-api` in this phase.
   - **Isolation**: `backend-dev` writes only under `backend/`, `frontend-dev` only under `frontend/`. Neither touches `.ai/`, `docs/`, `AGENTS.md`, `CLAUDE.md`, `scripts/`, `.github/`, the Compose files or `.env*`, and neither runs a git command that changes state (commit, stash, checkout, reset, add); they share one working tree.
   - **E2E specs** are written from the ACs during this phase but not run: the backend is not finished yet. They run at §5 gate 4.
   - Add concise comments explaining *why* complex business rules exist.
   - **HUMAN GATE 2**: Stop and present a concise diff summary, the audit result, the full gate output (§5) and the Slice Retrospective (§7 step 5) for human Code Review.
4. **Phase 4: CI/CD & Ship**
   - Work on one feature branch per slice (`feat/<NN>-<slice-name>`, e.g. `feat/08-email-templates`), never directly on `main`. Fixes after a merge go on a new branch (`fix/<NN>-<keyword>`), which also gets a `code-auditor` pass on its diff before it is merged (§7 step 4; no retrospective).
   - After the human approves Human Gate 2: commit (through `git-committer`, §7 step 8), merge the branch into `main`, and push. This triggers GitHub Actions and the SonarCloud quality gate. Deploying to the VPS is manual (since 2026-12-11; `deploy/README.md`): only the human starts it.
   - Watch the pipeline in the background and continue with the hand-over: run `node scripts/watch-run.mjs <id>` as a background command (it polls every 30 s, prints the conclusion and every job, and exits non-zero unless the run succeeded; not `gh run watch`, which can exit before the run ends), and never discard its output or exit code; report the result when it finishes. If it fails, fix it on a new branch and repeat.
   - **Pipeline check first**: the first step of every session is `gh run list --workflow ci.yml --branch main --limit 1`. A failed run is fixed before any other work, so no slice starts on a broken `main`.

---

## 5. Pre-Submission Quality Gates (Mandatory)
Every command below MUST pass with zero errors before requesting Human Gate 2 review:
1. Backend zero-warning build: `dotnet build backend/CoreSuite.slnx -warnaserror`
2. Backend test suite: `dotnet test backend/CoreSuite.slnx --blame-hang-timeout 5m --blame-hang-dump-type none` (the hang guard ends the run and names a test that waits more than 5 minutes; human, 2026-12-22, slice 33)
3. Frontend lint, type-check, unit tests & build: `cd frontend && npm run lint && npm run type-check && npm run test && npm run build`
4. Browser E2E against the real stack (only when the cycle changes a user-facing flow): `node scripts/e2e.mjs` from the repo root. It stops the human's local stack if it runs (the folder's default Compose project, in a git worktree that of the main checkout, whose `.env` it then uses too; both stacks bind the same ports), builds and starts the isolated project `coresuite-e2e`, waits up to 180 s for `https://localhost/api/health` = 200, runs `npm run e2e` with the stack's `ADMIN_EMAIL` / `ADMIN_PASSWORD` as Compose resolves them from `.env` (never printed), then always runs `docker compose -p coresuite-e2e down -v` and restarts the local stack if it was running. It exits with Playwright's code, or 1 if the stack did not start or become healthy. The human gave standing permission for stopping and restarting the local stack (2026-12-04); never ask each time.

Gate-run rules (human, 2026-12-08; replaces the 2026-12-06 rules). The dev sub-agents and the gates run on the developer machine, not on the VPS (CI builds the images), so memory spent on processes running side by side is the limit, not CPU:
- Dev sub-agents run only **targeted checks**, during Phase 3 and in fix runs after the audit, and hand over with them green. They never run a full suite, `npm run build` or E2E.
  - `backend-dev`: normal incremental `dotnet build backend/CoreSuite.slnx -warnaserror` and `dotnet test backend/CoreSuite.slnx --filter "FullyQualifiedName~<SliceTestClass>|FullyQualifiedName~ArchitectureTests"`.
  - `frontend-dev`: `npm run type-check`, `npx vitest run <its spec files> --maxWorkers=1` and `npx eslint <changed files> --max-warnings 0`.
- The Main Session runs the full suite above, gates 1-4, **once**, after the `code-auditor` pass and any fixes, and before Human Gate 2. Between gate 2 and gate 3 it runs `dotnet build-server shutdown`: the MSBuild nodes and the compiler server stay resident after gates 1-2 and hold memory the frontend build and the E2E stack need. Locally, gate 3's unit tests run as `npm run test -- --maxWorkers=4`. CI runs the scripts uncapped, so the cap lives here and not in `package.json`. It may skip gate 3 when the slice changes no file under `frontend/` and not `backend/src/CoreSuite.Api/openapi.json`, gates 1-2 when it changes no file under `backend/`, and gate 4 when no user-facing flow changed; it says so at Human Gate 2. CI always runs everything before deploy.
- The full output of gates 2 and 4 goes to a file in the scratchpad, and the summary and every failure with its message are read from that file, never only from a filtered pipe (human, 2026-12-22, slice 34).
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
2. **Contract Freeze**: Spawn `backend-dev` for Phase 2 only (brief: "contract freeze": entities, migration, route signatures, DTOs, stub handlers, build, `npm run generate-api`). When it returns, record the hash of `openapi.json`.
3. **Delegate in Parallel**: In one message, continue that `backend-dev` with `SendMessage` (it keeps the contract context) for the rest of the backend scope, and spawn `frontend-dev` for the entire frontend scope. Give both the frozen hash and the Phase 3 isolation rules. When both have returned:
   - Compare the `openapi.json` hash. If it changed, find out why. Either the backend goes back to the frozen contract, or the Main Session runs `npm run generate-api` and has `frontend-dev` adapt.
   - If `backend-dev` stopped for a contract change, decide it (asking the human only if it changes an AC), let `backend-dev` make it, regenerate the types, and tell `frontend-dev`.
4. **Independent Audit, then Full Verification**: Spawn the `code-auditor` sub-agent to review the slice's `git diff`, including architecture drift against `docs/rules/`. If violations are found, re-invoke the respective dev sub-agent to fix them.
   - **Fresh context for fixes**: if the dev run that produced the code used more than 100,000 tokens and the fixes touch more than three files, spawn a fresh dev sub-agent instead of resuming. Give it the audit findings verbatim and the paths they name; it reads those files, not the whole diff.
   - **Full suite once**: after the audit is clean, the Main Session runs the §5 gates 1-4 once, one after another, with `dotnet build-server shutdown` between gates 2 and 3. The auditor reads code and does not run the suites. Fix runs after the audit are serial (one dev sub-agent at a time).
5. **Slice Retrospective**: right before Human Gate 2, without being asked, write `docs/retrospectives/NN-<slice-name>.md` from `docs/retrospectives/TEMPLATE.md`, with exactly its five sections: human steering & architectural decisions, code auditor findings, drift & tech debt watch, efficiency & next improvement (raw `node scripts/session-usage.mjs <session-id-prefix>` output for every Main Session of the slice, plus sub-agent usage from the harness reports, then the improvement items below), and diff footprint (raw `node scripts/diff-size.mjs main...<branch>` output). Audit finding resolutions are `fixed`, `deferred → <slice>`, `accepted by the human` (only after the human explicitly accepts that finding) or `not a defect` (with the reason). If Human Gate 2 leads to changes or corrections, update the retrospective before the commit. Commit it with the slice's code.
   - **One improvement per slice** (human, 2026-12-18): section 4 states the rework share, the largest avoidable cost, the result of the last change (keep or revert) and at most one change for the next slice. The human approves the change at Human Gate 2; the Main Session then makes it in the file that controls the behaviour (agent file, rule or script), commits it with the slice, and names it in `.ai/current-plan.md` so the next retrospective can judge it. A change never removes or weakens a gate, an audit or a test, and is reverted if must-fix findings or CI failures rise because of it.
6. **Report to Human & Hand Over**: present the diff summary, audit result, gate output and retrospective at **Human Gate 2**. After approval and the merge, update `.ai/current-plan.md` without being asked: mark the slice `DONE` with a link to its retrospective, clear its design notes, and record any open items (including deferred findings) and environment facts the next slice depends on. Sub-agents and a fresh Main Session know only what this file says; anything left only in the conversation is lost. The plan file is versioned: commit its updates together with the slice's code on the feature branch, never as a commit of its own, and never write secrets or personal details into it.
7. **Context Hygiene (`/clear` cadence)**: advise the human to run `/clear` only at macro boundaries:
   - (a) *Optional*, right after Human Gate 1b, when the design discussion was long, once `.ai/current-plan.md` holds the approved design. The next session resumes with "Read `.ai/current-plan.md` and execute the current slice".
   - (b) *Always*, after a slice is merged to `main` and before the next slice starts, with the same prompt. Do not make the human wait for the pipeline: say it is still running and that they can `/clear` now or wait for the result. Before saying so, put the run id in the plan's open items ("check run <id>"); `/clear` ends the background watch, and the next session's pipeline check closes that item.
8. **Commits go through `git-committer`** (human, 2026-12-10): whenever a commit is made, the Main Session does not read the diff, write the message or run `git commit` itself. It spawns the `git-committer` sub-agent (Haiku, fresh context) with a brief of: the paths to stage (or "all changes"), two to four lines on what the change does and why (the Main Session knows the reasons; the diff does not), and the trailer lines (`Co-Authored-By: ...`) verbatim. Reason: every Main Session turn re-reads its whole cached context at Opus rates, so reading a diff and committing inline costs several large turns, and the diff then stays in the context; the sub-agent does the same work at Haiku rates and returns five lines. It is the only sub-agent allowed a state-changing git command, and only `git add` / `git commit`. Branch creation, merges, pushes and the pipeline watch stay with the Main Session.
