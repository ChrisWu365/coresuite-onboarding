# Quality record: Quality metrics cycle 1 (`feat/quality-1-metrics`)

- **Date merged**: 2026-12-05
- **Plan**: `.ai/current-plan.md` ("Process cycle: quality metrics"; one process cycle, not archived as a plan of its own)
- **Scope**: `scripts/diff-size.mjs` (new), wall-time split / time per tool / longest calls in `scripts/session-usage.mjs`, "Diff size" and "Time" sections in `docs/quality/TEMPLATE.md`, two index columns, AGENTS.md §7 step 6a wording, all 10 earlier records backfilled. Requested by the human 2026-12-05 ("set it up and backfill", plus time tracking with speed-up proposals).
- **ACs**: none (process cycle; the human's request is the scope)

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (scripts, backfill, audit fixes) | see "Time" (session shared with docs 1) | 68,910 / 181,503 / 11,833,461 (session total, incl. docs 1) | 78 (session total) |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites; ran both scripts) | 1 min 5 s | 46,374 | 8 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | should-fix | `scripts/diff-size.mjs`, TEMPLATE, AGENTS 6a | Default `main...HEAD` misses the uncommitted cycle and untracked files, but the record is written before the commit | fixed (Main Session): default is now the working tree plus untracked files vs `main`; docs say "no argument before the commit" |
| F2 | should-fix | `2026-12-05-feat-docs-1-rules.md` Time, index row | Live session figures already stale and mixed with this cycle | fixed (Main Session): marked as an approximate snapshot; index cells say "shared session" |
| F3 | nit | `scripts/session-usage.mjs` | `AskUserQuestion` time counted as Main active | fixed (Main Session): counted as waiting on the human |
| F4 | nit | `scripts/session-usage.mjs` | Half-written last JSONL line or a prompt without `message` crashes the script | fixed (Main Session): bad lines skipped, `message` guarded |
| F5 | nit | `scripts/session-usage.mjs` | Label fell back to raw command text, which could leak a secret into committed records | fixed (Main Session): description / file / pattern only, else "(no description)"; records regenerated |
| F6 | nit | `scripts/diff-size.mjs` | Paths with spaces / non-ASCII quoted without `-z` | fixed (Main Session): `--numstat -z`, renames parsed from the NUL fields (checked on `3522ca8`: 102 files, as `git diff --numstat`) |
| F7 | nit | backfilled records | Over-limit cycles without a reason; shared-session rows look like copies | fixed (Main Session): reasons added (limit introduced at the end of robustness 4; gates 2 sized as one tooling change + 1 follow-up file); "shared session" in the index |

## Diff size

From `node scripts/diff-size.mjs` (working tree incl. untracked files vs `main`) before the commit.

| Category | Files | Lines + / − |
|---|---|---|
| production | 2 | +162 / −5 |
| tests | 0 | +0 / −0 |
| generated | 0 | +0 / −0 |
| docs | 15 | +337 / −15 |

Hand-written production files: 2 (within the limit of about 10). Production here is the two scripts.

## Time

From `node scripts/session-usage.mjs 64d74a95`; the session also covers docs 1, so the figures are for both.

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| about 52 min | 20 min 11 s | 28 min 11 s | 3 min 42 s |

Longest Main Session tool calls:
- 1 min 10 s: Bash: Run the frontend gates (docs 1)
- 0 min 20 s: Bash: Commit, merge into main, push, check for a pipeline run (docs 1)
- 0 min 10 s: Bash: Redo backfill with reasons, shared markers, safe labels

Speed-ups for the next cycle (proposals; 4 and 5 need the human's approval):
1. Start the Main Session's gate re-run in the background at the same time as the auditor (done in docs 1 and here): about 3-5 min off the critical path, same checks.
2. Brief `backend-dev` with the exact files and `docs/rules/05-golden-sample.md`: fewer exploration calls in the slowest run of a cycle (11-22 min, 27-56 calls so far); same gates.
3. Fixed Gate 2 layout (diff size, findings, gates, AC map) and no questions the rules already answer: shorter human review, the largest share of wall time (≈ 47 % across the backfilled sessions).
4. (approval needed) Standing permission to re-run a gate the harness stopped for low memory, without asking: saves one round trip; same gate.
5. (approval needed) Scope the Main Session's re-run to the side the diff touches (no frontend re-run when no frontend file or `schema.d.ts` changed): 1-4 min; the dev agent and CI still run everything. Relaxes AGENTS.md §5 as written.

## Changes to existing tests

None.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 errors |
| Backend tests | 344 unit / 391 integration, 0 failures |
| Frontend lint, type-check, tests, build | green, 327 tests |
| Browser E2E | not run (no user-facing change) |
| Pipeline on `main` | run 47384935764: first attempt **failed** at the SonarCloud quality gate (new Security Hotspot S4036, `scripts/diff-size.mjs:33`, `execFileSync('git')` resolved from PATH; backend, frontend, e2e green, deploy skipped). The human reviewed the hotspot as Safe (local developer tooling, never deployed) on 2026-12-05; re-run of the failed jobs **succeeded** (sonar, deploy green) |

## Human decisions at the gates

- Gate 2 (2026-12-05): APPROVED. Speed-ups 4 and 5 approved: re-run a harness-stopped gate without asking; the Main Session's re-run may skip the side the diff does not touch (AGENTS.md §5 "Gate-run rules").

- Request (2026-12-05): set up diff-size tracking and backfill; record tool calls and time with speed-up proposals that do not lower quality.
