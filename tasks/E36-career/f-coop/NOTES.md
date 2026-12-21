# E36.f — Shared squad, locker and portable saves

## Changes
- Game.Net protocol 13 adds career actions and a 20-byte Japan setup to Start. Standard games retain their existing layouts. The frozen compatibility floor remains 8.
- CareerLobby owns individual readiness, free positions, bilateral offers with a 30 s timeout, position 1 captaincy, temporary succession and return. The room host still controls the transport. The server validates edits and schedules agreed half-time exchanges through the confirmed command history.
- ClassicCareer supplies the existing gift restrictions, dialogue, phone effects, order and plan. JapanSquad and the explicit JapanCareer option in Game.Core apply the twelve conditions to Japan on both starts while retaining the network flow and human mapping. The server captures the final condition bytes and seed only for a valid result.
- CareerBook v2 uses bounded binary records. Standings are reconstructed from results and locked equipment is checked by ClassicCareer.Load. The server accepts its previous v1 checkpoint. Players automatically store a local copy per season with one rollback copy. Loading is a captain action before the first fixture in a session. The hosting process keeps the active file separately.
- The Godot pitch, team menu and local archive use the current UI kit, RU/EN strings and the existing content supplied with the game. Results use MatchReferee totals per controller across substitutions, and resolve bench names from Japan 2. See docs/NETPLAY.md §5 for controls and protocol fields.

## Evidence and checks
- Game.Net.Tests covers six seats, AI positions, invalid edits, a declined and accepted captain exchange, offer expiry, stand-in and reclaim, individual readiness, mood and equipment, a real six-pad match with a reserve and half-time exchange, and exact replay hash equality. Checkpoints tested across room hosts, with truncated input, 35 matches and long names, cup progression and legacy host behaviour.
- Game.Core.Tests covers ClassicCareer, MatchStarter, RefereeFact, ClassicTeamStats and MatchRules. Game.Content.Tests covers strings and font. Game.Server.Tests covers AdminHostTests and Referee. The task finish filters include regular lobby, server, spectator, debug, protocol and recovery regressions.
- Headless Godot with the private local pack, --smoke-netdebug --smoke-coop --smoke-seconds 10. Host and five loopback clients with 120 ms lag, 20 ms jitter and 5% simulated loss. The pilot opens the pitch, talks, gives an unlocked gift, calls and starts the fixture. The last run compared 40 hashes over 139 steps with zero resyncs. Screenshots reviewed locally under artifacts/E36.f, excluded from git.
- The first lobby run exposed a changed normal-room rejection reason. Restored the original host message. The large-record test needs a fresh published lobby snapshot after synthetic records are inserted. The client worktree requires a headless Godot import before its first smoke.

## Limits and follow-up
- A portable save is user data. It does not authenticate past scores. Statistics require the referee. Season totals group identical nicknames (20 UTF-8 bytes stored). Server or client restart resumes the last checkpoint. A running fixture still needs the live session or relay recovery.
- One active offer per team. New arrivals without a reserved controller can join the next pre-match draft. The eight latest locker entries are session history. Unfinished games, controller assignments and local UI selections are transient. Debug and smoke sessions do not write participant archives.
- Next check with six separate installations, including a relay owner change while an exchange is pending. No new ROM addresses or gameplay formulas were inferred.
