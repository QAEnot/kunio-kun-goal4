---
id: E3.3.e.2
title: Accept the inherited startup profile after the native menu ports
status: todo
estimate: 60m
depends: E3.3.e.1, E3.3.e.1.o
scope: tasks/E3-match-start/E3.3-init-port/e-inherited-profile/b-profile-acceptance/; tests/Game.Core.Tests/Start/StartProfileTests.cs
owner: 
assignee: claude
needs: rom, mesen
---

# E3.3.e.2 Accept the inherited startup profile after the native menu ports

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`research/notes/MATCH_START.md`, `research/notes/MATCH_OPTIONS.md`, `tasks/E3-match-start/GROUP.md` and the
`NOTES.md` of every finished E3 leaf you depend on. Addresses are source banks (`05:929B` = bank 05).

## Goal
A verified definition of everything the first kickoff entry inherits from power-on and the menus: each inherited non-stack RAM byte is classified as ROM-derived, explicit API input or justified interrupt-owned state, with a test that derives the profile natively and matches the menu-only references.

## Context
Depends on every native port leaf created by E3.3.e.1 (check `depends:` — a completed survey alone is not enough). The profile specifies the raw RNG seed, the power-on RAM, the menu inputs and the frame/NMI scheduling, including the title clears. E3.3.f then builds `NewMatch` on this profile.

## Read first
- `../a-native-path-survey/NOTES.md` (inventory) and the NOTES of each port leaf
- `research/notes/MATCH_START.md`; the E3.4 reference captures (`tests/Game.Core.Tests/Start/StartCaptureTests.cs`)

## Steps
1. Run the native path (power-on RAM as the survey defines it, the menu ports, the recorded menu inputs) to the first
   kickoff entry for the menu-only references: default, other teams, rain, two humans.
2. Compare with the references byte by byte; every non-interrupt byte must match, including scratch and menu animation
   bytes. Each excluded byte needs a written reason (interrupt-owned, with the routine that writes it).
3. Write `StartProfileTests.cs` with these comparisons, and document the supported modes and their limits.
4. Record unsupported seeds/routes honestly in `NOTES.md`. Update the parent acceptance handoff
   (`../NOTES.md`, section "Handoff") only when a deterministic production builder can derive the boundary from inputs.

## Do not
- No captured RAM literal in code, no production dependency on private snapshots, no invented zero fill.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~StartProfileTests" --logger "console;verbosity=detailed"
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release
python scripts/tasks.py --check
git diff --check
```

## Done when
- [ ] Every inherited non-stack byte classified; exclusions justified one by one.
- [ ] `NOTES.md`: evidence (ROM addresses, capture names), changed files, supported and unsupported paths, test
      commands with results (numbers), follow-ups.
- [ ] Private ROM, snapshots and traces stay git-ignored; nothing from them is committed.
- [ ] `status: done`, `owner:` empty, committed as `E3.3.e.2: <summary>` after the checks pass.
