# The production database (ADR 0008): PostgreSQL 18, the same major version as the development
# stack and the integration tests, with three additions: its first start creates the role the API
# connects as, before any migration grants it rights; the nightly backup (ADR 0045); and the
# restore (task 3.3b). Both run from this image, so that pg_dump and pg_restore are always the
# server's own version.
# Built by scripts/build-images.ps1 from this folder: docker build deploy/db

FROM postgres:18

# Executable, so the image's entrypoint runs it as a script of its own instead of sourcing it
# into itself. Runs only when the data directory is empty, that is on the database's first start.
COPY --chmod=755 create-app-role.sh /docker-entrypoint-initdb.d/10-create-app-role.sh

# The backup (deploy/compose.yml, service backup) and the public key it encrypts with. Only the
# public half is here: the server can write backups but never read one. The image's own gpg does
# the encrypting. The folder is made first: COPY --chmod gives a folder it creates the file's
# mode too, and a 644 folder cannot be entered by the backups' owner (found by the stack check).
COPY --chmod=755 backup.sh /usr/local/bin/yalfan-backup
RUN install -d -m 755 /etc/yalfan
COPY --chmod=644 backup-key.asc /etc/yalfan/backup-key.asc

# The restore (deploy/compose.yml, service restore; ADR 0045 points 24 to 37): it takes the plaintext
# dump on standard input from scripts/restore.ps1, which decrypts it where the private key is.
COPY --chmod=755 restore.sh /usr/local/bin/yalfan-restore
