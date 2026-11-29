# MiniAV — Windows On-Demand File Scanner

MiniAV is an **open-source, experimental Windows file-scanning project** built with C# and .NET 10. Its purpose is to explore modular scanning, safe failure handling, resource limits, and repeatable testing—not to provide production antivirus protection.

**Stable `main`:** M0–M2 and M4 are available on `main`. The CLI and WPF support the demonstration database and user-managed SHA-256 and byte-pattern signatures.

**Under development:** M3, an optional out-of-process ClamAV adapter, remains in [Draft PR #3](https://github.com/richardlou12717/MiniAV/pull/3) and **has not been merged into `main`**. Its experimental native Windows launcher and cleanup work must not be confused with the default production runner. See the [development branch status](https://github.com/richardlou12717/MiniAV/blob/feature/m3-clamav-adapter/PROJECT_STATUS.md) for progress and unresolved safety constraints.

> **Security notice:** MiniAV is a prototype, not a replacement for Microsoft Defender or a production antivirus product. The scanner matches local demonstration or user-defined signatures and reports matches for review. `NO_MATCH` does not establish that a file is safe. Do not disable existing endpoint protection.

## Features on `main`

- Read-only, on-demand file and directory scanning using a modular Core / engine design.
- Streaming SHA-256 matching against a local demonstration signature database.
- Command-line interface and Windows Presentation Foundation (WPF) desktop UI.
- User cancellation; configurable file-count, per-file-size, and scan-duration limits.
- Explicit match, no-match, skipped, and error outcomes; incomplete scans are not treated as clean scans.
- Reparse-point / junction skipping and bounded UI buffering and log display.
- Windows regression tests and GitHub Actions CI for CLI/Core and WPF builds.

## Repository layout

| Path | Purpose |
|---|---|
| `src/MiniAV.Core/` | Scan coordination, contracts, limits, and lifecycle handling |
| `src/MiniAV.Engines.Hash/` | Streaming SHA-256 demonstration engine |
| `src/MiniAV.Cli/` | Command-line interface |
| `src/MiniAV.Wpf/` | Desktop interface and scan reporting |
| `tests/MiniAV.Core.Regression/` | Core regression checks |
| `scripts/regression-test.ps1` | Windows regression test runner |
| `.github/workflows/windows-ci.yml` | Automated Windows build and regression checks |

## Run locally (Windows)

Install the .NET 10 SDK and run these commands from the repository root:

```powershell
dotnet run --project .\src\MiniAV.Cli -- --path .\tests\fixtures --db .\signatures\demo-hashes.json
dotnet run --project .\src\MiniAV.Wpf -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\regression-test.ps1
```

CLI exit codes: `0` = no demonstration match and no reported error; `1` = demonstration signature match; `2` = invalid arguments; `3` = scan error, limit, or unavailable engine; `130` = user cancellation. A zero exit code is **not** proof that scanned files are harmless.

The WPF interface supports optional limits for file count, file size (MiB), and scan duration. Cancelled or limited scans are marked as incomplete. The UI keeps only a bounded log; if truncated, an exported report is labeled `PARTIAL DISPLAY LOG`, not a complete audit trail.

## Safety and project status

- Scanning is read-only: no automatic deletion, quarantine, file movement, or execution of scanned files; no kernel driver.
- No automatic file/path upload and no automatic persistent scan-log recording.
- Real malware detection coverage, signature freshness, software signing, and production-ready security assurances are **not** established.
- The experimental ClamAV integration is confined to a separate branch and remains subject to further safety validation.

For design details, see the [architecture](docs/02_ARCHITECTURE.md), [security model](docs/03_SECURITY_MODEL.md), and [roadmap](docs/04_ROADMAP.md). The [project status](PROJECT_STATUS.md) documents the stable branch.

## M4.1 Custom SHA-256 signatures

Create a separate custom database by adding a known SHA-256 digest. The first add creates the file in an existing, writable folder.

```powershell
$digest = (Get-FileHash -LiteralPath '.\my-file.txt' -Algorithm SHA256).Hash
$cli = '.\src\MiniAV.Cli'
dotnet run --project $cli -- --custom-add '.\my-signatures.json' personal-001 $digest 'My file rule'
dotnet run --project $cli -- --custom-list '.\my-signatures.json'
dotnet run --project $cli -- --path '.\my-file.txt' --custom-db '.\my-signatures.json'
dotnet run --project $cli -- --custom-disable '.\my-signatures.json' personal-001
```

Use `--custom-enable` to enable the same rule again. `--custom-add` also accepts an optional description and optional source. Keep the database separate from the demo signatures. One digest and one ID per rule are allowed, with case-insensitive duplicate checks. The store supports up to 1,000 rules and a 1 MiB JSON file. A `.lock` sidecar coordinates concurrent writes.

A **Custom Signature Match** reports that a file matches a user-entered digest. It is report-only and makes no malware determination. A scan reads a snapshot of enabled rules when it starts. Each summary includes a snapshot revision for reference.

Manage and back up the custom database:

```powershell
dotnet run --project $cli -- --custom-edit '.\my-signatures.json' personal-001 $digest 'Renamed rule'
dotnet run --project $cli -- --custom-export '.\my-signatures.json' '.\signature-backup.json'
dotnet run --project $cli -- --custom-import '.\another-signatures.json' '.\signature-backup.json'
dotnet run --project $cli -- --custom-delete '.\my-signatures.json' personal-001
```

Editing keeps the rule ID and enabled state. Omitted description and source values are preserved. Deleting a rule removes only its entry. Export writes a new file and refuses an existing destination. Import merges into the destination and rejects the whole batch if any rule is invalid or a rule ID or digest conflicts. Imported rules keep their enabled state and metadata.

### WPF

Choose **Custom signatures** under **Detection engine**, then select a database or keep the default in your Local AppData folder. **Manage rules** opens the rule list and editor. Use **New rule** to start a rule, or select an existing entry to edit, enable, disable or delete it. Import and export use the same format and validation as the CLI. Return to the main window to scan. Matches appear as **Custom Signature Match** with the rule ID.

### Windows x64 package

Build the CLI and WPF folders with the .NET 10 SDK from the repository root:

```powershell
.\scripts\build-m4-preview.ps1 -OutputDirectory .\artifacts\m4-preview
```

The framework-dependent package requires the .NET 10 Desktop Runtime. Open `MiniAV.Wpf\MiniAV.Wpf.exe`, or run `MiniAV.Cli\MiniAV.Cli.exe` with the commands above in place of `dotnet run --project $cli --`. Keep each app's files together.

## M4.2 Custom byte patterns

Choose **Byte pattern** when adding a rule in WPF. Enter 2–64 space-separated hexadecimal bytes, using `??` for a full-byte wildcard. At least two bytes must be fixed. Leave offset blank for a match anywhere or supply a zero-based decimal offset.

```powershell
dotnet run --project $cli -- --custom-add-pattern '.\my-signatures.json' pattern-001 '4D ?? 41 56' any 'My byte pattern'
dotnet run --project $cli -- --custom-edit-pattern '.\my-signatures.json' pattern-001 '4D ?? 41 56' 128 'Fixed offset'
```

A database can contain both SHA-256 and byte-pattern rules. Older SHA-256-only databases remain readable. Saving patterns uses database format 2, which requires an M4.2-compatible application. With enabled patterns, the scanner examines at most 32 MiB per file and applies a finite work budget. Reaching either limit reports an incomplete scan. There are at most 32 pattern rules per database. SHA-256 matches take precedence; otherwise the first matching pattern in database order is reported. Broad patterns can match harmless files. All matches are report-only.

## Combined Windows x64 preview

Build one package with custom signatures and both opt-in ClamAV modes. The .NET 10 SDK is required. Choose a new output directory.

```powershell
.\scripts\build-clamav-preview.ps1 -OutputDirectory .\artifacts\clamav-preview
.\artifacts\clamav-preview\MiniAV.Cli\MiniAV.Cli.exe --path .\README.md --engine clamav-preview --clamav-exe 'C:\Program Files\ClamAV\clamscan.exe'
```

The WPF engine selector offers **Custom signatures**, **ClamAV (optional; locally installed)**, and **ClamAV supervised Worker (preview)**. Demo SHA-256 remains the default. Keep the included `ClamAV.Worker` directory beside the app, and supply a locally installed ClamAV with current signatures. The framework-dependent package requires the .NET 10 Desktop Runtime.

The preview starts one Worker per file and accepts its bounded result only after confirmed process and Job cleanup. Unconfirmed cleanup produces an incomplete scan and disables further launches in that supervisor instance. Windows may fail to confirm teardown after an ambiguous Job-handle close or an uninterruptible kernel I/O operation. The preview does not provide a security sandbox.
