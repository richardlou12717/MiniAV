# MiniAV — Project Status / Cross-session Handoff

Last updated: 2026-11-28
Status: **M0–M2 and M4.1/M4.2 are available on stable `main`.**

## Combined M3/M4 Windows preview
- Integration takes place on `feature/m3-m4-integration`. It combines stable M4 custom signatures with the existing opt-in ClamAV adapter and supervised Worker.
- Demo SHA-256 remains the default. Both ClamAV modes are explicit selections. Draft PR #3 and the published standalone previews remain the references for prior M3 acceptance.
- Joint Windows acceptance passed on `8411239`. The packaged CLI exercised both ClamAV modes with a controlled scanner, SHA-256 and byte-pattern matches, and rejection of mixed engine flags. The supervised CLI also passed a harmless-file scan with the installed ClamAV signature database. The packaged WPF passed switching between custom signatures and both ClamAV modes with a controlled scanner, preserving the custom database path and scanned file contents.
- [Windows CI](https://github.com/richardlou12717/MiniAV/actions/runs/46217681139) passed CLI/WPF builds, regression tests, supervised Worker checks, combined packaging and the packaged CLI smoke.
- Local candidate `MiniAV-M3-M4-Combined-Windows-x64-8411239.zip`. SHA-256 `5EF3FBAFF46ACB61B0FCEC1A9F5FC35C68861EBCC839322107B15E7AFCAD406A`. No release was published. Integration remains separate from `main` and PR #3.

## M4 custom signatures merged — 2026-11-28
- [PR #4](https://github.com/richardlou12717/MiniAV/pull/4) merged M4.1 SHA-256 and M4.2 byte patterns into `main` at `13b848d`. [Windows CI](https://github.com/richardlou12717/MiniAV/actions/runs/46216264744) passed for the integration commit before merging.
- M3 remains a separate ClamAV prerelease and Draft PR #3. Optional YARA and sample-assisted authoring remain deferred.

## M4 Windows x64 prerelease published — 2026-11-28
- With user authorization, published [m4-custom-signatures-preview.1](https://github.com/richardlou12717/MiniAV/releases/tag/m4-custom-signatures-preview.1) at Windows CI-tested commit `1ccc940`.
- Re-downloaded the [published ZIP](https://github.com/richardlou12717/MiniAV/releases/download/m4-custom-signatures-preview.1/MiniAV-M4-Custom-Signatures-win-x64-1ccc940.zip) and verified SHA-256 `0B3943F59C8F6FB088D3DDBF456650F03B2033809002DA649B2C8A02912F294A`. The preview covers M4.1 SHA-256 and M4.2 byte patterns.
- The M3 ClamAV prerelease remains separate. Optional YARA and sample-assisted authoring remain deferred.

## M4.2 Bounded byte-pattern scanning — 2026-11-28 (WINDOWS PASS)
- [Windows CI](https://github.com/richardlou12717/MiniAV/actions/runs/46192109887) and local regression passed on `1ccc940`. Coverage includes split-buffer matching, a Unicode path, fixed/wildcard patterns, mixed SHA-256 priority, and incomplete results at size/work limits. Packaged CLI and WPF both passed harmless-file smoke; WPF also verified editing an offset changes the match result.
- Custom databases can contain SHA-256 digests and byte patterns. CLI and WPF support hex values, whole-byte wildcards and optional zero-based offsets. Pattern rules use format v2; hash-only v1 databases remain readable.
- Scans use overlapping 128 KiB chunks, no more than 32 pattern rules, a 32 MiB file limit and a per-file matching-work limit. Limits report an incomplete scan. Matches remain report-only.
- Optional YARA and sample-assisted authoring are deferred in the agreed M4 scope. The accepted Windows x64 candidate is `MiniAV-M4-Custom-Signatures-win-x64-1ccc940.zip` (SHA-256 `0B3943F59C8F6FB088D3DDBF456650F03B2033809002DA649B2C8A02912F294A`). It was subsequently published with the user's approval as recorded above.

## M4.1 Windows x64 preview candidate — 2026-11-28 (ACCEPTED)
- Added an explicit Custom SHA-256 selection and a rule manager for editing, enabling, disabling, deletion, import and export. Both interfaces use the same store and the same report-only hash scan implementation.
- Packaged CLI and local WPF acceptance passed on `5ac8dfa`. WPF covered default/custom mode switching, rejecting an invalid digest, adding/editing/disabling/enabling, disabled no-match, enabled match, and unchanged file hash. CLI package independently passed adding and scanning a harmless fixture.
- [Windows CI](https://github.com/richardlou12717/MiniAV/actions/runs/46190999447) passed builds, CLI/Core regressions, and both package builds.
- Candidate ZIP `MiniAV-M4.1-SHA256-Preview-win-x64-5ac8dfa.zip` is ready locally. SHA-256 `AE4FC94FB6F2268E44346233C26FD51C4BEFF783764F96AC75145A523612FCD9`. This SHA-256-only candidate was superseded by the combined M4 preview. M3 continues on its own prerelease.

## M4.1 CLI rule management and backup — 2026-11-28 (WINDOWS PASS)
- Local Windows and [Windows CI](https://github.com/richardlou12717/MiniAV/actions/runs/46190500104) passed on `9315b1f`. The new tests cover edit and delete, export without overwrite, merging with enabled state preserved, and byte-for-byte rollback on conflicting or malformed input.
- Added metadata and digest editing, rule deletion, strict merge import and non-overwriting export of the custom database. Reads remain snapshot-based; writes are serialized and committed through a same-directory replacement.
- WPF rule management is tracked above. The scan itself remains report-only.

## M4.1 CLI first slice — 2026-11-28
- Add and list user-managed SHA-256 rules, toggle enabled state, and scan against a separate custom database. Hits report the enabled rule ID as a Custom Signature Match. The demo engine entry point keeps its existing behavior.
- Local Windows regression and [Windows CI](https://github.com/richardlou12717/MiniAV/actions/runs/46190093604) passed on `744c14d`, including storage round-trip, toggling enabled state, duplicate/invalid inputs, match/no-match and unchanged file digest. WPF management is tracked above. Hex patterns and YARA remain later proposals.

## Source of truth and branches
- Private GitHub repository: https://github.com/richardlou12717/MiniAV
- Stable branch: `main`. M4 source branch: `feature/m4-custom-sha256` (merged via PR #4). M3 remains separately available as an opt-in preview.
- M1: PR #1 merged on 2026-10-17 (`d9efa61bcb9de3d7c7889a9fb53157a5da083990`).
- M2: PR #2 merged on 2026-10-17 (`64e366996d19e4d2e02bd3540326c883b57f35e5`).
- M2 feature branch `feature/m2-scan-foundation` is historical; do not develop M3 on it.
- User Windows working directory: `C:\Projects\MiniAV`.
- GitHub files are authoritative; read them anew in each session.

## Product and safety scope
- Windows x64; C# / .NET 10. Local, on-demand read-only scanning.
- Two front ends: CLI and WPF. Core interfaces and Hash engine are separate projects.
- SHA-256 signatures are harmless *demo-only*; `NO_MATCH` never means a file is safe.
- No real malware signature coverage, no auto deletion, execution, moving, quarantine, Defender replacement, driver, or background telemetry.
- No automatic file/path uploads or disk logs. Manual WPF log export is explicitly user initiated.

## Implemented (M0–M2)
- `src/MiniAV.Core`: `IScanEngine`, `ScanCoordinator`, request/results/outcome, cancellation and fail-closed error reporting.
- Limits: optional `MaxFiles`, actual streaming `MaxFileBytes` (with file-length preflight), optional overall `MaxScanDuration`. Timeout/limit errors are **incomplete scans**, not clean results.
- `src/MiniAV.Engines.Hash`: async SHA-256 with demo JSON signatures.
- `src/MiniAV.Cli`: `--path` and `--db`; exit 0=not matched without errors, 1=demo match, 2=input error, 3=scan incomplete/error, 130=user Ctrl+C.
- `src/MiniAV.Wpf`: browse file/folder/database, optional resource limits, live counts, results, cancel/restart, explicit Save log.
- UI results: batched 100ms / up to 400 results per update; bounded pending result queue (2,000), about 500,000 display characters. Older entries may be omitted; exported display log says `PARTIAL DISPLAY LOG` if truncated. Not a complete forensic/audit log.
- `ScanCloseGate`: defers WPF window close while scan is running and requests cancellation; Core regression deterministically verifies worker-exit ordering. Native WPF Close event is not independently UI-automated.
- No reparse-point traversal; report Error/Skipped distinctly from NoMatch.

## Verified and accepted (2026-10-17)
- User Windows: Release Core/CLI builds, full `scripts/regression-test.ps1` including cancel, simulated read/access errors, MaxFiles, size/time, close lifecycle.
- User Windows: Release WPF build; UI fixture scan, browse, counters, manual log export, all three limit fields and blank/unlimited behavior.
- User Windows: large directory (more than 18,000 results), mid-scan cancellation, restart after cancel, bounded UI log/export behaviors.
- GitHub Actions: two passing checks for final M2 PR head `976b96617c018152d2a26974a0e2f725f0e7c04d`; Windows pipeline includes CLI & WPF Release builds and Core/CLI regression.
- M2 merged with explicit user authorization. No need to re-merge PR #2.

## Known limitations / deferred work
- No actual antivirus detection coverage; no ClamAV implementation yet.
- WPF displayed and saved logs are bounded, possibly partial. A full streaming report requires a separate design and explicit opt-in.
- Native UI automation, real ACL-denied integration, and manual CLI Ctrl+C checks may be added later; not represented as completed.
- File system can change while hashing; scan results are point-in-time. No quarantine or remediation.
- No claim of production-grade security certification or full testing.

## Next milestone: M3 (not started)
1. Read this status, `docs/02_ARCHITECTURE.md`, `docs/03_SECURITY_MODEL.md`, `docs/05_DECISIONS.md`, `docs/06_ENGINEERING.md` and latest related code.
2. Create a new feature branch from latest `main`; leave `main` stable.
3. Design optional independent-process ClamAV adapter: executable discovery/installation assumptions, process isolation, safe ArgumentList, scan inputs, structured result/error mapping, exit codes, timeouts/cancellation, resource caps.
4. Review ClamAV licensing/distribution, signature source/authenticity, update/rollback and offline behavior before implementing updater.
5. First develop deterministic fake-process tests with harmless fixtures, then implement adapter and run Windows CI/local checks; propose a new Draft PR.
6. Keep feature optional and read-only; no silent Defender changes, download, quarantine or execution of scanned files.

## Collaboration
- ChatGPT is project architect/developer; user runs Windows verification.
- Use feature branches and PRs, document code changes and real test outcomes.
- Never commit personal files, malware samples, secrets, private scan logs, or quarantine content.

## Next-session starter
"Continue MiniAV in the GitHub repository `richardlou12717/MiniAV`. Read `PROJECT_STATUS.md` on `main`, then the relevant architecture documents and code. Start with the M3 out-of-process ClamAV adapter design."
