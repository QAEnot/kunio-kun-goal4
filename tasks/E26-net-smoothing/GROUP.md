---
id: E26
title: Netplay visual smoothing (deferred until needed)
depends: E25
---

# E26. Netplay visual smoothing

After E25.l-o the stress stand (12 humans, RTT 100-120, loss 0-10%) still shows corrections on 55-60% of the
shown steps, 3 px on average: the remote input arrives later than the step must be shown, which is the nature of
rollback. The network side is nearly exhausted; what is left is drawing. Taken only if players ask for it
(developer, 2026-12-15).
