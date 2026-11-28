# Requirements v0.1

| ID | Requirement | Milestone |
|---|---|---|
| FR-01 | Scan a selected file or directory | M1 |
| FR-02 | Match streaming SHA-256 hashes against local signatures | M1 |
| FR-03 | Distinguish Matched, NoMatch, Skipped, and Error | M1 |
| FR-04 | Skip symbolic links, junctions, and other reparse points | M1 |
| FR-05 | Support cancellation, structured logs, and JSON output | M2 |
| FR-06 | Provide a Windows desktop GUI | M2 |
| FR-07 | Provide reversible quarantine and auditing after explicit user confirmation | M2 |
| FR-08 | Provide an optional ClamAV adapter | M3 |
| FR-09 | Verify signature update authenticity and support versioning and rollback | M3 |
| FR-10 | Add incremental scanning and performance improvements | M3 |

A nonmatch does not establish that a file is safe. Permission errors and inaccessible paths must not count as negative results.

Quarantine requires hash revalidation, path traversal protection, and safeguards against silently overwriting destination files.

Acceptance requires a Windows build, harmless sample tests, exit-code checks, and tests of failure paths.
