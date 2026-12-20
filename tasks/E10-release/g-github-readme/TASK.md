---
id: E10.g
title: Update the GitHub README for the native Windows client and current releases
status: done
estimate: 15m
depends: E10.f
scope: README.md; tasks/E10-release/g-github-readme/
owner:
assignee: codex
needs:
---

# E10.g GitHub README

## Goal
Describe supported platforms clearly on the project home page and help players launch the current build.

## Context
The README still advertises a cross-platform client and describes implemented features as future work.

## Read first
- README.md, docs/BUILD.md, godot/README.md, deploy/release/README.ru.txt, CHANGELOG.md.

## Steps
1. Compare the default branch and published release with the local checkout.
2. Update the platform statement, quick start, feature list and developer links.
3. Verify paths against the release archive and check links.

## Do not
- Do not change any program, package, tag or release.

## Verify
- `python scripts/tasks.py --check` and `git diff --check`.
- Check Markdown link targets, the release link, server scripts and executable names against the v0.5.1 archive.

## Done when
- [x] The README distinguishes native Windows clients from Windows and Linux servers, and the links and launch paths resolve.
