# E3.3.b ? initial environment

Implemented `ClassicStartEnvironment.Initialize` and its ROM differential test.
Evidence: original 05:B9C4..BA8D, read through mapper-aware `asm.py`; runtime tables remain in the privately supplied ROM.

Confirmed: opponent low nibble selects background; $054A sign selects the ground/weather team profile. BA60 reads fixed ROM $C005 literally and does not advance RNG. Ground 2 clears rain and skips the wetness RNG draw. Scratch $1C/$1D/$2C/$2D and RNG $0C/$45/$46 preserve original writes.

Validation: Release differential test passed 24,000/24,000 complete calls, zero rejected, randomized RAM/registers/flags, all 256 opponent bytes and both profile branches, including zero RNG seeds. All non-stack RAM compared (plus the existing surface-data exception in the stack page). Ground-2 normalization explicitly asserted. Task graph and whitespace checks passed.

No new hypotheses or table dumps. This is a routine-level port; weather overrides and full startup timing remain the builder/profile tasks. Next: E3.3.c, compose this routine with the original mode-dependent match reset.
