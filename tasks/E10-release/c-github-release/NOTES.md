# E10.c notes

## Files
- `scripts/Publish-Release.ps1`: the tag (annotated, on HEAD, pushed alone; the commit must already be on origin), the
  release created or updated through the GitHub REST API (title and notes from the tag's `CHANGELOG.md` section), the zip
  uploaded (an asset of the same name is replaced). Token from `git credential fill` (Git Credential Manager), never printed.
  `-Draft` for a draft visible to the owners only.
- `CHANGELOG.md`: Russian, for players and server hosts; first section `v0.1.0` (protocol 7).
- `docs/BUILD.md`: section «Публикация на GitHub».
- `godot/Scripts/Net/NoticeBanner.cs.uid`: the Godot uid of E29.i's banner (was left untracked).

## Decisions (developer, 2026-12-16)
- Releases go to GitHub Releases of QAEnot/kunio-kun-goal4 (not GitLab).
- The full archive is attached, the classic pack included. The repository is public, so the release is too.

## Tests
- The script parses (PowerShell parser, 0 errors). The real run is the v0.1.0 publish after the merge.

## Handoff
- Next release: add a `## v<x.y.z> — …` section on top of CHANGELOG.md, push, build, publish with the new tag.
