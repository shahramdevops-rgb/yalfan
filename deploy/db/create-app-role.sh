#!/usr/bin/env bash
# Creates yalfan_app, the role the running API connects as (ADR 0008). It owns nothing, so it
# cannot drop a table or the audit's append-only trigger; its rights come from the migration
# GrantApplicationRole, which grants them only where the role exists. That is why this runs on
# the database's first start, before the migrate step: a database created without the role gets
# no grants, and the API fails on its first query.
#
# psql reads the password from YALFAN_APP_PASSWORD itself (\getenv) and quotes it (:'password'),
# so it is in neither this file nor a command line, which any process list would show. The
# statement psql sends does carry it, and PostgreSQL writes a failing statement to its log; that
# is turned off for this one session (log_min_error_statement), so a failure logs no password.
set -Eeuo pipefail

if [[ -z "${YALFAN_APP_PASSWORD:-}" ]]; then
    echo "YALFAN_APP_PASSWORD is not set: the API's database role cannot be created." >&2
    exit 1
fi

psql --no-psqlrc -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" <<'SQL'
\getenv password YALFAN_APP_PASSWORD
SET log_min_error_statement = panic;
CREATE ROLE yalfan_app LOGIN PASSWORD :'password';
SQL

echo "Created the role yalfan_app."
