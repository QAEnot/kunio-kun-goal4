# terminal menu display

Added ClassicStartMenuTail.Run for complete 05:90A9..90C6. Reuses cursor, blink, figure animation, sprite ordering and visibility helpers without modifying shared menu code. Includes animation and scratch writes after screen bytes change. Far 12 return and the subsequent main-loop NMI wait are explicitly outside this routine; they belong to startup profile orchestration.

Evidence: mapper-aware original ROM disassembly and complete subroutine oracle calls. Release differential test passed 12,000/12,000 generated valid calls, zero rejected, comparing all non-stack RAM and scratch (using the shared comparator including surface data in page 1). Transition covers first half, 1..4 humans, legal rosters/formations/ground/wetness and randomized remaining RAM. Display covers cursor 0..6, valid figure movement/script offsets, randomized animation timers and remaining RAM. No ROM tables or snapshots committed. Task graph and whitespace checks passed.

Next: resolve inherited-state profile E3.3.e before constructing NewMatch; combine these ports with actual menu-only snapshots for integration acceptance.
