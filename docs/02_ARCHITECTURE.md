# MiniAV Technical Architecture

```text
CLI (M1) / WPF (M2)
       |
 ScanCoordinator
       |
   IScanEngine
   /        \
HashEngine   ClamAV Adapter (M3, optional)
   |
SignatureStore
       |
Results / Logs
       |
QuarantineService (M2, explicit action only)
```

## Proposed contracts

- `ScanRequest`: targetPath, engines, limits, cancellation.
- `EngineResult`: findings, error, unavailable, metrics.
- `ScanOutcome`: totals, findings, errors, skipped, duration, signature version.
- `IScanEngine.ScanFileAsync(file, cancellationToken)`.
- `IQuarantineService`: separate from scanning engines and invoked only with explicit authorization.

At the initial design stage, the CLI was a prototype and the modules had yet to be separated. External engines should run in separate local processes, with Microsoft Defender left enabled. ClamAV licensing and update mechanisms require review.
