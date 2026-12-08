# The production database (ADR 0008): PostgreSQL 18, the same major version as the development
# stack and the integration tests, with one addition: its first start creates the role the API
# connects as, before any migration grants it rights.
# Built by scripts/build-images.ps1 from this folder: docker build deploy/db

FROM postgres:18

# Executable, so the image's entrypoint runs it as a script of its own instead of sourcing it
# into itself. Runs only when the data directory is empty, that is on the database's first start.
COPY --chmod=755 create-app-role.sh /docker-entrypoint-initdb.d/10-create-app-role.sh
