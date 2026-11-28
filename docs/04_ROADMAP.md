# MiniAV Roadmap at M3 Planning

| Milestone | Deliverables | Status at planning |
|---|---|---|
| M0 | Project structure, documentation, and read-only CLI prototype | Complete |
| M1 | Modular Core and hash engine, CLI, errors and cancellation, Windows regressions, and CI | Complete, PR #1 merged |
| M2 | WPF GUI, logging, cancellation, resource budgets, batched refresh, bounded display logs, and regressions | Complete, PR #2 merged |
| M2.1 | Safe quarantine and reversible recovery with explicit authorization | Design pending, subject to separate review |
| M3 | Optional out-of-process ClamAV adapter and a signature update plan | Next milestone |
| M4 | Concurrency, incremental caching, and performance improvements | Planned in this initial roadmap |

## M3 startup sequence

1. Create a separate feature branch from current `main`. Review architecture, security boundaries, and relevant licensing first.
2. Define external engine installation and discovery, signature sources and update policy, direct process arguments, timeouts and cancellation, and exit-code and failure mappings.
3. Use a controllable test process for unit and regression tests with harmless files.
4. Add opt-in CLI and WPF integration as needed. Complete local Windows and GitHub CI verification before requesting a merge.

The baseline SHA-256 scanner uses harmless demonstration signatures. A `NO_MATCH` result does not establish that a file is safe. Keep Microsoft Defender enabled. Scanning leaves files in place and does not execute, delete, move, or quarantine them.

See [project status](../PROJECT_STATUS.md) for current development and the opt-in ClamAV preview.
