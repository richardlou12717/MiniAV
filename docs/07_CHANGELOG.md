# Changelog

## 2026-10-17 — M2 foundation (pending verification)
- Created feature/m2-scan-foundation from merged main.
- Added optional ScanRequest.MaxFileBytes preflight size limit and regression tests; CLI defaults unchanged.
- File length is checked before hashing, not a strict byte-stream cap; size changes during scanning require future safeguards.
- M2 retains WPF UI, progress, logs and cancellation as its primary deliverables.
- Pending Windows validation and GitHub CI; no merge yet.

## 2026-10-17 — M1 errors and file-count limit (pending local verification)

- Added simulated `IOException` and `UnauthorizedAccessException` to Core regressions to verify Error reporting and exit code 3.
- Added optional `ScanRequest.MaxFiles`. Exceeding the limit reports an error instead of silently reporting a complete scan. The CLI default stayed the same.
- Local Windows verification was pending. Byte and time limits were still in the design scope.

## 2026-10-17 — M1 cancellation (Windows automation passed)

- The CLI handles Ctrl+C, requests cancellation, and returns exit code 130.
- Core checks cancellation before reporting scan results and completing a task.
- Added a Core cancellation regression that does not require a manual keypress and integrated it into the PowerShell regression script.
- The user confirmed that the Release build, Core cancellation tests, and full regressions passed. Interactive CLI Ctrl+C had yet to be verified separately. PR #1 remained Draft at this point.

## 2026-10-17 — M1 regression coverage

- Added LF and CRLF signature fixtures and a Windows junction traversal test.
- Fixed a regression assertion that mistook the `Matched=0` summary for a `MATCHED` result.
- The user verified the Windows Release build and extended regression suite (1.7 seconds, `Regression tests passed`).
- GitHub Actions verification was pending and PR #1 remained unmerged at this point.

## 2026-10-17 — M1 modularization (PR #1, unmerged at the time)

- Created scanning contracts and a coordinator in `MiniAV.Core`.
- Moved SHA-256 detection and demonstration signature loading into `MiniAV.Engines.Hash`.
- Preserved CLI arguments, output, and exit-code behavior.
- Added Windows GitHub Actions and PowerShell regressions.
- Fixed PowerShell handling of expected stderr.
- Fixed an unhandled exception when loading an invalid SHA-256 signature database.
- The user verified Debug and Release builds and regressions on Windows (`Regression tests passed`).
- Follow-up work included more reparse-point, cancellation, and error coverage, followed by CI verification before merging.

## 2026-10-17 — M0

- Selected the hybrid detection architecture and C# with .NET 10.
- Documented requirements, architecture, the security model, roadmap, engineering guidelines, and decisions.
- Wrote the read-only SHA-256 CLI prototype, demonstration signatures, and harmless fixtures.
- Used the GitHub repository `richardlou12717/MiniAV`, which was private at the time.
- The prototype built and ran on the owner's Windows PC. Production malware detection coverage was outside its scope.
