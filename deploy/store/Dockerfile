# The store's server (ADR 0061, ADR 0062): the pages Next.js draws for each visit, in Persian, Arabic
# and English, behind the proxy at STORE_HOST. Built from the repository root by
# scripts/build-images.ps1:
#   docker build -f deploy/store/Dockerfile .
# What the build may see is listed in Dockerfile.dockerignore next to this file.

FROM node:24-slim AS build
WORKDIR /web

# Packages first, so their layer is reused until package-lock.json changes. The frontends are one
# npm workspace with one lock file (ADR 0048), so each package's package.json comes too: npm checks
# every workspace against the lock. Only the store's packages are installed.
COPY web/package.json web/package-lock.json ./
COPY web/shared/package.json shared/
COPY web/panel/package.json panel/
COPY web/contractor/package.json contractor/
COPY web/store/package.json store/
RUN npm ci --no-audit --no-fund --workspace store

# Generates the store's API types from openapi/store.json, type-checks and builds it, as CI does
# (next.config.ts turns off Next.js's usage data and its check of npm's registry, so the build asks
# no other domain). The result is .next/standalone: the server and only the files its pages need,
# the built files copied in after the build (web/store/copy-static.mjs).
COPY web/scripts/ scripts/
COPY web/store/ store/
RUN npm run build --workspace store

FROM node:24-slim

# Its own user, as the proxy's: a break-out of the container would not land as root on the host, or
# as the server's own account. The uid is one no account on the server has, nor the proxy's (10001).
RUN groupadd --system --gid 10002 store \
    && useradd --system --uid 10002 --gid store --no-create-home --shell /usr/sbin/nologin store

WORKDIR /srv
# The server with the packages it needs, in the workspace's layout (next.config.ts traces from web/),
# and its built files. Owned by root and only read: the container's filesystem is read only as well.
COPY --from=build /web/store/.next/standalone ./

# On every address of the container, so the proxy reaches it on the store's network; Docker would
# otherwise set HOSTNAME to the container's name, and Next.js would listen only there.
ENV NODE_ENV=production \
    PORT=3000 \
    HOSTNAME=0.0.0.0 \
    NEXT_TELEMETRY_DISABLED=1
USER store
EXPOSE 3000
CMD ["node", "store/server.js"]
