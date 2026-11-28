# MiniAV — Local Windows File Scanner

**Initial status:** v0.1, a read-only CLI prototype.  
**Architecture:** local SHA-256 scanning with an optional ClamAV adapter planned for later.  
**Target platform:** Windows 11 x64 with the .NET 10 SDK.

MiniAV is a learning and engineering project for local, on-demand file scanning on personal computers. The demonstration database contains harmless signatures. Keep Microsoft Defender enabled for endpoint protection.

## Repository layout

- `docs/` contains the project charter, requirements, architecture, security model, roadmap, decisions, and engineering guidelines.
- `src/MiniAV.Cli/` contains the read-only SHA-256 scanner prototype.
- `signatures/` contains the harmless demonstration signatures used for verification.
- `tests/fixtures/` contains harmless test files.
- `scripts/` contains Windows PowerShell smoke tests.

## Quick start on Windows

Install the .NET 10 SDK and run:

```powershell
dotnet run --project .\src\MiniAV.Cli -- --path .\tests\fixtures --db .\signatures\demo-hashes.json
```

Expect `demo-sample.txt` to match `DEMO-0001` and other files to show `NO_MATCH`. These results describe matches against the demonstration database only.

Run the smoke test:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\smoke-test.ps1
```

## Safety limits

- The prototype scans read-only and leaves scanned files in place without executing, deleting, modifying, moving, or quarantining them.
- A nonmatch does not establish safety. Unreadable files are reported as Error or Skipped.
- The prototype runs without administrator privileges or kernel drivers and leaves Microsoft Defender enabled.
- Windows and .NET build and test validation was pending at the initial v0.1 stage. See the branch changelog for later verification.

Start with [the project charter](docs/00_PROJECT_CHARTER.md) and see [the roadmap](docs/04_ROADMAP.md) for planned work.
