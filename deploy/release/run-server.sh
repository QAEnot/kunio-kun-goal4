#!/bin/sh
# Starts the dedicated server (Linux x64) with server.conf (port 7777, key.txt, packs/classic). Creates key.txt on the first run,
# and server.conf from server.default.conf when there is none (a server downloaded into versions/<v>/server); never overwrites them.
cd "$(dirname "$0")" || exit 1
if [ ! -f server.conf ] && [ -f server.default.conf ]; then
  cp server.default.conf server.conf
  echo "Created server.conf"
fi
chmod +x linux/Kunio.Game.Server 2>/dev/null
if [ ! -f key.txt ]; then
  echo "kunio-$(head -c 9 /dev/urandom | od -An -tx1 | tr -d ' \n')" > key.txt
  echo "Created key.txt"
fi
echo "Room key: $(head -n 1 key.txt)"
exec ./linux/Kunio.Game.Server host --config server.conf "$@"
