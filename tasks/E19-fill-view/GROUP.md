---
id: E19
title: Fill view: the field fills the client window (third screen setting)
depends: E18
---

# E19. Fill view: the field fills the client window (third screen setting)

Developer, 2026-12-07: after E18, "сделаем отображение поля игры с максимальным заполнением внутри окна клиента".
Decisions of the same day (answers to the plan's questions):
- **A separate setting.** The screen setting gets a third value next to "4:3 original" and "16:9 wide" (E11.e); both
  existing values stay as they are.
- **How it fills:** the visible area of the field follows the shape of the window (wider window: more field to the
  sides; taller window: more field up and down), square pixels, no black bars.
- **HUD:** a band at the bottom, as in the 16:9 view (E11.d).
- **Limit:** different screen modes must stay compatible within one game session (one match, players with different
  windows, netplay). The area may be capped at some aspect ratio, without strong scaling; past the cap a frame
  (border) may fill the window.

The key constraint: what is "visible" is a gameplay rule in Core (`ClassicViewRule`, E11.g: AI, contact, terrain,
weather) and part of the match settings and hash. So the window of one client must not change the simulation. E19.a
designs how the drawn area relates to the match's rule.

Order: a (design, splits the rest) → leaves.
