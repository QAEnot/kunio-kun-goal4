---
id: E4.4.c
title: Input: keyboard and gamepads to 4 NES pads
status: todo
estimate: 45m
depends: E4.4.a
scope: unity/Assets/Scripts/Input/; tasks/E4-unity-client/E4.4-unity/c-input/
owner:
needs: unity
---

# E4.4.c Input

Map keyboard and up to 4 gamepads to the 4 NES pad bytes (bit order A B Select Start Up Down Left Right = $80..$01 as `ClassicPadPoll` expects), with a rebind screen and saved settings.
