---
id: E3.3.e
title: Resolve inherited startup state and seed profile
status: todo
estimate: 60m
depends:
scope: tasks/E3-match-start/E3.3-init-port/e-inherited-profile/
owner:
needs: rom
---

# E3.3.e

Read `research/notes/MATCH_START.md` and `MATCH_OPTIONS.md`, this group's GROUP.md,
root AGENTS.md and tasks/README.md before claiming. Addresses are source banks.

## Goal and acceptance

Research the bytes inherited from menus at the first kickoff entry. Reproduce the private E3.1.a probes and trace RESET/C3D4/menu defaults for non-interrupt bytes that remain live, including $0300, pad state, $5A, animation state, sound request fields and RNG. Record the exact seed/initial-RAM/menu-input contract needed to reproduce them without a captured RAM literal. Classify each baseline field as ROM-derived, explicit API input, or justified interrupt-owned state. Keep findings and any read-only probe/checker inside this task folder. Do not mark byte-accurate factory readiness based solely on two matching cold boots. If deriving the profile needs more than one hour, create precise child leaves and record the unresolved blocker; no invented zero fill.

## Finish

Record evidence, changed files, supported and unsupported paths, test commands/results
and follow-ups in NOTES.md. Run `python scripts/tasks.py --check` and `git diff --check`.
Only commit after the relevant checks pass. Keep private ROM/snapshots/traces ignored.
