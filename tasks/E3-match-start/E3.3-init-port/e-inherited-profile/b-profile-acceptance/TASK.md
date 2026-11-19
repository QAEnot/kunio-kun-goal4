---
id: E3.3.e.2
title: Accept inherited startup profile after native menu ports
status: todo
estimate: 60m
depends: E3.3.e.1
scope: tasks/E3-match-start/E3.3-init-port/e-inherited-profile/b-profile-acceptance/
owner:
needs: rom, mesen
---

Read root AGENTS.md, tasks/README.md and parent NOTES.md. Before implementing,
add every required native port leaf from E3.3.e.1 to depends; a completed survey
alone is insufficient. Resolve each inherited non-stack byte as ROM-derived,
explicit API input or justified interrupt-owned state. Specify raw RNG seed,
power-on RAM, menu inputs and frame/NMI scheduling, including title clears.

Validate the profile against menu-only default, other-team, rain and two-human
references, with explicit supported-mode limits. Reproduce all non-interrupt RAM,
including scratch and menu animation bytes; document each interrupt exclusion.
No captured RAM literal or production dependency on private snapshots. Record
unsupported seeds/routes honestly. Update the parent acceptance handoff only
when a deterministic production builder can derive the boundary from inputs.

Finish with NOTES.md, evidence, unresolved questions and verification results.
Run python scripts/tasks.py --check and git diff --check; commit only passing work.
