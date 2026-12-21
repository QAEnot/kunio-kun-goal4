---
id: E41.i
title: Stabilize Windows exports and check the workshop increment
status: done
estimate: 55m
depends: E41.h
scope: src/Game.Core/; src/Game.Net/; tests/Game.Core.Tests/; tests/Game.Net.Tests/; tests/Game.Server.Tests/; tests/Nes.Oracle.Tests/; docs/NETPLAY.md; docs/UPDATES.md; CHANGELOG.md; deploy/release/README.ru.txt; scripts/Export-Client.ps1; scripts/Build-Release.ps1; scripts/Test-ClientExport.ps1; scripts/Assert-ClientExport.ps1; docs/BUILD.md; godot/Scripts/; tests/Game.Content.Tests/; tests/Game.Presentation.Tests/; tasks/E41-content-editor/i-checkpoint/
owner:
assignee: codex
needs:
---

## Goal
Prevent a false successful Windows export. Verify the current increment and prepare a local checkpoint.
## Context
Developer explicitly requested resolution of the reported failures and latest GitHub release after the preflight. E41.h identified a false successful build after a managed compilation failure.
## Read first
scripts/Export-Client.ps1, scripts/Build-Release.ps1, docs/BUILD.md and E41.h handoff.
## Steps
1. Diagnose and resolve the reported regressions without weakening checks. Add export checks and cover failed exports.
2. Run regression checks, a full match, netplay and an animated stadium load test.
3. Prepare release version and notes. Build and verify the merged archive, publish on GitHub and check the download.
## Do not
Modify ROMs, commit assets, change rules without evidence or deploy a production server.
## Verify
- powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-ClientExport.ps1
- dotnet test Kunio.sln -c Release
- Godot smoke, flow and netplay
## Done when
- [x] Failed exports are rejected and checkpoint results are documented.
