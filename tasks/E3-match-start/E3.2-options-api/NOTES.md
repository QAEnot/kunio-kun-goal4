# E3.2 ? validated options and guarded entry point

Added immutable ClassicMatchOptions and ClassicMatchEnvironment, plus ClassicMatch.NewMatch(rom, options). Inputs cover team IDs, packed mode/difficulty, 1..4 human pads, explicit raw RNG state and optional field/weather choices. Zero seed is preserved. Field/ground/wetness and weather bounds follow the actual menu cursor graphs at 05:94C5..951C; eight graph closures were verified by reading runtime ROM pointers, without embedding table data. Names of mode families remain raw packed encodings.

As explicitly allowed by this card, NewMatch currently throws NotSupportedException identifying E3.3.e/f. It does not claim a complete state, map an arbitrary seed to a fabricated menu history, load a snapshot or zero-fill missing inherited bytes. The builder will replace this guard only after its profile acceptance passes.

Release focused validation: 10/10 tests passed, including menu cursor-graph bounds against the ROM, invalid teams/modes/human count/weather, zero-seed preservation and explicit entry-point failures. Earlier normal-bin attempt encountered Windows DLL locks from the concurrently running regression; reran with separate artifact outputs. Task graph and whitespace checks passed.

Next: inherited-state profile, then E3.3.f wiring and E3.4 reference acceptance. This card completes the API contract, not E3 or a usable NewMatch factory.
