# The SSSKL API as a container: a Release build of SSSKL.Web, run as the non-root `nonroot` user (65532) on port 8080.
# Both stages use Docker Hardened Images (dhi.io): pulling them needs `docker login dhi.io` with a Docker Hub account.
# Build from the repository root (it needs Directory.Build.props and Directory.Packages.props):
#   docker buildx build -f Backend/Dockerfile --build-arg VERSION=1.2.3 .
# CI (.github/workflows/dotnet.yml) builds it for linux/amd64 and linux/arm64 and pushes it to
# ghcr.io/scouting-wilo/ssskl-api. Run it with docker-compose.yml or docker-compose.external.yml; see docs/docker.md.

# The build stage always runs on the machine's own platform and cross-compiles for the target one,
# so an arm64 image needs no slow emulation; only the final stage is per architecture.
FROM --platform=$BUILDPLATFORM dhi.io/dotnet:11-sdk AS build
ARG TARGETARCH
# The app version; CI passes the release tag (1.4.0) or 0.0.0-ci.<commit> for a build of master
ARG VERSION=0.0.0-local
ENV DOTNET_NOLOGO=true DOTNET_CLI_TELEMETRY_OPTOUT=true

WORKDIR /repo
# Restore first, so a code change does not download all packages again
COPY Directory.Build.props Directory.Packages.props ./
COPY Backend/SSSKL.Domain/*.csproj Backend/SSSKL.Domain/
COPY Backend/SSSKL.Contracts/*.csproj Backend/SSSKL.Contracts/
COPY Backend/SSSKL.Application/*.csproj Backend/SSSKL.Application/
COPY Backend/SSSKL.Infrastructure/*.csproj Backend/SSSKL.Infrastructure/
COPY Backend/SSSKL.Infrastructure.PostgreSql/*.csproj Backend/SSSKL.Infrastructure.PostgreSql/
COPY Backend/SSSKL.ServiceDefaults/*.csproj Backend/SSSKL.ServiceDefaults/
COPY Backend/SSSKL.Web/*.csproj Backend/SSSKL.Web/
RUN dotnet restore Backend/SSSKL.Web/SSSKL.Web.csproj -a $TARGETARCH

COPY Backend/ Backend/
# Sentry symbol upload stays off here (no SENTRY_AUTH_TOKEN); the App Service deploy does that.
RUN dotnet publish Backend/SSSKL.Web/SSSKL.Web.csproj -c Release -a $TARGETARCH -o /app --no-restore \
      -p:Version=$VERSION -p:UseAppHost=false
# The runtime image has no shell, so the /data folders are made here and copied in with their owner
RUN mkdir -p /out/data/keys /out/data/blobs

# Minimal runtime: no shell or package manager, runs as nonroot
FROM dhi.io/aspnetcore:11 AS final
ARG VERSION=0.0.0-local
LABEL org.opencontainers.image.title="SSSKL API" \
      org.opencontainers.image.source="https://github.com/Scouting-Wilo/SSSKL" \
      org.opencontainers.image.version=$VERSION
WORKDIR /app
COPY --from=build /app .

# Everything the app writes lives in /data (a volume), owned by `nonroot` so a new volume is writable:
# the data protection keys (logins survive a restart) and, with Storage__Provider=LocalFile, the uploaded files.
COPY --from=build --chown=65532:65532 /out/data /data

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    DataProtection__KeysPath=/data/keys \
    Storage__Provider=LocalFile \
    Storage__LocalRoot=/data/blobs \
    Azure__SignalR__Enabled=false

USER nonroot
EXPOSE 8080
VOLUME ["/data"]
ENTRYPOINT ["dotnet", "SSSKL.Web.dll"]
