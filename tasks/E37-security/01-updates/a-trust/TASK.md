---
id: E37.1.a
title: Define publisher trust and plan signing and verification
status: todo
estimate: 50m
depends: E37.a
scope: tasks/E37-security/01-updates/
owner:
assignee: claude
needs:
---

# E37.1.a Define publisher trust and plan signing and verification

## Goal
Produce a decision table and implementation cards covering who may publish a build and when it may run.

## Context
E30 deferred signing. A user may accept an update from a direct server. Server-provided hashes verify consistency with the offer. Publisher identity needs an independent source of trust.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- `docs/UPDATES.md` §§3, 7–8 and `tasks/E30-updates-spectators/GROUP.md`.
- `src/Game.Update/PackageManifest.cs`, `PackageDownloader.cs`, `UpdateInstaller.cs` and `godot/Scripts/Net/UpdateFlow.cs`.
- `scripts/Build-Release.ps1` and `tools/Kunio.ReleaseManifest/`.

## Steps
1. Map offer, consent, staging, local reuse, install and launch. Include old versions, the updater, editor and server packages.
2. Compare community publisher keys and explicit trust for forks. Cover first trust, key rotation, revocation, unverified builds and migration of installed versions. Identify which choices need the developer.
3. Create E37.1.b onward using `tasks/TEMPLATE.md`. Separate immediate user guidance from signing at release, verification before installation and launch, and compatibility tests. Include trusted, unknown, unsigned and changed fixtures with expected outcomes.
4. Make any decision card a dependency of affected implementation leaves. Verify the review waits for the entire E37.1 group.

## Do not
Do not choose a mandatory publisher, generate production keys or change the release workflow in this survey.

## Verify
```
python scripts/task.py test Game.Update.Tests "PackageManifestTests|PackageDownloaderTests"
python scripts/tasks.py --check
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [ ] Each decision has an owner and a documented default or an open question.
- [ ] The new cards cover package production, client enforcement and safe cancellation.
- [ ] Record evidence, open questions and verification in `NOTES.md`.
