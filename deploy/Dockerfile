# E5.l: the dedicated server as a Docker image (NETPLAY.md §11, deploy/README.md).
# Build from the repository root:   docker build -f deploy/Dockerfile -t kunio-server .
# The content pack is NOT in the image: mount it at /data/packs/classic (built locally from your own ROM, epic E8).
# Run:   docker run -d --name kunio --restart unless-stopped -p 7777:7777/udp -v /srv/kunio:/data:ro kunio-server

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY src/Game.Core/ src/Game.Core/
COPY src/Game.Net/ src/Game.Net/
COPY src/Game.Content/ src/Game.Content/
COPY src/Game.Server/ src/Game.Server/
RUN dotnet publish src/Game.Server/Game.Server.csproj -c Release -o /out \
    && rm -f /out/*.pdb

FROM mcr.microsoft.com/dotnet/runtime:8.0
WORKDIR /data
COPY --from=build /out /app
# The runtime image's non-root user (uid 1654). /data must be readable by it (the key file, the pack, the allowlist).
USER app
EXPOSE 7777/udp
VOLUME ["/data"]
# Defaults (relative to /data): key.txt, packs/classic, UDP 7777. More options follow the image name, e.g.
#   docker run ... kunio-server --config server.conf      or      ... kunio-server --allow allow.txt --admin Kunio
ENTRYPOINT ["dotnet", "/app/Kunio.Game.Server.dll", "host"]
