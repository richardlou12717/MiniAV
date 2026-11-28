# MiniAV Roadmap

| Milestone | Deliverables | Status |
|---|---|---|
| M0 | Project structure, documentation, and read-only CLI prototype | Complete |
| M1 | Windows build and tests, modular Core and engine, errors, cancellation, and basic scan-count limits | Complete, PR #1 merged |
| M2 | WPF GUI, scan progress, logs, cancellation, and additional scan resource limits | In progress on `feature/m2-scan-foundation` |
| M2.1 | Safe quarantine and reversible recovery with explicit authorization | Planned |
| M3 | Optional ClamAV integration and signature updates | Planned |
| M4 | Concurrency, incremental caching, and performance improvements | Planned |

M2 sequence: scan resource safeguards and progress contracts, basic WPF interface, logging and cancellation, then end-to-end Windows verification.

The SHA-256 engine uses harmless demonstration signatures. Keep Microsoft Defender enabled for endpoint protection.
