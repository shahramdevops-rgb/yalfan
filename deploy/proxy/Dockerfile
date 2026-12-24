# The reverse proxy with both apps' files (ADR 0008, ADR 0052): Caddy serves the built panel and
# forwards /panel/* to the API at the panel's host, and the built workers' and contractors' app with
# /app/* at the app's; at the store's host it forwards everything to the store's server, an image of
# its own (deploy/store, ADR 0062). Built from the repository root by scripts/build-images.ps1:
#   docker build -f deploy/proxy/Dockerfile .
# What the build may see is listed in Dockerfile.dockerignore next to this file.

FROM node:24-slim AS web
WORKDIR /web

# Packages first, so their layer is reused until package-lock.json changes. The frontends are one
# npm workspace with one lock file (ADR 0048), so each package's package.json comes too, the
# store's included: npm checks every workspace against the lock. Only the two apps served here are
# installed, so the store's Next.js and its image tools stay out of this build (ADR 0061).
COPY web/package.json web/package-lock.json ./
COPY web/shared/package.json shared/
COPY web/panel/package.json panel/
COPY web/contractor/package.json contractor/
COPY web/store/package.json store/
RUN npm ci --no-audit --no-fund --workspace panel --workspace contractor

# Generates each app's API types from its openapi/<name>.json, type-checks and bundles it with the
# shared code, as CI does; the generator is the workspace's (ADR 0049).
COPY web/scripts/ scripts/
COPY web/shared/ shared/
COPY web/panel/ panel/
COPY web/contractor/ contractor/
RUN npm run build --workspace panel --workspace contractor

FROM caddy:2

COPY deploy/proxy/Caddyfile /etc/caddy/Caddyfile
COPY --from=web /web/panel/dist /srv/panel
COPY --from=web /web/contractor/dist /srv/app

# A mistake in the Caddyfile fails the build here instead of the first start on the server. The
# check runs with throwaway data folders, removed in the same step, so no key it makes stays in
# the image.
RUN PANEL_HOST=panel.example.com APP_HOST=app.example.com STORE_HOST=example.com \
        PERSONAL_HOSTS="example.org, www.example.org" XDG_DATA_HOME=/tmp/validate/data XDG_CONFIG_HOME=/tmp/validate/config \
        caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile \
    && rm -rf /tmp/validate

# Caddy is the only process facing the internet and holds the TLS keys, so it does not run as
# root (the base image does): a break-out of the container would land as root on the host. The
# uid is one no account on the server has. Binding 80 and 443 needs no capability: Docker lets an
# unprivileged user bind ports below 1024 inside a container (compose.yml says so explicitly).
# /data and /config are given to it here, so the volumes Docker makes from them are its own.
RUN addgroup -S -g 10001 caddy \
    && adduser -S -D -H -u 10001 -G caddy -s /sbin/nologin caddy \
    && chown -R caddy:caddy /data /config
USER caddy
