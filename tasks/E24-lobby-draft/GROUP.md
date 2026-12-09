---
id: E24
title: "Netplay lobby: captains draft the players into the teams' positions"
depends: E5, E20
---

# E24. Netplay lobby: captains draft the players into the teams' positions

Developer, 2026-12-09 (replaces "players take human numbers 1-12" of the Room phase, docs/NETPLAY.md §5):
- The lobby's common list of players is in the middle; on one side the positions of one team, on the other side the
  positions of the other team.
- First stage: the first two players of the lobby become the captains. A captain can hand the captaincy over: cursor on a
  player's name, A, then a confirmation.
- Then the captains take turns picking from the common list: cursor on a name, A (the name changes state), cursor on a
  position of the own team, A: the player moves to that position (the state goes back to normal). This goes on until the
  common list is empty or every position of both teams is filled.
- After that a captain may rearrange the own team, choosing players with the cursor in the same way. Players can be
  returned to the common list.
- When the line-up is formed, the captain moves the cursor to the ready item and confirms the line-up.
- With both captains' agreement all line-ups can be reset to the start through a separate item.

## Working assumptions (the design leaf E24.a writes them into NETPLAY.md; the developer may correct them)
- **Positions:** the six positions of `TeamLineup` per side (0-4 and the goalkeeper 5), so up to 6 vs 6 humans. A position
  left empty is played by the AI. A player placed at position p of side t is the controller of that position; the human
  numbers stay dense per team (as `MatchConfig` expects) and follow from the placement order.
- **Captains:** in join order; a captain starts at position 0 of the own side. With one player only, side 1 has no
  captain (the AI side). A handover to a player in the common list swaps them: the new captain takes the old one's
  position, the old one goes to the list. A captain who leaves is replaced by the next player in join order of the own
  team, else of the common list.
- **Turns:** side 0's captain picks first; one placement from the list ends the turn. Moves inside the own team are
  allowed at any time and do not use a turn. When one team is full the other captain picks the rest.
- **Return gives a pick** (developer, 2026-12-09): returning a player from the own team to the common list gives that
  captain one extra pick from the list (kept as a count of owed picks, used before the normal alternation goes on).
- **Selection** ("the name changes state") is shown to everyone (the server keeps each captain's selected player), so
  the other captain and the players see who is being moved.
- **Ready:** each captain's "Ready" item; allowed when the common list is empty or the own team is full; any later change
  of that team clears it. Both ready: Room → Team select (then E20.l). Players left in the list when both teams are full
  watch the match (spectators).
- **Reset:** a captain chooses "Reset", the other captain sees a Yes / No question; Yes returns everybody except the
  captains to the common list (captains stay, turns start again with side 0); No or a change cancels the request.
- A player who joins during the draft is added to the end of the list; a player who leaves frees the position (AI).
- The host's settings (match settings, weather) stay in the Room as now; the host does not draft unless captain.
- Protocol 3: new LobbyRequest actions and LobbyState fields; the old "take human number" actions go away.

## Leaves
- E24.a design: NETPLAY.md §5 rewritten (rules above, messages, protocol 3), the developer's corrections applied.
- E24.b Game.Net: `Lobby` draft rules and the protocol 3 messages, ServerCore, tests.
- E24.c client: the draft screen in the game's style (list, two columns, cursor, confirmations, Ready, Reset).
- E24.d netplay smoke: bots go through captaincy handover, picks, a swap, a return, a reset, both ready.

Order: after the netplay kits (E20.l-n), before E22.l (which keeps the other net screens' style).
