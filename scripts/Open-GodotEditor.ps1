# Opens the Godot editor on godot/ with the workspace .NET 8.
. (Join-Path $PSScriptRoot 'Use-Godot.ps1')
& dotnet build (Join-Path $KunioGodotProject 'Kunio.Client.csproj') --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Client build failed.' }
Start-Process -FilePath ($KunioGodot -replace '_console\.exe$', '.exe') -ArgumentList @('--editor', '--path', ('"' + $KunioGodotProject + '"'))
