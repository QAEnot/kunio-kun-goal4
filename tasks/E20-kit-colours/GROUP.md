---
id: E20
title: Kit colours chosen for a match and seen by every player
depends: E16
---

# E20. Kit colours chosen for a match and seen by every player

Developer, 2026-12-08 (after E16): players will choose the kit colours later; for now not urgent ("положи в задачу на
потом").
- **Everyone sees the same kits (option b).** The captain's (or host's) choice is part of the match settings that the
  lobby shares, so every client draws the same colours. Kits stay presentation only: they are not in the gameplay
  hash.
- **Choice through the existing means for now:** the kit files `kits/*.json` of packs and mods
  (`docs/CONTENT_PACKS.md` §3.14, E16.a). No in-game editor yet.

What exists (E16.a-c): `Kit` with 8 roles (`SpritePalettes`), per team and keeper; the client applies the pack set's kits
(`MatchRunner`, `KunioSession.Content.Kits`); `hair` and `socks` have no renderer.

Order: a (design, splits the rest) → leaves. Developer, 2026-12-08: the offline leaves (b-d) go now; only E20.e waits for the lobby (E5.c, E5.e).
