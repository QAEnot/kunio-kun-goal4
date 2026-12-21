# E38.a Match simulation rate

## Result
- [x] General settings (RU/EN) store `gameplay/simulation_fps`. A new local match or career field reads the choice. An existing held match retains its rules.
- [x] The host initializes the room and can change the rate in Room settings. A dedicated server also accepts `--simulation-fps` or `simulation-fps` in server.conf, plus `simulationFps` in the admin API and panel.
- [x] Core, netplay, client and server tests cover the choice. The classic golden match still hashes to 0xA5F09BEA7FFD1D24 after 6000 steps.

## Evidence and decisions
The developer explicitly chose 1.5× and 3× game speed including timers. ClassicMatchStep.FieldSetup (07:CF93) sets $05E6 to 3. At the end of 07:C478 the port waits that number of NES frames. For the faster field modes ClassicMatchStep uses 2 or 1 instead. Each logic step still runs every player and ball handler, AI, input poll and clock tick. The simulation also keeps the three NMI weather updates per field step. The APU and output clock keep the original real-time cadence. The menus, raw developer ROM and capture entry points stay at their existing rates.

MatchRate, MatchConfig v5 and MatchRules supply the rate. SimulationVersion and Hello.CurrentProtocol are 10. Clients and servers must be updated together. MatchClient rescales the RTT-based lead at Start using the room rate. The grace period remains three NTSC frames. The config byte fixture, wire lengths and version tests were revised for the new protocol.

## Verification
- 56 Core tests (SimulationRate, SimulationVersion, MatchConfig, MatchStarter), 178 Net tests and 9 Server tests passed. The new clock test compares all 13 objects' position and velocity columns against 20 Hz at equal step counts during play. Network tests cover Start, 12 humans, lead and snapshot restore for all three settings.
- Godot checked the settings round trip and invalid rate fallback, actual queued field frames of 3/2/1, the room config and the complete offline flow. Menu screenshots checked locally. The default loopback run agreed on 93 state hashes through the half break.
- With KUNIO_SMOKE_MATCH_FPS=60 the network smoke selected 60 in the room UI. The host and peers agreed on 183 hashes through the break (present 3679, 3674 shown frames, 197 rollbacks, 50 holds, no audio differences). The 30 FPS mode was covered in the automated step and snapshot tests.

## Limits
These are nominal rates tied to the 60.0988 Hz clock. Extra screen-load waits and stalls can change wall time. No WAN performance measurement. The speed options are deliberate extensions with no new ROM hypotheses.
