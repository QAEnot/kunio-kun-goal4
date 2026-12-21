# Isolated contract checks for Export-Client, independent of Godot and the pack.
$ErrorActionPreference = 'Stop'
$check = Join-Path $PSScriptRoot 'Assert-ClientExport.ps1'
$parent = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../artifacts'))
$root = Join-Path $parent ('export-check-' + [Guid]::NewGuid().ToString('N'))
$log = Join-Path $root 'export.log'
$managed = Join-Path $root 'data_Kunio.Client_windows_x86_64'

function Assert-ExportRejected([int]$Code, [string]$Message) {
    try { & $check -GameDir $root -Log $log -ExitCode $Code }
    catch {
        if ($_.Exception.Message -notlike "*$Message*") { throw }
        return
    }
    throw "Unexpected success for $Message"
}

New-Item -ItemType Directory -Path $managed | Out-Null
try {
    Assert-ExportRejected 1 'exited with 1'
    Assert-ExportRejected 0 'empty Godot export log'
    'WARNING: Non-fatal editor message' | Set-Content -LiteralPath $log
    Assert-ExportRejected 0 'Kunio.exe'
    'exe' | Set-Content -LiteralPath (Join-Path $root 'Kunio.exe')
    Assert-ExportRejected 0 'Kunio.pck'
    'pck' | Set-Content -LiteralPath (Join-Path $root 'Kunio.pck')
    Assert-ExportRejected 0 'Kunio.Client.dll'
    foreach ($file in @('Kunio.Client.dll','Kunio.Client.deps.json','Kunio.Client.runtimeconfig.json',
        'GodotSharp.dll','coreclr.dll','Kunio.Game.Core.dll','Kunio.Game.Content.dll','Kunio.Game.Audio.dll',
        'Kunio.Game.Net.dll','Kunio.Game.Presentation.dll','Kunio.Game.Update.dll')) {
        'fixture' | Set-Content -LiteralPath (Join-Path $managed $file)
    }
    & $check -GameDir $root -Log $log -ExitCode 0
    [IO.File]::WriteAllBytes((Join-Path $managed 'Kunio.Client.dll'), [byte[]]@())
    Assert-ExportRejected 0 'Kunio.Client.dll'
    'fixture' | Set-Content -LiteralPath (Join-Path $managed 'Kunio.Client.dll')
    'Godot.exe : ERROR: Export .NET Project: Failed to build project.' | Set-Content -LiteralPath $log -Encoding Unicode
    Assert-ExportRejected 0 'Godot export error'
    'Example.cs : error CS0103: missing name' | Set-Content -LiteralPath $log
    Assert-ExportRejected 0 'Godot export error'
    Write-Output 'Export checks passed (8 failure cases and a valid layout).'
}
finally {
    $resolved = (Resolve-Path -LiteralPath $root).Path
    if ((Split-Path -Parent $resolved) -eq $parent -and (Split-Path -Leaf $resolved) -match '^export-check-[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
