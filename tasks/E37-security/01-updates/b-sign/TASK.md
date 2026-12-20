---
id: E37.1.b
title: Sign release manifests and verify community publisher keys
status: done
estimate: 55m
depends: E37.1.a
scope: tasks/E37-security/01-updates/b-sign/; src/Game.Update/PackageManifest.cs; src/Game.Update/PublisherTrust.cs; tests/Game.Update.Tests/PublisherTrustTests.cs; tools/Kunio.ReleaseManifest/; scripts/Build-Release.ps1; docs/UPDATES.md
owner:
assignee: codex
needs:
---

# E37.1.b Sign release manifests and verify community publisher keys

## Goal
Implement opt-in ECDSA P-256 signing and a local list of public keys.

## Context
Use the policy in E37.1.a.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `src/Game.Update/PackageManifest.cs`, `scripts/Build-Release.ps1` and `tools/Kunio.ReleaseManifest/Program.cs`.

## Steps
1. Define deterministic signed bytes and verify against local public keys.
2. Sign every selected component when building with an explicit external private key. Document safe first trust and rotation.
3. Cover unknown publishers, unsigned, modified and malformed packages.

## Do not
Keep signing keys out of releases and logs.

## Verify
```
python scripts/task.py test Game.Update.Tests "PublisherTrustTests|PackageManifestTests"
dotnet build tools/Kunio.ReleaseManifest -c Release
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [x] Trusted signed manifests verify and untrusted ones fail closed.
- [x] Record evidence, open questions and verification in `NOTES.md`.
