# E10.g GitHub README

- [x] The README distinguishes native Windows clients from Windows and Linux servers, and the links and launch paths resolve.
- Confirmed the repository default branch is phase-0-foundation and its root README matches the old local version at 019cfdc.
- Replaced the obsolete platform and milestone claims in README.md with a Russian quick start, a short English quick start, current multiplayer, server, editor, referee and development links. The download link follows the latest stable release.
- Checked all 18 local link targets with case-sensitive tracked paths. The GitHub release URL returned HTTP 200 after following the redirect to v0.5.1 and the API listed the uploaded ZIP.
- Checked the Windows x64 game and editor, Windows and Linux x64 server manifests, executable paths, startup scripts, key file and default port against kunio-20261219-019cfdc.zip. Both git diff --check and python scripts/tasks.py --check passed.
- Documentation only. No gameplay changes, new assumptions, binaries or release changes. Keep the platform statement in sync with future export targets.
