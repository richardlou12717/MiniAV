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

For an extracted ZIP, see [Use the combined Windows x64 package](#use-the-combined-windows-x64-package).

## Run locally (Windows)

Install the .NET 10 SDK and run these commands from the repository root:

```powershell
dotnet run --project .\src\MiniAV.Cli -- --path .\tests\fixtures --db .\signatures\demo-hashes.json
dotnet run --project .\src\MiniAV.Wpf -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\regression-test.ps1
```

CLI exit codes: `0` = no match and no reported error; `1` = signature match; `2` = invalid arguments; `3` = scan error, limit, or unavailable engine; `130` = user cancellation. A zero exit code is **not** proof that scanned files are harmless.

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

## Use the combined Windows x64 package

Install the **.NET 10 Desktop Runtime (x64)**, then extract the ZIP to a folder you can write to. Keep each app's files together, including the `ClamAV.Worker` folder beside its executable. The .NET SDK is only needed to build from source.

ClamAV is optional. To use it, install ClamAV separately and keep its signature database current. You can use the demo and custom signature modes without installing ClamAV.

### Scan with the desktop app

1. Run `MiniAV.Wpf\MiniAV.Wpf.exe`. Choose a file or folder under **File or directory**.
2. Select one **Detection engine**:

   | Engine | What to configure |
   |---|---|
   | **Demo SHA-256 Hash (default)** | Use the bundled JSON database to try the interface with demonstration signatures. |
   | **Custom signatures** | Choose a custom JSON database or keep the default in Local AppData. Open **Manage rules** to add or import rules. |
   | **ClamAV (optional; locally installed)** | Enter the absolute path to `clamscan.exe`. Enter a signature directory if you want to override ClamAV's default. |
   | **ClamAV supervised Worker (preview)** | Use the same ClamAV paths. The app launches a bundled Worker for each file and checks its cleanup before reporting the result. |

3. Set optional limits for file count, file size or scan duration, then select **Start scan**. Use **Cancel** to stop a scan or **Save log** to export the displayed results.

On a standard local installation, the ClamAV paths can be `C:\Program Files\ClamAV\clamscan.exe` and `C:\Program Files\ClamAV\database`. Use your actual paths if they differ.

### Add a custom rule

In **Manage rules**, select **New rule**, give it a unique ID and name, and choose a rule type:

- **SHA-256** matches the complete contents of one file. Use `(Get-FileHash -LiteralPath 'C:\path\to\file' -Algorithm SHA256).Hash` to calculate its digest.
- **Byte pattern** matches a sequence of bytes, such as `4D 69 ?? 69`. Use `??` for a full-byte wildcard. Leave the offset blank to match anywhere, or enter a zero-based decimal offset.

Select **Add rule**, close the manager, and scan the target. Only enabled rules participate. To back up your rules, reopen the manager and choose **Export** with a new filename. **Import** merges rules and rejects the entire batch if a rule is invalid or conflicts with an existing one.

### Try the packaged CLI in PowerShell

Open PowerShell in the extracted package folder. This example creates a temporary harmless file and scans it with both rule types in succession:

```powershell
$cli = '.\MiniAV.Cli\MiniAV.Cli.exe'
$example = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ('miniav-example-' + [guid]::NewGuid()))
$target = Join-Path $example.FullName 'sample.txt'
$db = Join-Path $example.FullName 'custom-rules.json'
Set-Content -LiteralPath $target -Value 'MiniAV harmless example' -Encoding ASCII
$digest = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash

& $cli --custom-add $db sha-demo $digest 'Harmless SHA-256 example'
& $cli --path $target --custom-db $db
& $cli --custom-disable $db sha-demo
& $cli --custom-add-pattern $db byte-demo '4D 69 ?? 69' 0 'Harmless byte example'
& $cli --path $target --custom-db $db
```

The first scan reports `sha-demo`; the second reports `byte-demo`. Both return exit code `1` for a match.

To scan the same example with supervised ClamAV, select it explicitly:

```powershell
& $cli --path $target --engine clamav-preview `
  --clamav-exe 'C:\Program Files\ClamAV\clamscan.exe' `
  --clamav-db 'C:\Program Files\ClamAV\database'
```

Use `--engine clamav` for the ordinary ClamAV adapter. A scan uses one engine at a time.

### Interpret scan results

- **Custom Signature Match** identifies a rule that matched. A rule can match a harmless file. MiniAV reports the result without taking action on the file.
- **NO_MATCH** means the selected engine reported no match. It does not establish that the file is safe.
- **Error**, **Skipped**, and **Cancelled** identify files or scans that need separate attention. With enabled byte patterns, files over 32 MiB or scans that exhaust the matching budget are reported as incomplete.
- The supervised ClamAV preview reports an incomplete scan and stops further launches in that supervisor instance if it cannot confirm cleanup. Windows may be unable to confirm cleanup after an ambiguous Job-handle close or uninterruptible kernel I/O.

### Build the combined package from source

With the .NET 10 SDK, run this from the repository root. Choose an output folder that does not already exist.

```powershell
.\scripts\build-clamav-preview.ps1 -OutputDirectory .\artifacts\combined-preview
```
