@echo off
rem Starts the dedicated server with server.conf (port 7777, key.txt, packs\classic). Creates key.txt on the first run.
cd /d "%~dp0"
if not exist key.txt (
  echo kunio-%RANDOM%%RANDOM%%RANDOM%> key.txt
  echo Created key.txt
)
set /p KEY=<key.txt
echo Room key: %KEY%
Kunio.Game.Server.exe host --config server.conf %*
pause
