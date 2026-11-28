# Security Boundaries and Threat Model

Protected assets include user files, system stability, file-path privacy, quarantine integrity, and detection accuracy.

Untrusted inputs include file contents and attributes, reparse points, signature databases, and external engine responses.

## Main risks

1. **False positives and accidental deletion.** Start with read-only scanning. Quarantine requires user confirmation, recovery support, and auditing.
2. **Traversal loops and path escapes.** Skip reparse points, including symbolic links and junctions.
3. **Time-of-check/time-of-use races.** Files may change between scanning and remediation. Revalidate them before taking action.
4. **Parser vulnerabilities.** The initial engine uses streaming hashes and leaves sample execution and archive extraction outside its scope.
5. **Signature poisoning.** Production databases require known sources, authenticity checks, version tracking, and rollback.
6. **Privacy.** Keep content and file paths local by default.
7. **Incomplete scans.** Report Error and Skipped separately from NoMatch.
8. **Engine failure.** Report EngineUnavailable explicitly.
9. **Microsoft Defender coexistence.** Keep system protection enabled.

Production malware detection, quarantine, automatic updates, and installer signing are release prerequisites for a production antivirus product.
