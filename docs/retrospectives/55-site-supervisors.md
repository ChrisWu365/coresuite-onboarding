# Slice 55 retrospective: Site supervisors

- **Slice doc**: `docs/slices/55-site-supervisors.md` (ACs AC-55.1–55.28)
- **Branch(es)**: `feat/55-site-supervisors`
- **Delivered**: draft pull request 2026-12-30. Gate 2 is not passed: the coordinator asks the human before the merge.

## 1. Human Steering & Architectural Decisions

The human approved the start of the slice. All other decisions were made by the agent (autonomous mode) and none is approved by the human. The full list is in the slice doc.

- **Row-level security as the one rule**: chosen over a filter on the EF context and over a check in every handler, because both miss raw SQL or a forgotten line. Endpoints and permissions are closed as well, so a mistake in one layer does not open a person.
- **The limit belongs to the membership**: chosen over the role, because ten supervisors would need ten roles.
- **A role with company-wide permissions is cut, not refused**: a role can be edited after the limit is set.
- **No copied H&S links for a limited member**: found by the `gate-reviewer`. A copied link outlives the limit.
- **`X-Access-Version` on every answer**: added after the audit and changed the frozen contract. Chosen over reading `me` on focus or by a timer, which leave a window.
- **AC-55.26 was reduced while building**: the browser test stack sends no email, so a limited member cannot exist there.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `use-permission-refresh.ts` | A changed limit was not noticed without a 403 | fixed (`X-Access-Version`) |
| must-fix | `BulkAssignHsDocuments.cs`, `BulkEmailHsLinks.cs` | The result of the lock was ignored; a possible error 500 | fixed |
| must-fix | `InvitationAcceptance.cs` | No test: without its two lines an invited supervisor sees everyone | fixed |
| must-fix | `Slice55SiteLimit.cs` | The date rule of the policy was untested | fixed |
| must-fix | `SiteLimitAccessTests.cs` | The "foreign file" was a random id; numbers were not compared | fixed |
| must-fix | `TenantConnectionInterceptor.cs`, `TenantInvitation.cs` | Sonar: nested ternary, nine parameters | fixed |
| nit | several (first audit) | Default that fails open, flag on an entity, fixtures, rollback and export cases | fixed |
| must-fix | `use-selection.ts` | Second audit: an access change split the bulk selection ("3 selected", then "1") | fixed |
| should-fix | `ChangeMemberRole.cs` | Second audit: complexity 16 | fixed |
| nit | several (second audit) | Change heard in the calm period forgotten, refused answers dropped late, weak lock test, wording | fixed |

| nit | `use-selection.ts` | Third look: ticked people came back when the access changed while the list was closed | fixed, seen red first; this last fix was not audited again |

No audit found a way for a limited member to see, count or change a person of another site.

## 3. Drift & Tech Debt Watch

- What a limited member sees is not tested in a browser. Trigger: the next slice about members or invitations. A mail catcher in the E2E stack closes it for slices 33, 51, 55 and 60.
- `InviteMemberHandler.HandleAsync` has a cognitive complexity of 15, the limit. The next rule there needs a split first.
- Older code after a rollback without the `Down` migrations shows no people to anyone (closed on purpose).
- An `Owner` with a limit through damaged data cannot be repaired in the app: 409 for every change of it.

## 4. Efficiency & Next Improvement

### Usage

Measured before the commit.

```text
Session c5a5cc7b-b270-472b-a598-520df7f7280e  2026-12-30 02:52Z → 2026-12-30 06:14Z (wall 3 h 21 min)
  First prompt: Build slice 55 (site supervisors), docs/slices/55-site-supervisors.md, from Phase 1 to a draft pull 
  Branches: main, feat/55-site-supervisors
  Models: claude-opus-5-6
  Active 12 min 46 s | 53 requests | 88 tool calls | output 76,067 | fresh input 514,986 | cache read 9,957,222
  Wall split: active 12 min 46 s | waiting on the human 0 min 0 s | waiting on background work 3 h 8 min
  Time per tool: Bash 68× 4 min 41 s | Agent 8× 0 min 53 s | WebSearch 3× 0 min 42 s | SendMessage 4× 0 min 14 s | EnterWorktree 1× 0 min 1 s | ListAgents 1× 0 min 0 s | ToolSearch 2× 0 min 0 s
      0 min 54 s  Bash: Confirm the criteria and install frontend packages
      0 min 45 s  Agent: Contract freeze slice 55
      0 min 28 s  WebSearch: (no description)
      0 min 14 s  Bash: Record the contract change after the audit
      0 min 11 s  Bash: Check the contract hash and record the results
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `gate-reviewer` | see agent file | gates 1a and 1b, two looks | 4 min | 212,904 | 29 |
| `backend-dev` | see agent file | contract freeze and implementation | 1 h 39 min | 333,394 | 94 |
| `frontend-dev` | see agent file | implementation | 24 min | 244,343 | 41 |
| `code-auditor` | see agent file | first audit | 4 min | 302,083 | 39 |
| `backend-dev` | see agent file | audit fixes | 38 min | 219,674 | 52 |
| `frontend-dev` | see agent file | audit fixes | 29 min | 111,632 | 27 |
| `code-auditor` | see agent file | second audit and third look | 4 min | 197,388 | 26 |
| `frontend-dev` | see agent file | fixes of the second audit | 15 min | 82,747 | 15 |

Elapsed times are the harness's, and the longest run includes waiting for the shared memory lock.

### Improvement

- **Rework share**: about 36 % (611,000 of 1,704,000 tokens).
- **Largest avoidable cost**: the app's missing notice of a changed limit. The design named the refresh after a 403 and nobody asked what happens when no 403 comes. It cost a contract change, two fix runs and most of the second audit.
- **Result of the last change** (slice 63 proposed searching the git history for retired values of a changed column; not made): not applicable, this slice changes no stored value.
- **One change for the next slice**: proposed, not made: "a slice that changes what somebody may see says in its design how an open page learns about it when nothing is refused". File: `docs/rules/reference/tests-and-briefs.md`. Judge it by audit findings about stale screens.

## 5. Diff Footprint

Measured before the commit, working tree against `main`.

```text
Range: main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 7 | +3794 / −14 |
| tests | 45 | +2218 / −40 |
| docs | 11 | +588 / −7 |
| production | 88 | +1456 / −310 |

Hand-written production files: 88 (+1456 / −310)
```
