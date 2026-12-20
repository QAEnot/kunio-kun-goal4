---
id: E37.f
title: Summarise security evidence and outstanding release risks
status: done
estimate: 40m
depends: E37.1, E37.2, E37.b, E37.c, E37.c.1, E37.d, E37.e, E37.e.1, E37.f.1
scope: tasks/E37-security/f-review/; docs/SECURITY.md
owner:
assignee: codex
needs:
---

# E37.f Summarise security evidence and outstanding release risks

## Goal
Publish a concise player and operator guide and record remaining risks for the next public release.

## Context
Use the actual merged changes and their tests. Check any additional work identified by the resource review before drawing conclusions.

## Read first
- `tasks/E37-security/CONTEXT.md` and the parent `GROUP.md`.
- All `tasks/E37-security/` task notes and follow-ups, `docs/ADMIN.md`, `docs/UPDATES.md` §8, `docs/NETPLAY.md` and `docs/MEDNAFEN.ru.md`.

## Steps
1. Check each agreed change against its implementation and test results. Include the IDs and outcomes of new leaves in both design groups. Record which platform and transport combinations were exercised.
2. Describe IP visibility, update provenance, admin access, host identity and profile storage for players and operators. Include safe handling of unverified builds and guidance for keeping secrets out of public reports.
3. In NOTES list unresolved items with priority, owner and a recommendation for the developer. Separate legacy behaviour and unverified assumptions from shipped protections.

## Do not
Do not publish secrets, claim a full audit or approve a release on behalf of the developer.

## Verify
```
python scripts/tasks.py --check
python scripts/task.py test Game.Net.Tests "PlayerPrivacyTests|ResourceLimitTests|HandshakeTests|NetConfigsTests"
python scripts/task.py test Game.Update.Tests "PackageManifestTests|PackageDownloaderTests"
python scripts/task.py test Game.Server.Tests "AdminHostTests|AdminActionTests"
```
All commands must pass. Record the results and any skipped checks.

## Done when
- [x] The guide matches the tested build and states coverage limits.
- [x] Each priority has evidence or a tracked residual risk.
- [x] Record evidence, open questions and verification in `NOTES.md`.
