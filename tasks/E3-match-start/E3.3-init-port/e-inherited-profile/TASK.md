---
id: E3.3.e
title: Resolve inherited startup state and seed profile
status: blocked
estimate: 60m
depends: E3.3.e.1, E3.3.e.2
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


## Expanded work discovered 2026-11-19

The default profile includes title/attract memory clears (02:AE49 and AC4B),
607 completed main-loop iterations and 616 RNG calls before first kickoff.
Core currently delegates the title screen (C25D) and pre-confirmation menus
outside sub-screen 4 to unported leaves. This is larger than a routine-level
60-minute profile task. Follow tasks/README.md's split rule: child .1 inventories
and splits the missing native paths, then .2 accepts the inherited-state profile.
The state builder must wait; neither snapshot literals nor guessed defaults are valid.
