# Build only libgme's NES decoder. Cache the verified source and DLL outside git.
$ErrorActionPreference = 'Stop'
$KunioMainCheckout = Split-Path $PSScriptRoot -Parent
if (Test-Path (Join-Path $KunioMainCheckout '.git')) { . (Join-Path $PSScriptRoot 'Get-MainCheckout.ps1') }
$out = Join-Path $KunioMainCheckout 'artifacts/gme-0.6.4'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$zip = Join-Path $out 'gme.zip'
if (!(Test-Path -LiteralPath $zip)) {
    Invoke-WebRequest -UseBasicParsing https://codeload.github.com/libgme/game-music-emu/zip/refs/tags/0.6.4 -OutFile $zip
}
if ((Get-FileHash $zip).Hash -ne 'BE4B58FB2BD70B24275567B3E5A7D080C594EC0F4CD51BA7004839D2FDC92FBB') {
    throw 'Unexpected libgme source archive'
}
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) { throw 'Install Visual Studio C++ x64 build tools.' }
Expand-Archive -LiteralPath $zip -DestinationPath $out -Force
$src = Join-Path $out 'game-music-emu-0.6.4'
Push-Location (Join-Path $src 'gme')
try {
    Set-Content gme_types.h "#define USE_GME_NSF" -Encoding ascii
    $files = 'Blip_Buffer.cpp Classic_Emu.cpp Data_Reader.cpp Dual_Resampler.cpp Effects_Buffer.cpp Fir_Resampler.cpp gme.cpp Gme_File.cpp M3u_Playlist.cpp Multi_Buffer.cpp Music_Emu.cpp Nes_*.cpp Nsf_Emu.cpp ext\emu2413.c ext\panning.c'
    & cmd.exe /d /c "call ""$vs\VC\Auxiliary\Build\vcvars64.bat"" && cl /nologo /O2 /MT /EHsc /LD /I. /DBLARGG_LITTLE_ENDIAN=1 /MP /DNDEBUG /DBLARGG_BUILD_DLL $files /link /OUT:..\..\kunio-gme.dll"
    if ($LASTEXITCODE) { throw 'libgme build failed' }
    Copy-Item ..\license.txt ..\..\libgme-license.txt
    Copy-Item ..\license.gpl2.txt ..\..\libgme-gpl2.txt
} finally { Pop-Location }
