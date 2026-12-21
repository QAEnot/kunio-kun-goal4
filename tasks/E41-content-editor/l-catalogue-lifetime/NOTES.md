# E41.l Workshop exit

The first E41.k export loaded the stadium editor normally. Its verbose process output on exit without opening the object library showed 172 ObjectDB instances, including two OptionButtons and their menus. An otherwise equivalent run of v0.7.0 had no such messages. The log passed via --log-file did not capture shutdown diagnostics.

StadiumEditor.Presets now builds both OptionButtons, the Mine and Pause controls and the page label in BuildPresets, so they are created only when the catalogue window can own them.

Headless source runs passed with and without opening the catalogue. The opened path searched for a flag and placed it. The separate Windows export under artifacts/E41l/kunio-editor loaded the stadium editor, exited cleanly and passed the catalogue and NSF smoke. Captured stdout and stderr showed no leaked instances, errors or exceptions. No gameplay or file format changes.
