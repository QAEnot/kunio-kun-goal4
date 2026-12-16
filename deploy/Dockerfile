# E5.l: the dedicated server as a Docker image (NETPLAY.md §11, deploy/README.md).
# Build from the repository root:   docker build -f deploy/Dockerfile -t kunio-server .
# The content pack is NOT in the image: mount it at /data/packs/classic (built locally from your own ROM, epic E8).
# Run:   docker run -d --name kunio --restart unless-stopped -p 7777:7777/udp -v /srv/kunio:/data:ro kunio-server
# E29.k, with the admin panel (docs/ADMIN.md): /data must be writable by uid 1654 (admin-token.txt, deny.txt, admin-state.json,
# the key on rotation) and the admin port is published on the host's loopback ONLY:
#   sudo chown -R 1654 /srv/kunio && chmod 700 /srv/kunio
#   docker run -d --name kunio --restart unless-stopped -p 7777:7777/udp -p 127.0.0.1:7780:7780 -v /srv/kunio:/data kunio-server \
#       --admin-port 7780 --admin-bind 0.0.0.0
#   docker exec kunio dotnet /app/Kunio.Game.Server.dll admin status        # the CLI inside the container

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY src/Game.Core/ src/Game.Core/
COPY src/Game.Net/ src/Game.Net/
COPY src/Game.Content/ src/Game.Content/
COPY src/Game.Server/ src/Game.Server/
RUN dotnet publish src/Game.Server/Game.Server.csproj -c Release -o /out \
    && rm -f /out/*.pdb

# E29.e: the admin API is ASP.NET Core (Kestrel), so the framework-dependent build needs the aspnet runtime image.
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /data
COPY --from=build /out /app
# The runtime image's non-root user (uid 1654). /data must be readable by it (the key file, the pack, the allowlist).
USER app
EXPOSE 7777/udp
# The admin API (only with --admin-port 7780 --admin-bind 0.0.0.0); never publish it beyond 127.0.0.1 on the host.
EXPOSE 7780/tcp
VOLUME ["/data"]
# Defaults (relative to /data): key.txt, packs/classic, UDP 7777. More options follow the image name, e.g.
#   docker run ... kunio-server --config server.conf      or      ... kunio-server --allow allow.txt --admin Kunio
ENTRYPOINT ["dotnet", "/app/Kunio.Game.Server.dll", "host"]
