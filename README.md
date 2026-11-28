# MiniAV — Local, On-Demand Windows Scanner

M0, M1, and M2 are complete on `main`. This branch develops the optional M3 ClamAV adapter. See [project status](PROJECT_STATUS.md) for the handoff and current verification evidence.

MiniAV uses C# and .NET 10 on Windows x64, with CLI and WPF frontends, a separate Core, and a SHA-256 engine. The baseline demo engine uses harmless demonstration signatures. A `NO_MATCH` result does not establish that a file is safe. Keep Microsoft Defender enabled.

## Repository layout

- `src/MiniAV.Core/` contains the coordinator, scanning contracts, resource budgets, and window-close lifecycle control.
- `src/MiniAV.Engines.Hash/` contains streaming SHA-256 matching and demonstration signature support.
- `src/MiniAV.Cli/` contains the CLI.
- `src/MiniAV.Wpf/` contains the GUI, file and directory selection, counts, cancellation, and report export.
- `tests/MiniAV.Core.Regression/` contains repeatable Core regression tests.
- `scripts/regression-test.ps1` runs Windows CLI and Core tests.
- `.github/workflows/windows-ci.yml` builds the Windows CLI and WPF Release configurations and runs regressions.

## Windows quick start

Install the .NET 10 SDK and run from the repository root:

```powershell
dotnet run --project .\src\MiniAV.Cli -- --path .\tests\fixtures --db .\signatures\demo-hashes.json
dotnet run --project .\src\MiniAV.Wpf -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\regression-test.ps1
```

The CLI returns 1 for a demonstration match, 0 for no match with no errors, 3 for scan errors, exceeded limits, or engine unavailability, 2 for invalid arguments, and 130 for user cancellation. A match against the demonstration signatures does not establish malware detection.

WPF supports optional limits for file count, MiB per file, and scan duration in seconds. Leave a limit blank for unlimited scanning. Cancellation, timeouts, and exceeded limits are reported as incomplete scans. The pending UI queue and displayed log are bounded. A manual export after truncation is labeled `PARTIAL DISPLAY LOG`.

## Safety boundaries

- Scanning is read-only. It leaves scanned files in place without automatically deleting, moving, quarantining, or executing them. It installs no kernel drivers.
- By default, content and paths stay local, and scan logs are only saved on request.
- The M3 plan covers an optional local ClamAV process, safe arguments, cancellation and timeouts, and a signature update policy. See the preview below for the opt-in implementation.
- See the [architecture](docs/02_ARCHITECTURE.md), [security model](docs/03_SECURITY_MODEL.md), and [roadmap](docs/04_ROADMAP.md).

### Supervised ClamAV Worker (Windows x64 preview)

Build an opt-in preview with the .NET 10 SDK. Choose a new output directory.

```powershell
.\scripts\build-clamav-preview.ps1 -OutputDirectory .\artifacts\clamav-preview
.\artifacts\clamav-preview\MiniAV.Cli\MiniAV.Cli.exe --path .\README.md --engine clamav-preview --clamav-exe 'C:\Program Files\ClamAV\clamscan.exe'
```

The WPF package offers **ClamAV supervised Worker (preview)** in the engine selector. Keep the included `ClamAV.Worker` directory beside the app, and supply a locally installed ClamAV with current signatures. The framework-dependent package requires the .NET 10 Desktop Runtime.

The preview starts one Worker per file and accepts its bounded result only after confirmed process and Job cleanup. Unconfirmed cleanup produces an incomplete scan and disables further launches in that supervisor instance. Windows may fail to confirm teardown after an ambiguous Job-handle close or an uninterruptible kernel I/O operation. The preview does not provide a security sandbox.
