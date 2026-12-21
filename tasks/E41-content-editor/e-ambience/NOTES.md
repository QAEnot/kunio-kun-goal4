# E41.e Stadium sound

## Implementation and evidence

- Game.Audio/StadiumSynth synthesizes filtered stands noise, a wordless chorus, reaction envelopes and a short drum transient at 48 kHz. Rhythm, voices, levels and event priorities are new local design choices. No captured audio or game data is used. Deterministic local oscillator and noise state, independent of simulation and rollback.
- StadiumFile.Ambience stores Enabled and three percentages. The implicit setting enables animated supporter sections or drums. Other existing designs stay quiet. A disabled explicit setting persists. Soundtrack and MusicEditor control a separate Stands percentage in user://music.json. See docs/CONTENT_PACKS.md.
- StadiumSkin.Effects and Cloth report a strike on crossing a mallet contact phase including fast skipped phases. PpuFrameSource queues per-frame hits and pause state. MatchFact supplies Shot, PassShot, ShootoutKick, Contact with ThreatensGoal, Frame and Goal. A threatened contact can include a defender's intervention as well as a keeper save. One strongest cue per step. Only displayed steps feed the local sound queue.
- SoundMix mixes the supporters after either the APU or the NSF path and before master gain. MatchRunner and NetMatchRunner use local stadium settings. No new simulation state, packets, content dependencies or protocol changes.
- StadiumEditor.Sound and MenuMusic provide audition with optional NSF, event buttons and live gain adjustment. Board and crowd previews stop the audition when explicitly started. At 1024 × 720 the former tools row was too wide. Moving + Fans beside the sound shortcut and widening the inspector kept the right-hand controls inside the viewport.

## Verification

- 8 StadiumSynth tests plus NsfPlayer input validation, 30 Stadium content tests and 25 StadiumSkinTests passed. The checks include levels, silence, bounded samples, phrasing, independent channels, block sizes, drum decay and tempo, reactions, old defaults and persistence.
- Source and exported Godot smoke passed, including menu preview, undo, shot/save/post/goal priority, queued mallet strikes, pause/resume, mute, quiet replay and a supplied NSF. Separate headless 1024 × 720 test selected stadium music with sound, triggered a reaction and switched tabs to stop.
- Local Windows export under artifacts/E41e-build/kunio-editor retains the imported 845 tracks from 14 NSF files. Three-second Brazil vs Korea kickoff on Арена болельщиков logged NSF playing=True and stands=True, 138172 samples, zero audio drops, refills or underruns. The match timer logged 7 dropped steps as in E41.d.
- artifacts/E41e/sound.html includes three separately rendered channels and adjustable gain. Chrome headless checked event jumps, volume, reset, pause, seeking and end-of-stream. The 16-second stadium.wav reference uses the demo levels. Peak 0.229, RMS 0.0324. All generated content remains outside Git.

## Handoff

No human listening test through physical speakers, full manual match or live multi-client session. Future work could support user-provided short chants and per-team presets with the same independent gain controls.
