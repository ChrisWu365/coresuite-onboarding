# Quality records

One record per review cycle in `cycles/`, written by the Main Session at the end of the cycle from [`TEMPLATE.md`](TEMPLATE.md) (AGENTS.md §7 step 6a). This index has one row per cycle; open the record for the agent runs, every audit finding with its resolution, test changes and gate results.

Records start with the robustness plan (2026-12-04). Earlier cycles are summarised in the agent usage tables of the archived plans in `docs/plans/` and are not converted.

| Merged | Cycle | Branch | ACs | Findings (must / should / nit) | Fix rounds | Sub-agent tokens | Tests (unit / integration / frontend / E2E) | Pipeline |
|---|---|---|---|---|---|---|---|---|
| 2026-12-04 | [Robustness 1](cycles/2026-12-04-feat-robustness-1.md) | `feat/robustness-1` | AC-01.27, 01.28, 03.30 | 0 / 0 / 2 (not itemised) | 0 (Main fixed 1 nit) | 169,114 | 310 / 331 / – / – | success |
| 2026-12-04 | [Robustness 2](cycles/2026-12-04-feat-robustness-2.md) | `feat/robustness-2` | AC-01.29-31, 02.39 | 0 / 3 / 2 (not itemised) | 1 | 160,831 | – / – / 317 / 8 | success |
| 2026-12-04 | [Robustness 3](cycles/2026-12-04-feat-robustness-3.md) | `feat/robustness-3` | AC-01.32-34, 02.35-37, 03.31-32 | 0 / 1 / 3 | 1 | 418,836 | 324 / 355 / 323 / 8 | success (run 47250955632) |
| 2026-12-04 | [Robustness 3b](cycles/2026-12-04-feat-robustness-3b.md) | `feat/robustness-3b` | AC-03.33 (+ AC-02.36/37 reimplemented) | 0 / 1 / 4 | 0 (Main Session fixed F1, F2, F5) | 169,222 | 332 / 366 / 323 / 8 | success (run 47262366006) |
| 2026-12-04 | [Robustness 4](cycles/2026-12-04-feat-robustness-4-security.md) | `feat/robustness-4-security` | AC-01.35-39, 02.38 | 0 / 1 / 3 | 1 | 239,066 | 339 / 391 / 327 / 8 | success (run 47274896104) |
| 2026-12-04 | [Gates 1 + favicon](cycles/2026-12-04-feat-gates-1-eol.md) | `feat/gates-1-eol`, `feat/ui-favicon` | AC-G.1-2 | 0 / 0 / 3 | 0 | 23,169 | 339 / 391 / 327 / – | success (run 47285698050) |
| 2026-12-04 | [Gates 2](cycles/2026-12-04-feat-gates-2-analyzers.md) | `feat/gates-2-analyzers` | AC-G.3, G.5, G.6 | 0 / 2 / 2 | 0 (Main Session fixed F3, F4) | 97,283 | 339 / 391 / 327 / – | success (run 47293121030, attempt 3, after the human restored SonarCloud permissions) |
| 2026-12-04 | [Gates 3](cycles/2026-12-04-feat-gates-3-style.md) | `feat/gates-3-style` | AC-G.4, G.5, G.6 | 0 / 0 / 3 | 0 (Main Session fixed F3) | 89,531 | 339 / 391 / 327 / – | success (run 47305159795) |
| 2026-12-04 | [Architecture 1](cycles/2026-12-04-feat-architecture-1-archunit.md) | `feat/architecture-1-archunit` | AC-A.1-9 | 1 / 0 / 2 | 0 (Main Session fixed F1, F2) | 99,071 | 344 / 391 / 327 / – | success (run 47315000597) |
| 2026-12-05 | [Docs 1](cycles/2026-12-05-feat-docs-1-rules.md) | `feat/docs-1-rules` | AC-D.1-9 | 0 / 2 / 2 | 0 (Main Session fixed F1-F3) | 76,577 | 344 / 391 / 327 / – | none (docs only) |
