# BoardHawk Server — docker build -f server/Dockerfile -t boardhawk-server .   (from the repository root)
# The build runs on the machine's own platform; the output is portable .NET, so one build serves x64 and ARM64 images.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY server/BoardHawk.Sync/BoardHawk.Sync.csproj server/BoardHawk.Sync/
COPY server/BoardHawk.Server/BoardHawk.Server.csproj server/BoardHawk.Server/
RUN dotnet restore server/BoardHawk.Server/BoardHawk.Server.csproj
COPY server/ server/
COPY src/BoardHawk/Assets/boardhawk.ico src/BoardHawk/Assets/
RUN dotnet publish server/BoardHawk.Server/BoardHawk.Server.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0
LABEL org.opencontainers.image.title="BoardHawk Server" \
      org.opencontainers.image.description="Self-hosted, end-to-end encrypted sync server for BoardHawk, with a web panel." \
      org.opencontainers.image.vendor="Bytehawk Studio" \
      org.opencontainers.image.source="https://github.com/adamglassner/boardwalk"
WORKDIR /app
COPY --from=build /app .
ENV BH_DATA=/data BH_PORT=8486
VOLUME /data
EXPOSE 8486
HEALTHCHECK --interval=30s --timeout=5s --start-period=15s CMD ["dotnet", "BoardHawkServer.dll", "--healthcheck"]
ENTRYPOINT ["dotnet", "BoardHawkServer.dll"]
