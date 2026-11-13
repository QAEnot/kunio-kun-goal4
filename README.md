# Kunio soccer remake

Mechanically faithful PC remake (Windows, macOS, Linux) of the Japanese NES soccer
game, with 6 vs 6 online play for up to 12 people, dedicated and listen
servers. Project rules: [AGENTS.md](AGENTS.md). Plan: [docs/PORTING_PLAN.md](docs/PORTING_PLAN.md).

## Repository layout

| Path | Contents | In Git |
| --- | --- | --- |
| `AGENTS.md` | Project goals, constraints, working rules | yes |
| `Kunio.sln`, `global.json`, `Directory.Build.props` | .NET solution, SDK pin, shared build settings | yes |
| `docs/` | Project documents: [porting plan](docs/PORTING_PLAN.md), [execution plan](docs/EXECUTION_PLAN.md), [development setup](docs/DEVELOPMENT.md) | yes |
| `src/Game.Core/` | Deterministic simulation (netstandard2.1, no Unity, no floating point) | yes |
| `src/Game.Content/` | Loads the player's own ROM (`ClassicRomImage`); later content schemas and mods | yes |
| `src/Game.Net/` | Networking shared by client, host and server (empty) | yes |
| `src/Game.Server/` | Dedicated server executable (placeholder) | yes |
| `tests/Nes.Oracle/` | Test-only 6502 + MMC3 oracle that runs the original ROM | yes |
| `tests/Nes.Oracle.Tests/` | Oracle self-tests and Mesen trace replay | yes |
| `tests/Game.Core.Tests/` | Core unit tests and differential tests against the ROM | yes |
| `tests/Game.Content.Tests/` | ROM loading and PRG addressing tests | yes |
| `tests/Game.Net.Tests/` | Networking tests (none yet) | yes |
| `research/` | Reverse engineering: [log](research/RESEARCH_LOG.md), [notes](research/README.md), Python tools, Mesen script | yes |
| `scripts/` | Developer scripts (`Use-LocalDotnet.ps1`) | yes |
| `scripts/Invoke-A5Capture.ps1` | Controlled field/keeper recordings in the pinned local Mesen build | yes |
| `.github/workflows/` | CI for Windows, macOS, Linux | yes |
| `.tools/dotnet/` | Workspace-local .NET SDK | no |
| `artifacts/` | Generated test logs and reports | no |
| `research/roms/` | Private ROM image (SHA-256 checked, never modified) | no |
| `research/traces/` | Private Mesen captures and trace-derived reports | no |
| `Kunio-kun_source/` | Private third-party annotated disassembly | no |
| `Mesen2/` | Local Mesen 2 emulator binaries | no |

Private inputs are never committed or redistributed. Tests that need them
skip automatically when they are absent.

Current porting milestone: B1/B2 action transitions and normal idle/move
handlers are ROM-verified, including persistent P1 move/release/stop checks
with recorded external match context. B3 is complete: kickoff input, the
four-pad dispatcher, player handlers 09/0A, the carried ball, pass launch,
rolling with friction, contact search with owner acquisition/transfer, and
the shot (ordinary shot = super 0) are ROM-verified, and recorded passes and
shots run with P1, owner and ball state kept in Core. B4: Core owns the
logic-step schedule (main loop, kickoff wait and play sub-screens, object step);
230 recorded steps replay with Core choosing every call, while unported routines
(wind, weather contact, ball bounds, HUD, camera) still use recorded effects. Multiplayer remains open. Evidence:
[ground movement](research/notes/GROUND_MOVEMENT.md),
[ball possession and shot](research/notes/BALL_CONTACT_AND_SHOT.md),
[step schedule](research/notes/STEP_SCHEDULE.md),
[player ball actions](research/notes/PLAYER_BALL_ACTIONS.md),
[ball pass](research/notes/BALL_PASS.md),
[execution plan](docs/EXECUTION_PLAN.md).

## Quick start (Windows, PowerShell, from the repository root)

```powershell
. ./scripts/Use-LocalDotnet.ps1
dotnet build Kunio.sln -c Release
dotnet test Kunio.sln -c Release --no-build
python -m unittest discover -s research/tests -q
```

Details: [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md).

## Path conventions

- Paths in prose are written from the repository root (`research/notes/RAM_MAP.md`).
- Markdown links are relative to the file that contains them.
- Python tools run from the root as modules: `python -m research.tools.<name>`.
- The ROM is looked up at `research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes`
  or in the `KUNIO_ROM` environment variable.
