# Local development on Windows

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

Microsoft installation reference:
[dotnet-install scripts](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-install-script).
