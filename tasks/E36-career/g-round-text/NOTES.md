# E36.g Career round text

The developer approved a separate fix after the E41.k full run reported a missing career.round key. CareerState accepts -1 for league play and 0 through 3 for cup rounds. Both built-in tables already contain all four numbered titles.

LobbyScreen and DraftScreen now use the same interpolated lookup as the numbered forecast and music keys. This keeps the bare prefix out of the scan for complete literal IDs. TextTests explicitly checks career.round0 through career.round3 alongside those other families. The existing RU/EN key parity check and literal scan are unchanged.

All 245 Game.Content.Tests passed in Release with zero skips. No content or protocol change. The task finish step repeats TextTests and rebuilds the Godot client with its headless smoke test. Next, run the full project again including E41.k.
