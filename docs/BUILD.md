# Сборка релиза (для разработчика)

Правило (2026-12-10): после завершения крупного этапа или по запросу собирается **один архив**: игра и редактор контента (Windows),
выделенный сервер (Windows и Linux), актуальный пак `packs/classic`, музыка T358 и инструкции. Пак в архиве есть всегда; перед раздачей
разработчик сам убирает то, что может быть юридической проблемой (список — в `README.txt` архива).

## Что нужно один раз

| Что | Где | Откуда |
|---|---|---|
| Godot 4.7.2 .NET (console) | `Godot4/Godot_v4.7.2-stable_mono_win64_console.exe` | godotengine.org, архив `Godot_v4.7.2-stable_mono_win64.zip` |
| Шаблоны экспорта Godot | `Godot4/templates/Godot_v4.7.2-stable_mono_export_templates.tpz` | там же; скрипт распакует сам |
| .NET 8 SDK | `.tools/dotnet` | уже лежит в рабочей папке |
| ROM оригинала и ROM хака T358 | `research/roms/` (имена как сейчас) | ваши файлы; без них берётся текущий `artifacts/packs/classic` |
| Палитра Mesen | `artifacts/palette/mesen.pal` | уже есть |

Всё это git-ignored и в репозиторий не попадает.

<a id="release-music"></a>
## Музыка релиза

С v0.8.0 в комплект входит только музыка T358 из пака classic. Сборка не читает локальные
музыкальные библиотеки. Внешние дорожки и плейлисты в модах останавливают упаковку.
Пользователь по-прежнему может импортировать свои файлы через мастерскую.

## Сборка

В PowerShell из `E:\kunio-kun`:

```
./scripts/Build-Release.ps1
```

Скрипт:
1. пересобирает пак из обоих ROM (`tools/Kunio.PackBuilder`) и сравнивает с `artifacts/packs/classic`; если отличается — заменяет
   (старый остаётся рядом как `classic.old-<дата>`);
2. экспортирует клиент Godot (`scripts/Export-Client.ps1`): `Kunio.exe` и `KunioEditor.exe`;
3. публикует `Kunio.Updater.exe` (E30.i, `src/Kunio.Updater`: один самодостаточный файл ≈ 10 МБ, `win-x64`) рядом с `Kunio.exe`;
   он входит в манифест клиента и ставит скачанную версию рядом (`versions/<v>/`), см. ниже; затем публикует сервер одним файлом
   для `win-x64` и `linux-x64`;
4. раскладывает всё по папкам `game/` и `server/`, кладёт пак в обе, `server.conf` и его нетронутую копию `server.default.conf`, `run-server.cmd/.sh`, `README.txt` (по-русски,
   шаблон `deploy/release/README.ru.txt`) и `BUILD-INFO.txt` (версия, коммит, пак). В корень архива также попадают
   `SKILLS.ru.md`, `CUSTOM_SKILLS.ru.md`, `ART_EDITOR.ru.md`, `REFEREE.ru.md`, `MEDNAFEN.ru.md` и `scripts/obs/` для трансляций и экспорта CSV.
   Эти файлы доступны в полном архиве и не входят в обновления компонентов через сервер.
5. пишет манифесты компонентов (E30.f, `docs/UPDATES.md` §3): `game/manifest.json` (клиент: `game/` без `packs/`, `mods/` и двух
   файлов редактора), `game/manifest.editor.json` (`KunioEditor.exe` и `.pck`), `server/manifest.server-windows-x64.json` и
   `server/manifest.server-linux-x64.json` (исполняемый файл, `run-server.cmd/.sh`, `server.default.conf`, `DEPLOY.md`; паки, `key.txt`
   и `server.conf` никогда: его правит владелец сервера, E30.v; `run-server` создаёт его из `server.default.conf`, если его нет). В каждом: версия игры, протокол, версия симуляции, список файлов с размером и SHA-256, пустой `signatures`;
6. упаковывает в `artifacts/release/kunio-<дата>-<коммит>.zip` (папка рядом остаётся для проверки).

Время: 10–15 минут. Размер: около 165 МБ в архиве (360 МБ распакованным).

Параметры:
- `-Version preview-6` — своё имя версии вместо `<дата>-<коммит>`;
- `-KeepPack` — не пересобирать пак, взять текущий;
- `-Mods E:\путь\к\модам` — положить папки модов в `game/mods` и `server/packs` (на сервере их надо ещё вписать в `server.conf`);
- `-Out <папка>` — куда класть (по умолчанию `artifacts/release`);
- `-ManifestsOnly <распакованный релиз>` — только (пере)записать манифесты в готовую папку релиза, без сборки (секунды). Версии
  берутся из текущей рабочей копии: если `BUILD-INFO.txt` релиза называет другой коммит, скрипт предупреждает.

### Откуда версии в манифестах

Манифесты пишет `tools/Kunio.ReleaseManifest` (собирается из того же коммита, что и релиз): версия игры —
`Hello.CurrentGameVersion`, протокол — `Hello.CurrentProtocol`, симуляция — `SimulationVersion.Current`, константы прямо из
`Kunio.Game.Net` и `Kunio.Game.Core`, без разбора исходников. Формат читает и проверяет `Kunio.Game.Update.PackageManifest`.
Вручную:

```
dotnet run --project tools/Kunio.ReleaseManifest -c Release -- versions
dotnet run --project tools/Kunio.ReleaseManifest -c Release -- verify <папка> <папка>/manifest.json
```

`verify` печатает отсутствующие и отличающиеся файлы (код выхода 1), иначе `complete`. `BUILD-INFO.txt` получает строку
`versions game …, protocol …, simulation …`.

### Версии рядом и Kunio.Updater (E30.i)

Скачанная с сервера версия лежит в `versions/<v>/.staging/` (E30.h). «Перезапустить в версии X» запускает
`game\Kunio.Updater.exe --pid <игра> --staging <versions\v\.staging> --target <versions\v> --exe game/Kunio.exe --from <папка
игры> [--join <адрес:порт>]` и закрывает игру. Апдейтер ждёт выхода игры (до 60 с), переносит проверенные пакеты (с маркером
`.complete-<компонент>`) в `versions/<v>/game/` (и `server/`), копирует недостающие файлы `packs/` и `mods/` из запущенной версии и
запускает новый `Kunio.exe -- --no-redirect --join <адрес>` (ключ комнаты спрашивается заново и нигде не хранится). Журнал —
`versions/<v>/updater.log`; коды выхода: 0 запущено, 1 аргументы, 2 установка, 3 игра не вышла, 4 нечего запускать. Старая
версия не удаляется (откат — запустить её).

`game\Kunio.exe` при старте запускает новейшую установленную версию (или выбранную в Настройки → «Версии», файл
`versions/start.txt`). Защита от петли: перенаправляет только `<корень>/game/`, никогда в себя, а запущенная получает
`--no-redirect` и переменную `KUNIO_REDIRECTED=1`. Запустить именно эту копию: `game\Kunio.exe -- --no-redirect`.

Перед упаковкой скрипт проверяет код выхода Godot, журнал экспорта и наличие непустых EXE, PCK,
сборок .NET и файлов среды выполнения. Для проверки обработки сбоев запустите
    powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-ClientExport.ps1

Для длительной проверки запуска из мастерской к аргументам тестового матча можно добавить
    --smoke-editor-match --smoke-seconds 60 --smoke-autoplay --smoke-perf --startup-log

Первые четыре флага задают длительность, автоматическое управление и замеры времени кадра.
Последний флаг записывает момент и длительность задержек часов NES.

## Проверка после сборки

1. Распаковать архив в чистую папку, запустить `game\Kunio.exe`: титул, матч.
2. `game\KunioEditor.exe`: открывается мастерская. Для перехода прямо к командам используйте `game\KunioEditor.exe -- --team-editor`.
3. `server\run-server.cmd`: в консоли `Room key: ...` и строка о прослушивании порта; подключиться из игры к `127.0.0.1:7777`.

## Перед раздачей

Открыть `README.txt` архива, раздел «Юридически чувствительное», и убрать из `game\packs\classic` и `server\packs\classic` то, что
решили не распространять (или сами папки целиком — тогда пак раздаётся отдельно). Если экспорт Godot упал, скрипт печатает
хвост его лога (`artifacts/release/kunio-<версия>/export.log`).

## Публикация на GitHub

Релиз выкладывается в Releases репозитория `QAEnot/kunio-kun-goal4` (решение 2026-12-16, архив целиком, с паком).
1. Дописать в `CHANGELOG.md` раздел `## v<версия> — …` сверху (что нового для игроков и владельцев серверов, версия протокола).
2. Поставить `Hello.CurrentGameVersion` (`src/Game.Net/Messages/HandshakeMessages.cs`) равной тегу без `v`: по этой версии клиенты
   предлагают обновление и выбирают новейшую установленную. Подготовить публичный коммит без внутренних рабочих файлов. Проверить его состав и отправить в ветку phase-0-foundation. Для сборки и публикации использовать тот же публичный коммит.
3. Собрать архив (`./scripts/Build-Release.ps1`) и выложить:
   ```
   ./scripts/Publish-Release.ps1 -Tag v0.1.0 -Zip artifacts/release/kunio-<дата>-<коммит>.zip
   ```
   Перед публикацией скрипт запускает `scripts/check_release.py` (Python 3.10+). Проверяются целостность ZIP, SHA-256 компонентов, совпадение версии и коммита, наличие музыки T358, отсутствие внешних дорожек и состав редактора. Скрипт ставит тег на текущий коммит и пушит только его, создаёт релиз (заголовок и текст — раздел CHANGELOG с этим тегом)
   и прикрепляет zip. Новый выпуск остаётся черновиком до подтверждения размера и SHA-256 загруженного архива. Токен берётся из Git Credential Manager и не печатается. Повторный запуск обновляет текст и заменяет
   архив. `-Draft` — черновик, виден только владельцам репозитория.

## Если что-то не так

- «Export templates not found» — положить `.tpz` в `Godot4/templates/`.
- «No content pack ... and no ROMs» — нет ни ROM в `research/roms/`, ни готового пака.
- Сборка из рабочей копии задачи (`.worktrees/...`) тоже работает: Godot, шаблоны, ROM и пак берутся из основной папки.
