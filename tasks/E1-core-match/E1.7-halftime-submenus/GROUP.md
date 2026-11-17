---
id: E1.7
title: Half-time sub-menus and the $57 bit-6 variant
depends:
---

# E1.7 Half-time sub-menus

`ClassicHalfTimeMenu` ports far $12 sub-screen 4/$84 only. Choosing another option opens menu
sub-screens $59 = 7, 8, 9, $0A, $0B, $0D or $0F (table 05:92BF) and the `$57` bit-6 mode uses
screen $13 and 05:92CD (waits for the NMI to take the attribute buffer). A human player can reach
them at every half time, so the headless run must handle them.
