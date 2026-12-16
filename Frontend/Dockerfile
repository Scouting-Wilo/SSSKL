# The SSSKL web app (Angular SPA) as a container: the production build, served by Caddy on port 8080.
# Caddy also passes /api and /hubs on to the API container, so the SPA and the API share one origin.
# Build from the repository root (sentry-release.js reads ../Directory.Build.props):
#   docker buildx build -f Frontend/Dockerfile --build-arg VERSION=1.2.3 .
# Optional build secret: --secret id=sentry_auth_token,env=SENTRY_AUTH_TOKEN (uploads source maps to Sentry).
# CI (.github/workflows/frontend-ci.yml) builds it for linux/amd64 and linux/arm64 and pushes it to
# ghcr.io/scouting-wilo/ssskl-frontend. See docs/docker.md.
# Both stages use Docker Hardened Images (dhi.io): pulling them needs `docker login dhi.io` with a Docker Hub account.

# The build output is plain JS/CSS, the same for every architecture: build it once, on the machine's own platform
FROM --platform=$BUILDPLATFORM dhi.io/node:26-dev AS build
# The app version; CI passes the release tag (1.4.0) or 0.0.0-ci.<commit> for a build of master
ARG VERSION=0.0.0-local
WORKDIR /repo
COPY Directory.Build.props ./

WORKDIR /repo/Frontend
# Install first, so a code change does not download all packages again
COPY Frontend/package.json Frontend/package-lock.json ./
RUN npm ci --ignore-scripts --no-audit --no-fund

COPY Frontend/ ./
RUN --mount=type=secret,id=sentry_auth_token,env=SENTRY_AUTH_TOKEN \
    APP_VERSION=$VERSION npm run build

# Minimal runtime: no shell or package manager, runs as nonroot (65532)
FROM dhi.io/caddy:2.11 AS final
ARG VERSION=0.0.0-local
LABEL org.opencontainers.image.title="SSSKL web app" \
      org.opencontainers.image.source="https://github.com/Scouting-Wilo/SSSKL" \
      org.opencontainers.image.version=$VERSION
COPY Frontend/Caddyfile /etc/caddy/Caddyfile
COPY --from=build /repo/Frontend/dist/SSSKL/browser /srv

# Where Caddy sends /api and /hubs: the API container (the service name in the compose files)
ENV API_UPSTREAM=api:8080
EXPOSE 8080

# Caddy listens on 8080, so it needs no root. It only writes to /data and /config (its XDG dirs),
# which the image's nonroot user already owns.
USER nonroot
