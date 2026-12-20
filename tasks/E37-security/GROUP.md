---
id: E37
title: Security hardening for online play and updates
depends:
---

The developer requested this epic on 2026-12-20 after a question about long player names and IP privacy.
[Context and evidence](CONTEXT.md) distinguish current behaviour from proposed safeguards.

## Priorities

1. **High** — [update provenance](01-updates/GROUP.md) and [direct transport](02-transport/GROUP.md).
   Start both reviews independently. Keep the existing community distribution model in view.
2. **Medium** — [nickname and address privacy](b-privacy/TASK.md), [host assignment](c-host/TASK.md),
   [saved room keys](d-profiles/TASK.md) and [server resource limits](e-limits/TASK.md).
3. [Release review](f-review/TASK.md) collects test evidence and residual risks before wider public use.

E37.a covers planning only. Estimates cover the listed tasks. The two design groups will grow when
their owners add implementation and compatibility checks. A design document alone cannot close those groups
while an agreed change remains outstanding. This backlog does not set a release date or change network defaults.
