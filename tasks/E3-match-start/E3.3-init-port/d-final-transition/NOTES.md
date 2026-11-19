# final transition

Added ClassicStartTransition.Run for the complete original 05:929B call, returning before terminal display. Composes the existing condition, field/control and team-stat ports with far-wrapper effects. Does not run kickoff setup. All mode bytes are accepted as inputs to this specific routine, not as proof that every menu route reaches it. The separate 97C3 options exit remains unsupported: it skips condition update and bit 6 can return to submenu 3 rather than kickoff.

Evidence: mapper-aware original ROM disassembly and complete subroutine oracle calls. Release differential test passed 12,000/12,000 generated valid calls, zero rejected, comparing all non-stack RAM and scratch (using the shared comparator including surface data in page 1). Transition covers first half, 1..4 humans, legal rosters/formations/ground/wetness and randomized remaining RAM. Display covers cursor 0..6, valid figure movement/script offsets, randomized animation timers and remaining RAM. No ROM tables or snapshots committed. Task graph and whitespace checks passed.

Next: resolve inherited-state profile E3.3.e before constructing NewMatch; combine these ports with actual menu-only snapshots for integration acceptance.
