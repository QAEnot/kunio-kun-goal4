# E3.3.c ? match reset and initial rain

Implemented `ClassicStartReset.Initialize` and a full-call ROM differential test.
Evidence: original 05:BB47..BB79. Reset clears $05F1, $052E/$052F, $0559 and $052A/$052B. Mode high nibble zero or bit 7 calls the environment selector; the other seven high-nibble families preserve environment and its scratch bytes. All paths draw fresh RNG for the sign-dependent BB7A index and write $0603. Table data remains runtime ROM input.

Validation: Release startup tests passed 5/5. New reset test accepts 24,576 initial calls plus 1,280 repeated calls (25,856 total), zero rejected, checking all non-stack RAM and scratch. Covers every mode byte, seeded arbitrary RAM/registers/flags, rain inputs 0..4, opponent bytes and zero RNG seeds. Initial calls: 13,824 regenerate environment, 10,752 preserve it. Preservation and exactly one RNG advance on the latter branch are independently asserted. Repeated calls verify the callable routine without inventing the global menu schedule. Task graph and whitespace checks passed.

No new hypotheses. This does not establish arbitrary raw rain nibbles as legal menu options or construct complete match state. Next: E3.3.d transition, E3.3.e inherited-state profile and E3.3.g terminal menu tail before E3.3.f builder.
