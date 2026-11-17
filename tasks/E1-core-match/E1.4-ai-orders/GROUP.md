---
id: E1.4
title: Remaining AI orders and carrier targets
depends:
---

# E1.4 AI orders

`ClassicAiOrders.cs` throws `AI order $xx is not ported` for unported order numbers and
`ClassicAiOrders.Carrier.cs` throws for unported `03:983E` targets. The headless run has not hit
them yet with the seeds used, but other seeds, teams and modes will. Start with the survey leaf,
which creates the porting leaves.
