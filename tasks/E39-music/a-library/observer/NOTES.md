# E39.a.1
- [x] ClassicSoundDriver exposes a nullable request callback on ClassicApu. Entry8006 and Init80B0 set the active song at $0700. The tap runs after the driver call.
- [x] ClassicSoundDriverTests and SoundDriverTraceTests passed 2/2. No new RAM or simulation writes.
- The client checks this with an optional NSF at kickoff. See the parent notes for integration checks.
