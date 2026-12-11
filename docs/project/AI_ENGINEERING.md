# AI-assisted development

I built CoreSuite on my own using [Claude Code](https://claude.com/claude-code), Anthropic's AI coding tool. Most of the application code was written by AI agents rather than by hand. I was responsible for the requirements, the business decisions, approving every design and every merge, and running and operating the system. I defined the requirements with AI help: the NZ compliance spec was drafted with an AI assistant, then reviewed and amended by me. This document describes how the work was organised and where the process has limits.

## Workflow

The process is defined in [`AGENTS.md`](../../AGENTS.md), which Claude Code reads at the start of every session, and the engineering rules in [`docs/rules/`](../rules/). Work is delivered as 18 vertical slices ([`docs/slices/`](../slices/)), each running backend, database, frontend and tests end to end. The process below has applied since slice 4. Slices 1–3 were built under an earlier, lighter version of it: their acceptance criteria and retrospectives were written afterwards.

1. **Acceptance criteria.** The AI drafts Given/When/Then criteria from the requirements and asks 3–5 business questions. I answer them and confirm the criteria before any design. *(Human gate 1a)*
2. **Design.** The AI proposes schema changes, API signatures and state transitions, pointing out where the cheapest option differs from common practice. I approve or change the design. *(Human gate 1b)*
3. **Contract freeze.** A backend agent creates the entities, the migration, the routes and the DTOs. The OpenAPI document is generated and its hash recorded.
4. **Parallel implementation.** A backend agent and a frontend agent work against the frozen contract. Each may write only in its own folder, and the frontend agent may not change the contract. Tests are written in this step.
5. **AI code audit.** A separate agent with a fresh context reviews the diff against the rules and the acceptance criteria. Its findings are fixed or explicitly resolved.
6. **Quality gates.** The full build, the test suites and the end-to-end run must pass ([TESTING.md](TESTING.md)).
7. **Review and merge.** I review the change summary, the audit findings, the gate output and a retrospective, look at the code where needed, and approve the merge. I do not read every line of every diff. Deploying is a separate, manual action. *(Human gate 2)*

| Role | Who | Model |
|---|---|---|
| Orchestration, design proposals, infrastructure and documentation changes | Main Claude Code session | Claude Opus |
| Backend and frontend implementation | `backend-dev`, `frontend-dev` sub-agents | Claude Sonnet |
| Code audit | `code-auditor` sub-agent | Claude Opus (Sonnet in earlier slices) |
| Commits | `git-committer` sub-agent | Claude Haiku |
| Requirements, decisions, approvals, secrets, deployment | Me | — |

The agent definitions are in [`.claude/agents/`](../../.claude/agents/).

## What I decided

The retrospectives ([`docs/retrospectives/`](../retrospectives/)) record the decisions made at each gate. Since slice 16, each decision is marked as either the AI's recommendation or my override. Examples:

- **Adding requirements:** e-signatures and automatic contract generation moved into scope, and I added the NZ labour-hire onboarding requirements ([`docs/prd-baseline.md`](../prd-baseline.md) §7).
- **Overriding the AI:**
  - At activation, payroll and right-to-work fields are copied to the employee. The AI had proposed copying only the profile.
  - An unused legacy activation feature was removed completely. The AI had proposed keeping it.
- **Asking for the better option, not the quick one:**
  - The email outbox instead of "send after commit".
  - Batch sending through Resend.
  - Production secrets moved from a hand-edited server file to GitHub Environment secrets.
  - A domain term kept as it was, rather than renamed to silence an analyser warning.
- **Process rules added after problems:**
  - Acceptance criteria before any code.
  - New lint rules instead of repeated review comments.
  - The SonarCloud gate in CI only, with the IDE plugin for local feedback.

## Limits of the process

- **The code audit is not independent.** The auditor is another Claude agent. It has a fresh context and its own instructions, but it comes from the same model family as the code's author. Across the slices it reported 15 must-fix and about 90 should-fix findings, Each was addressed before merge: fixed, deferred to a later slice, or explicitly accepted by me, and recorded in the slice's retrospective. It is still not a substitute for review by another engineer, and it has missed things. For example, in slice 4 it did not check test coverage of new database locks; its brief now asks for that explicitly.
- **Acceptance criteria are not independent validation.** The AI drafts them and I confirm them. There is no domain expert, customer or legal review behind them.
- **Test-first was not always followed.** In slice 16 the backend agent wrote the handlers before the tests. The retrospective recorded it, and later briefs ask for the failing test run as evidence.
- **Some defects were found only by later layers:**
  - A dialog whose submit button went off-screen was found by Playwright, not by unit tests (slice 15).
  - A production deploy with a wrong `DOMAIN` secret took the site down (slice 9). Validation of `DOMAIN` when the deploy job writes the server's settings, and a public health check after each deploy, were added in response.
- **Responsibility stays with me.** Passing gates and a clean audit show that the code meets the written rules and tests. They don't show that the rules and tests cover everything.

## What worked

- **A frozen API contract** let the backend and frontend agents work in parallel without drifting apart. CI fails if the generated files are stale.
- **Written rules and retrospectives** gave each new session, which starts with no memory, the decisions and pitfalls of earlier slices.
- **Real-database integration tests and a full-stack E2E run** caught problems that isolated unit tests could not.
- **Limiting each agent's scope** kept agents from touching each other's work: write access only to its own folder, and no state-changing git commands except for the committer.
