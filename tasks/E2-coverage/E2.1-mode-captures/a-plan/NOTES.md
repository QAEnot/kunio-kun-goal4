# E2.1.a ? mode captures

Implemented Invoke-B6ModeCapture.ps1 and b6_prepare.lua/b6_capture.lua.
Six headless recordings completed in pinned Mesen 2.1.1, verified ROM SHA-256; every metadata stop reason is frame_window_limit. Captures remain private.

These are RAM-configured experiments, not proof of menu reachability. Power-on A/Start navigation saves before initial 05:BB47; weather is set at BB66 before rain initialization, teams reapplied at BB84 after team menus and before derived field/team stats. Also explicitly force $05CC=0, formations $0530/31=0 and roster $0532..3D=0,0,1,1,2,2,3,3,4,4,5,5. All interventions precede recording.

| Scenario | Mode decimal | Teams decimal | Start frame |
| --- | --- | --- | --- |
| coop-rain | 129 | 9/142 | 910 |
| cpu-dry | 129 | 0/139 | 916 |
| family00-ground2 | 1 | 5/134 | 1075 |
| family10-wind | 17 | 3/132 | 1036 |
| series-rain | 33 | 1/130 | 1009 |
| versus-wet | 65 | 13/7 | 1030 |

cpu-dry records 32 frames; other cases 16. Recorder starts after C478 callback: initial partial step must be discarded by replay. Each configuration is checked against observed mode, player count, weather, ground and team IDs. No ROM writes.

Verification: all six real headless capture runs exited 0, identity/option checks passed, complete metadata present. Replay is E2.1.b; short windows do not establish full-match coverage or all weather effects occurring. Next: replay and record first unsupported paths.
