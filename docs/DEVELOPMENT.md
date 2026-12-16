# Local development on Windows

## SDK discovery in the IDE

The system `dotnet` may contain only runtimes. In that case, `dotnet --info`
reports no SDK even though `.tools/dotnet` contains a working SDK. Do not
change `global.json` to a runtime version: it selects an SDK.

`global.json` pins SDK 8.0.400 with `rollForward: latestMajor`: `.tools/dotnet` (8.0.428 only) is what scripts,
tests and the server use, while a newer system SDK (this machine: 11.0.100) may build the Godot client when the
Godot editor is started from its project manager without `scripts/Use-LocalDotnet.ps1`. With `latestFeature` that
system SDK was rejected before MSBuild started (`An EditorPlugin build callback failed`, no build log; E27.n).

Open `kunio-kun.code-workspace` to enable the local SDK in new integrated
Windows terminals. For IDE extensions to inherit the same environment, close
all VS Code windows first, then run from PowerShell:

```powershell
./scripts/Open-Workspace.ps1
```

This requires the VS Code `code` command on PATH. For other editors, dot-source
`scripts/Use-LocalDotnet.ps1` and launch the editor from that session.
Neither approach changes the system PATH or installs another SDK.

If Git reports `detected dubious ownership`, verify that this checkout is
trusted, then run `git config --global --add safe.directory E:/kunio-kun`
for this machine. Avoid wildcard trust (`safe.directory '*'`).

## Build and tests

The workspace SDK is installed at `.tools/dotnet` using Microsoft's official
`dotnet-install.ps1` (channel 8.0, GA). Verified SDK: 8.0.428, runtime: 8.0.34.
This local installation does not update the system-wide PATH. Installer and
SDK binaries are ignored by Git. It is the only SDK used by the project; no
per-user (`%LOCALAPPDATA%`) or system-wide copy is required. To reinstall:

```powershell
./.tools/dotnet-install.ps1 -Channel 8.0 -InstallDir ./.tools/dotnet -NoPath
```

From the repository root, enable it in the current PowerShell session:

```powershell
. ./scripts/Use-LocalDotnet.ps1
dotnet --version
dotnet restore Kunio.sln
dotnet build Kunio.sln -c Release --no-restore
dotnet test Kunio.sln -c Release --no-build
python -m unittest discover -s research/tests -q
```

Save test logs and other generated reports under ignored `artifacts/`
(for example `artifacts/test-reports/`), not under `.tools/`. Reports that
contain trace-derived data belong in ignored `research/traces/`.

For detailed oracle coverage and differential-test counts:

```powershell
dotnet test Kunio.sln -c Release --no-build --logger 'console;verbosity=detailed'
```

ROM-dependent tests use the SHA-256-verified local image from `research/roms/`
or `KUNIO_ROM`. They skip when no supported image is available. Trace replay
is a partial verification tool: inspect adoption and learned-window counts,
not only the mismatch count. The empty `Game.Net.Tests` project currently
has no tests; a successful solution test command does not establish networking.

Controlled Mesen recordings use `scripts/Invoke-A5Capture.ps1` with the pinned
local emulator and a cooperative-match savestate. Preparation, the version-
specific input workaround and the 26-scenario acceptance procedure are in
[MESEN_SETUP_WINDOWS.md](../research/notes/MESEN_SETUP_WINDOWS.md). Captures,
input logs, controller-read logs and snapshots remain private. The matrix
validator is `python -m research.tools.a5_report`; it checks observed input
coverage separately from the C# CPU/Core parity tests.

Microsoft installation reference:
[dotnet-install scripts](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-install-script).
