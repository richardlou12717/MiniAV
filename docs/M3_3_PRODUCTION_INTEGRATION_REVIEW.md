# M3.3 — Native launcher production-integration safety review

Date: 2026-10-20. Scope: isolated `WindowsSuspendedLauncher`, `ClamJob`, `ClamProcessRunner`, `ClamAvScanEngine`. **Review only: production runner unchanged, PR #3 Draft.**

## M3.3 Packaged CLI regression gate — 2026-11-28
- The Windows workflow now executes the built preview CLI with its bundled Worker and a harmless synthetic scanner. It checks `NoMatch`, signature match, and incomplete-scan handling, including CLI exit codes 0, 1 and 3 and paths containing spaces.
- The new case passed locally and on [Windows CI](https://github.com/richardlou12717/MiniAV/actions/runs/46189497916) at `8caa9ea`. The published preview remains the personal-use release; this commit adds regression coverage to the development branch.

## M3.3 Personal-use preview accepted — 2026-11-28
- The project owner ran the preview locally and reported that it was satisfactory for their personal use. This is user acceptance feedback; no performance measurements or detailed test output were supplied.
- Keep the published preview available as an opt-in personal-use path. Production integration requires a separate decision, and PR #3 remains Draft.

## M3.3 Windows x64 prerelease published — 2026-11-28
- User approved publication of [m3-clamav-preview.1](https://github.com/richardlou12717/MiniAV/releases/tag/m3-clamav-preview.1). The tag resolves to the Windows CI-tested commit `d5c0f5c`.
- [Windows x64 ZIP](https://github.com/richardlou12717/MiniAV/releases/download/m3-clamav-preview.1/MiniAV-ClamAV-Preview-win-x64-07f3ef6.zip) was re-downloaded from the published release and its SHA-256 matched `04a5ee70feed506a65c7beb3d3fb73c0dc57afb79b2c072661af78b40ccbd149`.
- PR #3 remains Draft. The release is an opt-in preview; the existing default Runner and the main branch are outside this publication.

## M3.3 Opt-in Windows preview integration — 2026-11-28 (WINDOWS PREVIEW ACCEPTED)
- Built framework-dependent Windows x64 CLI, WPF and Worker packages from `07f3ef6`. The packaged CLI returned `NoMatch` and exit 0 for a harmless file using the installed ClamAV database. Local WPF acceptance covered cancelling an active Worker, restarting a scan to completion, and closing during a scan while waiting for Worker exit.
- The preview failure regression on `3810217` passed: valid packet accepted; abnormal exit, truncated packet and oversized packet rejected; filesystem cleanup failure blocked subsequent launches on the same supervisor. The full Windows smoke and regression suite and all five configured supervisor checks also passed locally on 3810217. Both app packages built and their bundled Worker executables were verified. [Windows CI](https://github.com/richardlou12717/MiniAV/actions/runs/46186530358) passed on `d5c0f5c`, including the standard regressions, five supervisor checks and CLI/WPF package builds.
- Local ZIP generated and checked for both app executables and their paired Worker. SHA-256 `04A5EE70FEED506A65C7BEB3D3FB73C0DC57AFB79B2C072661AF78B40CCBD149`. This archive was subsequently published as described above.
- The approved preview adds a separately publishable `MiniAV.ClamAV.Worker`, bounded versioned results, and explicit CLI/WPF selection. The supervisor launches the Worker suspended with no inherited pipe handles, assigns its Job before resume, confirms quiescence and handle cleanup, and disables its instance after unconfirmed cleanup.
- `scripts/build-clamav-preview.ps1` produces separate CLI and WPF x64 directories with bundled Workers. The approved opt-in Windows x64 preview has passed the local and hosted acceptance gates. The archive was subsequently published with the user's approval. The shipping default Runner still uses its existing path.

## M3.3 Release decision — 2026-11-28
- [Windows CI run 816](https://github.com/richardlou12717/MiniAV/actions/runs/46184578972) passed on `33dcc1a`: CLI/WPF builds, existing regressions, and the new required CI step for cancellation with a descendant, bounded result protocol, pending-read Worker reap and deferred reader capacity. Installed-database harmless smoke passed locally on `15d1017`.
- The supervised Worker is hosted by the regression project. The five-byte result is feasibility evidence, and there is no packaged Worker or CLI/WPF integration to release. PR #3 remains Draft and the shipping Runner uses its existing path.
- Proposed next release scope for approval: an opt-in Windows preview with a separately packaged Worker and a fail-closed contract. Publish a scan result only after clean Worker exit, observed Job quiescence and successful cleanup. If cleanup cannot be confirmed, return an incomplete scan, surface the diagnostic, and block further launches in the affected supervisor instance. Explicitly document the failure of first valid Job close and truly uninterruptible kernel I/O as platform limits.
- Before a preview release, verify packaged Worker discovery, bounded structured result and diagnostics, installed ClamAV smoke, CLI and WPF lifecycle behavior, and clean Windows CI for the integrated candidate. Default Runner replacement and merging require separate authorization.

## M3.3 Cancellation reaps the supervised Worker tree — 2026-11-28 (WINDOWS PASS)
- Local Windows PASS on `54ab9d5` (exit 0) for the extended `--native-isolated-result-cancellation-test` and the affected `--native-completed-scan-descendant-test`.
- The extended `--native-isolated-result-cancellation-test` verifies a live Worker and its live harmless descendant after result publication. It checks the descendant's tracked process handle and explicit Job termination exit code after cancellation, as well as zero Job members and rejection of the published packet.
- [Windows CI run 810](https://github.com/richardlou12717/MiniAV/actions/runs/46182621672) passed for the prior cancellation change. Actual first valid Job close failure and truly uninterruptible kernel I/O remain release gates.

## M3.3 Caller cancellation of supervised Worker — 2026-11-28 (WINDOWS PASS)
- Local Windows PASS on `4acbd53` for `--native-isolated-result-cancellation-test` and the affected `--native-isolated-result-protocol-test` (exit 0).
- The isolated supervisor honors caller cancellation separately from its deadline. Both paths discard pending results and confirm bounded Job cleanup. If cleanup also fails, the operation and cleanup failures are reported together.
- The opt-in `--native-isolated-result-cancellation-test` requests cancellation after the Worker publishes a complete packet while still alive. It requires the original cancellation token, confirmed explicit Worker termination, and no scan result.
- This changes only the regression prototype. The production Runner and the open release gates are unaffected.

## M3.3 Supervised real ClamAV harmless-file smoke — 2026-11-28 (WINDOWS PASS WITH INSTALLED DATABASE)
- After user approval, FreshClam updated the installed daily database from 28157 to 28194; main 63 and bytecode 339 were already current. The focused `--native-supervised-real-clam-test` then passed locally on `15d1017` using the installed database (exit 0, `NoMatch` for the harmless fixture).
- Local Windows PASS on `15d1017` for the real supervised ClamAV harmless scan using a disposable database containing a single benign test signature, and for the affected packet protocol test. Both exited 0. [Windows CI run 804](https://github.com/richardlou12717/MiniAV/actions/runs/46181189368) also passed.
- Before the update, the installed database did not pass MiniAV acceptance. A read-only direct ClamAV invocation exited 0 but wrote `The virus database is older than 7 days!` to stderr. MiniAV correctly transported an incomplete scan as an error. The temporary test database was used separately to isolate that diagnostic.
- The opt-in `--native-supervised-real-clam-test` runs a harmless temporary file through the existing scan engine and isolated native runner in a separately supervised Worker, then checks the versioned result for `NoMatch`. The supervisor owns the sample and waits for a clean Worker exit and an empty Job before reading the result.
- This is a regression fixture outside the production path. It tests a single harmless scan, not malware detection or signatures' freshness. The outstanding kernel I/O and real first Job-close gates remain open.
- [Windows CI run 798](https://github.com/richardlou12717/MiniAV/actions/runs/46180510507) passed for the previous protocol implementation.

## M3.3 Bounded isolated Worker result protocol — 2026-11-28 (WINDOWS PASS)
- Local Windows PASS on `ab41581` for `--native-isolated-result-protocol-test` and `--native-isolated-reader-supervisor-test` (exit 0). The existing supervisor test covers the shared launch and reap code refactored for the packet prototype.
- The opt-in supervisor fixture now reads a versioned, five-byte result file only after the Worker and its Job exit cleanly. It reads at most six bytes to detect oversized input and rejects truncated, invalid or oversized packets. The Worker deadline is five seconds, followed by the existing bounded Job reap on timeout.
- The focused `--native-isolated-result-protocol-test` checks a complete result, truncated and oversized packets, and a timed-out Worker that attempts to publish a complete packet before exit. This is a fixed-size local-file protocol prototype with synthetic outcomes. Production and real ClamAV behavior are outside this acceptance.

## M3.3 Isolated reader supervisor feasibility — 2026-11-28 (WINDOWS PASS)
- Local Windows test passed on `f3974cb` (exit 0): `M3.3 supervisor reaped isolated worker with pending overlapped read`. The first fixture run overconstrained the live Job member count. The revised test requires a live worker and positive Job membership before termination, then zero Job members and the explicit termination exit code.
- Added opt-in `--native-isolated-reader-supervisor-test`: start a harmless worker suspended, attach its private Job before resuming, and avoid inherited handles and redirected pipes on the supervisor boundary. The worker creates a real pending overlapped read and defers reader cleanup. A readiness marker tells the supervisor when to terminate the Job. Require the worker's explicit termination exit code and zero Job members within a bounded wait.
- This regression prototype exercises supervised process exit while a real, cancellable pipe read is pending. It does not establish that an OS-level uninterruptible I/O operation allows process teardown or resolve a genuine failure of the first valid Job-handle close. It carries no scan result protocol and requires no production Runner switch.
- [Windows CI run 786](https://github.com/richardlou12717/MiniAV/actions/runs/46179064321) passed for the previous reader-capacity change.

## M3.3 Bound deferred overlapped reader ownership — 2026-11-28 (WINDOWS PASS)
- Local Windows focused test passed on `8b776aa` (exit 0): `M3.3 native reader capacity retained and restored after deferred cleanup`.
- The isolated launcher reserves one of eight process-wide slots before creating overlapped pipes. If all slots are occupied it returns an I/O error before launch. A slot follows its reader owner and becomes available after terminal readers and resource disposal, including deferred disposal. This imposes a prototype concurrency ceiling of eight active or deferred owners.
- The extended `--native-forced-reader-join-test` uses a single-slot gate to exercise rejection before process creation and recovery when a synthetic held reader completes. This limits accumulation under stalls, while indefinite kernel I/O and genuine first valid Job-close failure remain open release gates.

## M3.3 Completed scan with live Job descendant — 2026-11-28 (WINDOWS PASS)
- Local Windows test passed on `d6e28fa` (exit 0): `M3.3 completed scan live descendant terminated before returning the result`. [Windows CI run 782](https://github.com/richardlou12717/MiniAV/actions/runs/46178229822) also completed successfully.
- Added the isolated `--native-completed-scan-descendant-test`. Its harmless worker inherits no output handles. The test checks that the worker is live at the first Job accounting query, that explicit Job termination reaps it with the expected exit code, and that the scanner's output and exit code still reach the caller.
- This targets the residual-member branch left untested by the completed-scan accounting fixture. The first valid Job-close failure and indefinitely stalled kernel I/O remain open release gates.

## M3.3 Verify Job exit before returning a completed scan — 2026-11-28 (WINDOWS PASS)
- Local Windows focused test passed on `961a6a2` (exit 0): `M3.3 completed scan Job accounting and fail-closed check passed`. [Windows CI run 778](https://github.com/richardlou12717/MiniAV/actions/runs/46175236509) also completed successfully for that commit.
- The isolated launcher now queries Job accounting before releasing the Job handle even after the direct child and output readers complete. If members remain, request termination once and use the existing bounded wait for zero active members. Accounting, termination, wait and close errors prevent a scan result.
- Focused Windows check: `dotnet run --project .\\tests\\MiniAV.ClamAV.Regression -c Release -- --native-overlapped-launcher-test`. The extended fixture checks that a completed scan reaches accounting and that a simulated accounting failure prevents a result. It does not exercise a live residual member after a successful scan.
- The existing kernel-I/O lifetime and genuine first valid Job-handle close failure release gates remain open. The production Runner still uses the existing path.

## M3.3 Reader-scope double-fault preservation — 2026-11-28 (WINDOWS PASS)
- User-reported Windows PASS on `961ee4a` for `--native-job-close-ownership-test`. The console showed:

  ```text
  M3.2 Job-close fault stage: running
  M3.2 Job-close fault stage: ownership retained
  M3.2 Job-close failure deferred reader ownership passed
  ```

- [Windows CI run 774](https://github.com/richardlou12717/MiniAV/actions/runs/46174557228) independently completed successfully for the same commit.
- In the isolated launcher, retain the scan operation failure when Job or reader cleanup also fails. Deadline cancellation remains a timeout in the combined error; caller cancellation retains its original exception. Cleanup-only failures continue to surface independently.
- Extend the existing post-Job-close fault fixture to assert caller cancellation, the injected close diagnostic, and deferred-reader join failure together. This fixture models a fault after close and cannot qualify an actual failed first valid Job-handle close.
- Existing Windows PASS evidence carries forward for previously tested revisions. Indefinitely stalled kernel I/O remains a P0 release gate, as does unconfirmed descendant exit after an actual first valid Job-handle close failure.

## Verified acceptance carried forward
- User-reported Windows PASS: overlapped stdout/stderr launcher smoke, cancellation/timeout/overflow, descendant-retained outputs, double-fault propagation, forced deferred reader join, post-Job-close injected fault, deferred disposal observability, 80-iteration overlapped stress.
- Stress handle samples after warmup: 20=-1, 40=+4, 60=+9, 80=+8. These are reassuring diagnostics, not proof of leak-freedom.

## M3.3 isolated failure-path termination Windows PASS — 2026-10-24
User reported PASS for the full regression script and all four opt-in tests: `--native-overlapped-failure-test`, `--native-retained-writer-timeout-test`, `--native-retained-writer-overflow-test`, and `--native-adapter-compatibility-test`, after isolated launcher failure-path explicit Job termination integration. This is user-confirmed, without captured logs. Keep first real valid Job close failure descendant guarantee and permanently stalled kernel-I/O lifetime as unresolved issues. Production Runner/main unchanged; Draft PR #3 remains Draft/unmerged.

## M3.3 isolated launcher failure-path explicit Job termination — 2026-10-24 (Windows pending)
- The isolated `WindowsSuspendedLauncher` now invokes `ClamJob.TerminateMembers()` **only when a scan operation fails**, before consuming the Job owner and closing the handle. Native termination failure, Job-close failure and reader-join failure remain observable together; cleanup still proceeds. Normal successful operation is not proactively terminated.
- Requires Windows confirmation: full regression, native overlapped failure, retained-writer timeout, retained-writer overflow, and adapter compatibility. A successful `TerminateJobObject` return alone does not prove process-tree exit; the existing descendant checks are essential. Failure of the last valid Job close and unending kernel reads are not solved unconditionally.

## M3.3 explicit Job termination Windows PASS — 2026-10-24
User confirmed PASS for `--native-job-terminate-before-close-test` and subsequent full `scripts/regression-test.ps1`. The experimental TerminateJobObject primitive has now been validated against a live harmless Windows Job member with exit confirmation. No evidence yet of recovery after an actual failed initial Job CloseHandle, nor of guaranteed completion of indefinitely stalled kernel I/O; do not change default production Runner or merge Draft PR #3.

## M3.3 explicit Job termination experiment — 2026-10-24
- Implemented internal `ClamJob.TerminateMembers` as a distinct Win32 `TerminateJobObject` operation available while a valid Job handle is owned, with Win32 error propagation. Added opt-in `--native-job-terminate-before-close-test` requiring live worker termination and independent Job disposal.
- Windows run pending. This gives a potential explicit termination route before closing handles, but does **not** guarantee recovery from a failed or already-ambiguous `CloseHandle`, nor replace evidence of descendant termination under that scenario. Do not integrate it into the isolated launcher yet, change production Runner, or merge PR #3 without subsequent verification.

## M3.3 consumed-ownership Windows PASS — 2026-10-24
User reported PASS for the full regression script, `--native-job-close-error-test`, `--native-job-external-close-test`, and `--native-timeout-cleanup-double-fault-test` after launcher Job ownership was cleared before disposal. The evidence supports these four scenarios only; a genuine failure of the first valid Job close and indefinite kernel read completion remain unresolved safety boundaries. Production Runner and main remain unchanged, Draft PR #3 unmerged.

## M3.3 consumed Job ownership boundary — 2026-10-24
Review found the isolated launcher cleared its `job` field *after* calling `ClamJob.Dispose`, which could throw on a real native close failure. It now clears the field before invoking Dispose, so the outer cleanup cannot treat an already-consumed Job wrapper as still owned. Error reporting, direct-child wait/termination and deferred-reader ownership remain as before; no claim that a failed first valid Job close kills all descendants. Windows regression after this change is pending. Draft PR #3/main/production runner unchanged.

## M3.3 Windows reacceptance after raw handle cleanup change — 2026-10-21
User confirmed all three commands PASS: full `regression-test.ps1`, isolated `--native-timeout-cleanup-double-fault-test`, and `--native-adapter-compatibility-test`. These are user-reported Windows results, not independently captured console logs. Handle-close error collection is now present, but real failing native close of a valid Job/process/thread handle and permanently stuck kernel I/O still lack guaranteed recovery. Preserve these as release blockers; do not integrate default Runner or merge PR #3.

## M3.3 native raw handle-close observability change — 2026-10-21 (pending Windows validation)
The isolated launcher now inspects process/thread `CloseHandle` Boolean results and captures Win32 error immediately; errors are accumulated rather than silently ignored or prematurely preventing the remaining native close operations. `child.Dispose` exceptions are likewise recorded. This retains the original/cleanup aggregate exception behavior. No default production Runner change; run full Windows regression plus timeout double-fault and native adapter compatibility opt-in tests. Successful handle-close regressions do not certify a genuinely failing Job close of its only live handle or a forever-stalled kernel read.

## M3.3 CI verification and disposition — 2026-10-21
- GitHub Actions query for `44905ef8c358db6e2e1ca4dde2a688320476bc56` returned two Windows CI workflows **completed/success**. PR #3 remains draft, open, unmerged.
- Existing user Windows PASS for full regression and isolated real harmless ClamAV smoke remains accepted, but no post-integration WPF or CLI acceptance has been run because the default Runner was deliberately not changed.
- Remaining P0 boundaries: actual first-close failure of a live valid Job handle is not shown to kill descendants; `DeferredReaderCleanup` cannot force completion of a genuinely indefinitely stuck underlying read. Native launcher also ignores Boolean return values from `CloseHandle` on raw process/thread handles in its outer finally; these may conceal cleanup faults. Design explicit error collection and original-error preservation before production migration.
- **Decision**: remain at M3.3, no production Runner replacement, no PR ready/merge and no main changes until these boundaries are addressed and Windows reacceptance is obtained.

## M3.3 real ClamAV smoke and full regression Windows PASS — 2026-10-20
User replied PASS to the pair of requested checks: full `scripts/regression-test.ps1` and `--native-real-clam-smoke-test` with the installed `clamscan.exe`. The real test exercises a harmless text file via explicitly injected native prototype and requires NoMatch. These are user-reported results without attached logs. Neither test certifies signature database freshness, complete detection coverage or readiness to replace the production Runner. Remaining release blockers include current-head CI, real failed first Job close semantics and pathological unresolved I/O.

## M3.3 isolated real ClamAV smoke fixture (Windows pending)
- Added explicit `--native-real-clam-smoke-test` with an existing absolute `clamscan.exe` path and optional database directory. It injects the internal `NativeClamProcessRunnerPrototype` into `ClamAvScanEngine`, creates a harmless temporary text fixture and requires `ScanStatus.NoMatch`. Thus it covers real argv generation, native suspended/Job-before-resume overlapped child launch, output parsing and exit behavior without changing the production Runner.
- A PASS is evidence only for the scanned harmless file with the installed database, not signature freshness or comprehensive coverage. Unexpected engine output, stderr, errors and cleanup failure must fail rather than be reported clean.
- New full regression and real native smoke Windows results are pending. No production migration, main merge or PR state change.

## M3.3 native compatibility Windows PASS — 2026-10-20
User reports PASS for the opt-in `--native-adapter-compatibility-test` on Windows. The test covers harmless native exit codes 0/1/2 and stdout/stderr, output overflow exception mapping, execution deadline and caller cancellation with explicitly selected overlapped output pipes. Full regression after this change and real clamscan.exe integration are not yet confirmed. Production `ClamProcessRunner`, main and Draft PR #3 remain unchanged.

## M3.3 isolated native adapter compatibility (2026-10-20; Windows pending)
- Added an internal, non-production `NativeClamProcessRunnerPrototype` implementing `IClamProcessRunner`. Explicitly opts in to overlapped output pipes, returns the production `ProcessExecution` shape, and translates only the known native output-cap `InvalidDataException` to `ProcessOutputLimitException`; unrelated native errors and double faults are not rewritten.
- Added `--native-adapter-compatibility-test` to validate exit 0/1/2 with stdout/stderr, overflow translation, timeout and caller cancellation against a harmless native PowerShell child. **Windows result pending.** This does not replace default `ClamProcessRunner`, authorize production integration, validate real ClamAV output, or close outstanding I/O/kernel failure risks.
- Production limits mirrored: max 32,768 output characters per stream, 2 GiB memory. Explicit API/launch compatibility and end-to-end smoke remain later gates.

## M3.3 retained-descendant overflow Windows PASS — 2026-10-20
User reported PASS for `--native-retained-writer-overflow-test`. With prior cancellation and timeout acceptance, the three targeted failure modes now have Windows-tested isolated launcher/Job/overlapped-reader cleanup scenarios involving a descendant. The overflow fixture does not require direct parent exit before overflow, and none of these tests establishes all possible kernel-I/O failure or native Job close scenarios. Remaining blockers are explicit adapter error translation, forcing overlapped pipe use on eventual production integration, native close failure boundaries, and fresh end-to-end/CI verification.

## M3.3 retained-descendant timeout Windows PASS — 2026-10-20
User ran `--native-retained-writer-timeout-test` and reported `M3.3 retained-writer descendant timeout and paired reader cleanup passed`. This validates one real suspended native launcher deadline scenario where parent exits while descendant retains output writers and both readers remain pending; Job cleanup terminates the marked descendant and readers finish. The complementary `--native-retained-writer-overflow-test` is committed but has not yet been run on Windows.

## M3.3 retained-descendant overflow fixture (Windows pending)
Added `--native-retained-writer-overflow-test`: real suspended native launcher, Job descendant marker before both-stream flood, expected native `InvalidDataException` overflow, both reader tasks terminal and no living marked descendant after launcher returns. A separate timeout fixture also remains pending Windows validation. This overflow fixture does not assert direct parent exit with pending readers, and does not prove handling of genuinely failed first close of a valid Job. No production integration.

## M3.3 retained-descendant deadline fixture (pending Windows)
Added isolated `--native-retained-writer-timeout-test`. Parent exits while the two real overlapped output reads remain pending due to a spawned descendant; the native timeout must close Job, stop descendant, and observe both readers terminal. This is the distinct deadline version of the previously accepted cancellation fixture. The test is unverified on Windows; it does not show cleanup guarantees after actual first-close failure of a valid Job handle. Production Runner and main unchanged.

## M3.3 paired real blocked-reader Windows PASS — 2026-10-20
User reported PASS for `--native-blocked-read-paired-test`. Shared deferred ownership remained until both actual overlapped pipe reads were terminal. This establishes the bounded test conditions, not universal kernel I/O quiescence or suspended-child descendant guarantees.

## M3.3 paired stdout/stderr pending-read ownership (pending Windows)
New opt-in `--native-blocked-read-paired-test` creates two real overlapped output pipes and deferred-joins their pending reads under one owner. Closing stdout's writer must not dispose resources while stderr remains pending; closing stderr's writer permits terminal completion and disposal. This test is pending Windows acceptance and does not establish an unconditional kernel-I/O cancellation guarantee.

## M3.3 deferred-owner Windows acceptance (2026-10-20)
User reported PASS for both `--native-blocked-read-deferred-test` and `--native-blocked-read-deferred-cancel-test`. Tested actual overlapped read pending while owner defers cleanup, then EOF after writer close or cancellation while writer stays connected, followed by cleanup completion. This narrows (but does not eliminate) the kernel I/O lifetime blocker. No evidence yet for permanently stuck reads or complete native-launcher/descendant behavior.

## M3.3 deferred cancel complement — 2026-10-20
Added `--native-blocked-read-deferred-cancel-test`: pending actual overlapped read, deferred owner after join timeout, cancellation with writer still connected, terminal read verification and observable ownership disposal. This complements the deferred EOF case. Both new deferred-owner fixtures are awaiting user Windows results. Neither proves resolution of permanently non-terminating kernel I/O. Native launcher production switch remains blocked.

## M3.3 real I/O Windows acceptance and follow-up (2026-10-20)
- User reported PASS for `--native-blocked-read-test`, verifying cancellation of actual pending named-pipe reads and EOF after writer close.
- New pending Windows fixture `--native-blocked-read-deferred-test` connects an actual pending read to `DeferredReaderCleanup`, verifies ownership is not released during a bounded join timeout, then releases the writer and asserts observable deferred cleanup completion. It is a controlled EOF test, not proof of shutdown under permanently stuck I/O.
- No production runner or main change; Draft PR #3 remains Draft.

## M3.3 real blocked-read experiment (2026-10-20; Windows pending)
An opt-in `--native-blocked-read-test` now creates a real overlapped named-pipe server and a connected idle writer, verifies the first read stays pending, cancels it and demands `OperationCanceledException`; then verifies a second pending read yields zero-length EOF after writer close. Bounded watchdogs reject a stuck read rather than call it quiescent. This is a focused I/O primitive test, not proof that the entire native launcher handles permanently stuck I/O. Production `ClamProcessRunner` remains unchanged.

## M3.3 Windows live-Job acceptance — 2026-10-20
User reports PASS for `--native-job-external-close-test`. This establishes the fixture's successful close of the last Job handle, observed child termination and correct stale-handle error reporting on subsequent wrapper Dispose. It **does not** show that descendants terminate if the *initial* valid close itself fails. That safety property is still not validated. Keep native production integration gated.

## M3.3 follow-up live Job test (pending Windows execution)
- Full `scripts/regression-test.ps1` PASS reported by user (no detailed log provided), after focused `--native-job-close-error-test` PASS.
- Added optional `--native-job-external-close-test` with a harmless live Job member. Intentionally close its Job handle **successfully** via a test-only helper, then require wrapper Dispose to report the resulting stale-handle `ERROR_INVALID_HANDLE` and assert worker exit. Verify exactly-once wrapper ownership.
- This does not model a failing CloseHandle on an otherwise-valid last live Job handle: descendant fate on that event remains unproven. Do not weaken the distinction or merge PR.
- Windows run still pending.

## M3.3 focused Windows acceptance (2026-10-20)
User reported PASS after switching the invalid-handle close fixture away from Windows' `-1` pseudo-handle to `0x12345`. This confirms the focused `--native-job-close-error-test` path (real Win32 error reporting and inert second Dispose) on the user's Windows system. Full regression PASS was not separately identified. Live Job-descendant behavior when the native close fails remains unverified and release-blocking.

## M3.3 Windows fixture correction (2026-10-20)
The first Windows run of `--native-job-close-error-test` failed because the fixture used `-1`, which is the current-process pseudo-handle on Windows, not a reliable failing `CloseHandle` input. Changed to a deliberately unaligned non-pseudo value `0x12345` (commit `4e497d8`). User rerun pending; do not claim CloseHandle error-path PASS.

## M3.3 Job close work (2026-10-20, awaiting Windows acceptance)
- `ClamJob.Dispose` now checks the Boolean result of native `CloseHandle` and throws a `Win32Exception` with the captured error; ownership is atomically consumed before attempting close, so failed-close state is not retried or mistaken for success. The design cannot reliably recover an ambiguously closed native handle.
- `ClamJob.Attach` now preserves both original attach/configuration error and any close error in an `AggregateException`.
- Isolated `WindowsSuspendedLauncher` outer cleanup now continues to wait for or terminate the **direct child** after a Job close exception and preserves multiple cleanup faults. This does not establish descendant termination on failed Job close.
- Added opt-in `--native-job-close-error-test`: `ClamJob.FromInvalidHandleForTest` uses a nonzero invalid handle to trigger genuine Win32 `CloseHandle` failure (expected `ERROR_INVALID_HANDLE=6`); second Dispose is inert. No child is attached during this negative-path test. Existing ordinary Job test covers successful Job-close child termination. **No Windows PASS yet.**
- Changes committed on feature branch; production runner and main untouched. Build/CI and native test results pending. Run focused test and full regression before any further integration.

## Release-blocking findings

### P0. Native Job close failure observability — implementation committed; Windows test pending
Previously, `ClamJob.Dispose` exchanged its handle to zero and invoked Win32 `CloseHandle` without inspecting the Boolean result. This makes the assertion “Job close succeeded/terminated descendants” incomplete for native-error scenarios. Design a close method that captures `GetLastWin32Error`, propagates failure without attempting a dangerous second close of an ambiguous handle, and demonstrates child termination/cleanup guarantees under faults. Avoid treating a synthetic post-close exception as a real failing Win32 close.

### P0. Reader quiescence if underlying kernel I/O never completes
`DeferredReaderCleanup` preserves dependent streams until reader tasks reach terminal state, and returns failure on a bounded join. It does not force a permanently stuck kernel read to complete: resources can remain retained indefinitely. Clarify guarantees for overlapped cancellation and teardown, and inject a genuine retained-writer/blocked-read failure separate from a test-only completion gate.

### P1. Timeout fault aggregation — RESOLVED; Windows PASS 2026-10-20
`WindowsSuspendedLauncher` converts timeout cancellation to `TimeoutException` in a dedicated catch preceding `catch(Exception)`. The dedicated timeout catch now captures the timeout into `originalFailure` rather than throwing immediately. Added `--native-timeout-cleanup-double-fault-test` that asserts timeout and cleanup failure remain present; user reported Windows PASS on 2026-10-20. The test injects a post-confirmed-cleanup fault, not a real failed native CloseHandle.

### P1. Output-limit exception compatibility
`WindowsSuspendedLauncher.ReadBoundedAsync` uses `InvalidDataException` for overflow, while production `ClamProcessRunner` uses `ProcessOutputLimitException` and `ClamAvScanEngine` translates it to ScanStatus.Error. Introduce an explicit error taxonomy/translation at the future adapter boundary; do not change production handling before verified compatibility tests.

### P1. Force overlapped I/O in eventual production path
The isolated native launcher defaults to synchronous anonymous `CreatePipe` mode unless `useOverlappedOutputPipes=true`. Production integration must not accidentally select this older path. Review pipe creation, explicit inherited handles, parent stream ownership, named-pipe access control and connect behavior before switch.

### P1. Existing production launch-start race remains
`ClamProcessRunner` calls `Process.Start` before `ClamJob.Attach`. It is deliberately preserved until native integration is proven, but is the principal security reason for this milestone. Avoid claiming the shipping scanner has Job-before-resume semantics.

### P2. Diagnostics, CI, end-to-end acceptance
Deferred disposal results are inspectable via `CleanupCompletion` and traced, but no durable production diagnostic contract is implemented. Review run status for the current head rather than inferring from earlier runs; current lookup for commit `369dbaf` returned Windows CI `in_progress`, not a PASS. Require fresh Windows CI, full Core and ClamAV regression suites, real harmless ClamAV smoke with correct argv/exit/status behavior, and WPF cancellation/restart/close before considering PR ready.

## Ordered next work
1. **Complete:** targeted timeout + cleanup-double-fault regression, original timeout preservation, user-reported Windows PASS.
2. Design/test observable `ClamJob` handle-close behavior, including live descendant verification, without swallowing native errors.
3. Define native-launch adapter error translations; test exit codes 0/1/2, stdout/stderr, overflow and timeout semantics.
4. Validate genuine blocked overlapped I/O teardown; investigate all unresolved owner lifetimes.
5. Confirm latest GitHub Actions result, rerun Windows suite and real ClamAV harmless sample smoke.
6. Only then propose isolated production integration on feature branch; no merge without user's permission.

**Explicitly excluded:** production `ClamProcessRunner` replacement, PR #3 ready-for-review transition, or merge to `main` at this stage.
