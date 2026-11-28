# MiniAV Project Charter

- Start date: 2026-10-17.
- Project owner: the user. ChatGPT acts as architect and developer in interactive sessions.
- Goal: local, on-demand file scanning and safe quarantine on Windows PCs.
- Technology: C# and .NET 10, an in-house read-only scanning framework, optional external engines, and a CLI-first approach.

## Design principles

Use least privilege, scan read-only by default, separate detection from remediation, keep actions auditable, protect privacy, and report failures accurately.

## Outside the MVP

Kernel drivers, real-time protection, cloud uploads, automatic deletion, malware repair, and replacing Microsoft Defender.
