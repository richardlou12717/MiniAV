# Engineering Guidelines

- Keep `main` buildable. Use separate branches and pull requests for feature changes.
- Scan read-only by default. Never execute scanned files or automatically delete or quarantine them.
- Enable nullable reference checks and treat compiler warnings as errors.
- Distinguish Matched, NoMatch, Skipped, Error, and EngineUnavailable.
- Protect personal file paths in logs. Keep secrets and sensitive samples out of the repository.
- Use demonstration signatures only for testing and avoid claims of real protection.
- Pass external process arguments through safe argument lists. Avoid shell command construction.
- Test directory traversal, restricted access, symbolic links, file-change races, Unicode, and cancellation.
- Record changes, test environments and results, known limitations, and next steps.
