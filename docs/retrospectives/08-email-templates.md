# Slice 08 retrospective: Email template management

- **Slice doc**: `docs/slices/08-email-templates.md` (ACs AC-08.1–08.11)
- **Branch(es)**: `feat/08-email-templates`
- **Delivered**: 2026-12-06 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Greeting in the Default layout** (Gate 1b): the human chose to seed *Default* with `Hello {{Name}},` around `{{Content}}` over the recommended bare `{{Content}}`. The per-email templates dropped their own greeting, so the contract email gains a "Hello" line: the one intended wording change under AC-08.1, recorded in the slice doc.
- **Default has a body only, no subject**; **the contract deadline sentence is a `{{Deadline}}` placeholder** (plain templates have no conditionals): both as recommended.
- **Editor shown as an email snapshot** (`edited_by_email`, from the token's email claim) chosen over a cross-module `IIdentityQueries`: less code, HR stays out of Identity's tables; the cost is the list shows the email as it was at edit time.
- **First real `xmin` optimistic-concurrency use**: lock `FOR UPDATE` (`SELECT *, xmin`) plus a version compare → 409 on `version`. The pattern is now a line in `docs/rules/01-backend-dotnet.md` §5.
- Accepted deviations from the plan text (audited): routes under `api/admin/email-templates` (the `AdminControllerBase` prefix); the subject-required / no-subject rule checked in the handler because it depends on the route key; a reset of an unedited template is a 200 without an audit row; the test email for Default uses subject `[Test] Default`.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `Features/EmailTemplates/EmailTemplateDraft.cs:32`, `EmailTemplates/EmailTemplate.cs:61` | PUT to Default with a blank / whitespace subject passed the check, then the entity threw → 500 instead of 400 | fixed (`subject is not null` → 400 on `subject`, cases `""` / `"  "` added) |
| should-fix | `EmailTemplates/EmailTemplateSet.cs:31` | A missing template row silently fell back to the catalogue wording: hid a broken deployment, contradicted GET/Reset (404) | fixed (throws `InvalidOperationException`; seeded-wording pins now built from catalogue rows) |
| should-fix | `Features/EmailTemplates/SendTestEmail/SendTestEmail.cs:27` | The missing-email-claim → 502 branch (must never fall back to another address) had no test | fixed (AC-08.11 test, asserts no send) |
| nit | `Features/EmailTemplates/UpdateEmailTemplate/UpdateEmailTemplate.cs:34` | `Email ?? actor` would store a user id as the editor's email | fixed (`ICurrentUser.RequireEmail()`, unit-tested) |
| nit | frontend email-template tests | AC-08.8 / AC-08.11 not named in frontend test titles | fixed |
| nit | `frontend/src/features/hr/email-templates/confirm-dialog.tsx` | Another copy of the "dialog + pending-blocked close + error" shape | not a defect: used twice locally; see §3 |
| nit | `.ai/current-plan.md`, `docs/rules/01-backend-dotnet.md` §5 | Plan named the wrong route prefix; the xmin pattern was undocumented | fixed |
| nit | `frontend/src/features/hr/email-templates/email-template-form.tsx` | Preview kept showing the old render after the draft was edited | fixed (cleared on edit, tested) |

Gate 4 also caught two E2E spec defects the frontend agent could not see without the stack: a wrong template name in a locator and a substring `getByText` match (`'Predefined wording'` also matched "Template reset to the predefined wording."). Both fixed in the spec; the second is the known pitfall in `03-verification.md` (use `{ exact: true }`).

## 3. Drift & Tech Debt Watch

- **Confirm dialog copies**: `features/hr/email-templates/confirm-dialog.tsx` is the third dialog of this shape. Trigger: the next slice needing a confirm dialog promotes it to `features/hr/shared/` instead of adding a fourth.
- **Editor email snapshot**: if admins can change their email address later, the list keeps the old one. Trigger: an "edit admin account" feature, or a second place that shows actors (then introduce `IIdentityQueries`).
- **Missing template row is now a loud failure** in the senders (an "email failed" outcome, a 500 when sending a contract). Startup seeding guarantees the rows; revisit only if templates can ever be deleted.

## 4. Time & Token Usage

```text
Session 41dd1b19-9be0-4a84-9eed-bbae94a78406  2026-12-06 07:25Z → 2026-12-06 08:54Z (wall 1 h 29 min)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, feat/08-email-templates
  Models: claude-opus-5-5
  Active 20 min 43 s | 36 requests | 32 tool calls | output 26,820 | fresh input 102,727 | cache read 3,887,173
  Wall split: active 20 min 43 s | waiting on the human 29 min 43 s | waiting on background work 38 min 48 s
  Time per tool: Bash 26× 13 min 10 s | Agent 4× 0 min 4 s | SendMessage 1× 0 min 0 s
      4 min 50 s  Bash: Gate 2: backend test suite
      2 min 36 s  Bash: Gate 4: browser E2E against isolated stack
      1 min 40 s  Bash: Gate 3: frontend lint, types, tests, build
      1 min 39 s  Bash: Fix E2E locator and re-run gate 4
      1 min 35 s  Bash: Fix exact match and re-run gate 4
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | sonnet | implementation | 19 min 19 s | 179,746 | 58 |
| `frontend-dev` | sonnet | implementation | 9 min 24 s | 82,182 | 26 |
| `code-auditor` | sonnet | audit | 3 min 38 s | 118,764 | 24 |
| `backend-dev` | sonnet | audit fixes (fresh context) | 9 min 12 s | 51,380 | 37 |
| `frontend-dev` | sonnet | audit fixes (resumed) | 6 min 37 s | 89,451 | 5 |

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 6 | +2701 / −0 |
| tests | 18 | +1512 / −2 |
| docs | 3 | +30 / −3 |
| production | 37 | +1343 / −33 |

Hand-written production files: 37 (+1343 / −33)
```
