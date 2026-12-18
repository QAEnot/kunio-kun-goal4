@echo off
rem Starts the dedicated server with server.conf (port 7777, key.txt, packs\classic). Creates key.txt on the first run, and
rem server.conf from server.default.conf when there is none (a server downloaded into versions\<v>\server); never overwrites them.
cd /d "%~dp0"
if not exist server.conf if exist server.default.conf (
  copy /y server.default.conf server.conf >nul
  echo Created server.conf
)
if not exist key.txt (
  echo kunio-%RANDOM%%RANDOM%%RANDOM%> key.txt
  echo Created key.txt
)
set /p KEY=<key.txt
echo Room key: %KEY%
"%~dp0Kunio.Game.Server.exe" host --config server.conf %*
pause
