---
id: E31
title: "Network menu: saved connection configs, clipboard paste, local netplay debug mode with bots"
depends: E5, E22.l, E24, E30.d
---

# E31. Network menu: configs, clipboard paste, local debug mode with bots

Developer, 2026-12-17 (three requests):

1. «Нужен режим локальной отладки сетевой игры. В нём всё управление должно быть у первого игрока, при этом должно быть
   наполнение ботами с базовым ИИ. У ботов должны быть настраиваемые значения пинга и потери пакетов. В лобби этого дебаг-режима
   так же должны отображаться боты (случайное короткое имя+"_b")».
2. «Сохранять конфигурацию подключения по сети, иметь возможность сохранять и выбирать из нескольких конфигов. Ниже заголовка
   "Сетевая игра" должна отображаться строка "Конфигурация №" после этого должен отображаться порядковый номер текущей
   конфигурации. При нажатии вправо или влево должен осуществляться переход к следующей конфигурации (при наличии)
   последовательность должна быть зациклена, то есть после достижения последней конфигурации и отображения "Новая
   конфигурация" нажатие в том же направлении отображает первую конфигурацию. Если следующей конфигурации нет, должен
   отобразиться текст "Новая конфигурация" с незаполненными полями. [...] Должно быть поля: Имя конфигурации (название
   конфига), Адрес, порт, ключ, Имя игрока, пункты сохранить конфигурацию, удалить конфигурацию, создать игру, подключиться к
   игре, назад и дебаг-режим.»
3. «Вставка из буфера для ip адресов в полях подключения сетевой игры. [...] Вариант 1 - по нажатию ctrl+v при фокусе поля
   (момент ввода или просто когда курсор стоит напротив этого поля) и Вариант 2 - в момент появления текстового курсора, при
   условии не пустого буфера (проверять и валидировать только текст и цифры) отображается конфёрм в игровом стиле с текстом
   "Enter - вставить из буфера, Esc - ввести вручную" в 2 строки. При нажатии на Enter текст вставляется из буфера, при Esc -
   конфёрм пропадает и доступен ввод вручную.» Both variants are wanted.

## Developer's answers (2026-12-17)
- Debug mode, «всё управление у первого игрока»: **the player decides for everybody** in the lobby: drafts for both sides,
  picks both teams and kits, readies for all. The bots are passive in the lobby (they are only listed).
- In the match **each bot is a real network client** whose pad is driven by a simple AI (run to the ball, dribble to the
  goal, shoot, sometimes pass); its inputs go through the network with its ping and loss, so prediction, rollbacks and late
  inputs are visible.
- Ping and loss are **set per bot** (ping ms, jitter ms, loss %), with "apply to all".
- The bot count (1–11) is set on the debug screen; the settings are **saved** (user://); ping and loss may also be changed in
  the lobby before the match starts.

## What exists
- `godot/Scripts/Ui/Screens/JoinMenuScreen.cs` (E22.l, E30.d): fields Адрес, Порт, Ключ, Имя, row Роль, items Создать,
  Подключиться, Переподключиться (when a dropped room can be rejoined), Назад; typing via `JoinScreen._Input`.
- `godot/Scripts/Net/JoinScreen.cs`: one config in `user://netplay.cfg`, section `net` (address, port, key, name, watch), saved on
  Создать/Подключиться.
- `NetSession.StartHost` (in-process server), `NetSession.JoinExtra` (more clients of this process, ticked by `NetSession.Tick`
  with `SmokePad`), `LobbyPilot` (`src/Game.Net/Client/LobbyPilot.cs`, scripted lobby actions), `NetSmoke`.
- `ITransport` (`src/Game.Net/Transport/ITransport.cs`), `LiteNetTransport` (UDP), `MemoryTransport` (tests, seeded latency/loss).

## Leaves (order)
a configs → b clipboard → c lag transport → d pad bot → e debug screen and start → f lobby control for all.
