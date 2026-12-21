# Godot may return success and write an executable even when dotnet publish failed.
param(
    [Parameter(Mandatory)] [string]$GameDir,
    [Parameter(Mandatory)] [string]$Log,
    [Parameter(Mandatory)] [int]$ExitCode
)
$ErrorActionPreference = 'Stop'
if ($ExitCode -ne 0) { throw "Godot export exited with $ExitCode (see $Log)." }
if (!(Test-Path -LiteralPath $Log -PathType Leaf) -or !(Get-Item -LiteralPath $Log).Length) {
    throw "Missing or empty Godot export log: $Log"
}
# PowerShell 5 may prefix native stderr with the name of the executable.
$failure = Select-String -LiteralPath $Log -Pattern '\bERROR:|\berror (CS|MSB|NU|NETSDK)\d+:|Failed to build project' |
    Select-Object -First 1
if ($failure) { throw "Godot export error at $($Log):$($failure.LineNumber): $($failure.Line)" }

$managed = 'data_Kunio.Client_windows_x86_64'
foreach ($file in @('Kunio.exe', 'Kunio.pck', "$managed/Kunio.Client.dll", "$managed/Kunio.Client.deps.json",
    "$managed/Kunio.Client.runtimeconfig.json", "$managed/GodotSharp.dll", "$managed/coreclr.dll",
    "$managed/Kunio.Game.Core.dll", "$managed/Kunio.Game.Content.dll", "$managed/Kunio.Game.Net.dll",
    "$managed/Kunio.Game.Presentation.dll", "$managed/Kunio.Game.Audio.dll", "$managed/Kunio.Game.Update.dll")) {
    $path = Join-Path $GameDir $file
    if (!(Test-Path -LiteralPath $path -PathType Leaf) -or !(Get-Item -LiteralPath $path).Length) {
        throw "Incomplete Godot export, missing or empty $file (see $Log)."
    }
}
