# Quality record: Robustness cycle 3 (`feat/robustness-3`)

- **Date merged**: 2026-12-04
- **Plan**: robustness plan, `.ai/current-plan.md` (cycle 3)
- **Scope**: site deactivation with active assignments (409 + count, confirmation dialog, end all in one transaction), assignment date checks, link expiry reset on ChangesRequested, duplicate candidate / employee email.
- **ACs**: AC-01.32, 01.33, 01.34, AC-02.35, 02.36, 02.37, AC-03.31, 03.32

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. E2E) | 9 min 8 s active (wall 42 min) | output 15,811 / fresh input 74,589 / cache read 2,194,652 | 21 |
| Sub | `backend-dev` | Sonnet | implementation | 13 min 48 s | 154,609 | 46 |
| Sub | `frontend-dev` | Sonnet | dialog + type-check fix | 3 min 57 s | 53,957 | 12 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 2 min 2 s | 47,006 | 7 |
| Sub | `backend-dev` (resumed) | Sonnet | audit fix round (F1, F4) | 5 min 9 s | 163,264 (includes re-read context) | 6 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | should-fix | `Features/Employees/EndAssignment/EndAssignment.cs` | Unlocked assignment read: a concurrent deactivation could end the row first, then End overwrote its end date and wrote a second audit row. | fixed (`LockAssignmentAsync` FOR UPDATE + 2 concurrency tests) |
| F2 | nit | `Features/Employees/UpdateEmployee/UpdateEmployee.cs` | Employee email can be changed to one already in use, bypassing AC-02.36. | fixed in cycle 3b (AC-03.33, human decision) |
| F3 | nit | `PersonEmails.cs` | Duplicate check decrypts every employee and open candidate per create / convert. | fixed in cycle 3b (blind index; the human rejected the O(N) scan as not production grade) |
| F4 | nit | `WorkCalendar.cs` | No unit test for the Auckland midnight / DST edge. | fixed (`WorkCalendarTests`, 12 cases) |

Process note: F3 was presented at Gate 2 as an acceptable trade-off instead of a design gap; the human corrected it. A known weakness inside the delivered scope must be fixed or scheduled, not framed as "fine at this scale" (AGENTS.md §3 rule 4).

## Diff size

From `node scripts/diff-size.mjs` on `49135a2^1..49135a2` (backfilled 2026-12-05).

| Category | Files | Lines + / − |
|---|---|---|
| production | 26 | +527 / −43 |
| tests | 22 | +744 / −50 |
| generated | 2 | +75 / −7 |
| docs | 4 | +76 / −10 |

Hand-written production files: 26 (over the limit of about 10; the limit was introduced at the end of robustness 4).

## Time

From `node scripts/session-usage.mjs d5d2b5ab` (backfilled 2026-12-05); the session also covers robustness 3b, so the figures are for both.

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 2 h 27 min | 35 min 23 s | 1 h 6 min | 45 min 35 s |

Longest Main Session tool calls:
- 6 min 59 s: Bash: Watch the pipeline run to completion
- 4 min 1 s: Bash: Run frontend lint, type-check, test, build
- 3 min 14 s: Bash: Run frontend lint, type-check, test, build

Speed-ups for the next cycle: not assessed (backfilled).

## Changes to existing tests

- Assignment test dates 2027 → 2025 (inputs and expectations together): future end dates are now refused (AC-03.32).
- `Two_candidates_with_the_same_email_are_allowed...` → `A_rejected_candidates_email_can_be_used_again...`: AC-02.36 reverses the old rule; encryption assertions unchanged.
- `CandidateConversionTests`: the pre-existing employee row now holds a valid ciphertext of a different address; assertions unchanged.
- `RequestChanges(..)` call sites pass a time argument.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings |
| Backend tests | 324 unit / 355 integration |
| Frontend lint, type-check, tests, build | green, 323 tests |
| Browser E2E | 8 / 8 (`sites.spec.ts` does not reach the dialog; covered by unit tests) |
| Pipeline on `main` | success (run 47250955632: sonar, backend, frontend, e2e, deploy) |

## Human decisions at the gates

- Gate 2: approved; required employee email edits to stay unique and the decrypt-every-row check to be replaced → cycle 3b.
