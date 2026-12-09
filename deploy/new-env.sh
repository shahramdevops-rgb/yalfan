#!/usr/bin/env bash
# Writes the production stack's .env with fresh secrets (ADR 0008 point 41; docs/server.md, step
# 13). On the server it is run by scripts/new-env.ps1; scripts/stack-check.ps1 runs it for every
# check, so CI proves on each push that it still fills what deploy/compose.yml needs.
#
#   new-env.sh <example> <target> < overrides
#
# <example> is deploy/.env.example. Every line of it is copied, so a setting added there reaches
# every new .env without a change here. The four secrets are made here from /dev/urandom and are
# never typed, printed or sent anywhere: the two database passwords (24 random bytes in hex,
# because they sit inside a connection string), JWT_SIGNING_KEY (48 bytes in base64) and
# IBAN_ENCRYPTION_KEY (exactly 32 bytes in base64, which the API requires).
#
# Standard input holds KEY=value lines, each replacing the example's line for KEY: the owner
# accounts, PANEL_HOST and the SMS settings on the server, the check's own values in the check.
# A key the example lacks is refused, because a misspelt one would otherwise vanish without a
# word; so is one of the four secrets, which are only ever made here.
#
# An existing <target> is never replaced, because its passwords are the ones the database holds
# and its IBAN key is the only one that reads the stored IBANs. The file is created with mode 600.
# It prints the names it filled, never a value. Needs only bash and coreutils, so it runs on the
# server as installed and in the database image's base for the check.
set -euo pipefail

if [ "$#" -ne 2 ]; then
    echo 'usage: new-env.sh <example> <target> < overrides' >&2
    exit 2
fi
example=$1
target=$2
if [ -e "$target" ]; then
    echo "new-env: $target exists and is never replaced: its keys are the ones in use" >&2
    exit 1
fi
# Read once: the example may arrive through a pipe (scripts/new-env.ps1 sends it so).
mapfile -t lines < "$example"

secrets=(POSTGRES_PASSWORD YALFAN_APP_PASSWORD JWT_SIGNING_KEY IBAN_ENCRYPTION_KEY)
declare -A known=()
for line in "${lines[@]}"; do
    line=${line%$'\r'}
    if [[ $line =~ ^([A-Z][A-Z0-9_]*)= ]]; then known[${BASH_REMATCH[1]}]=1; fi
done

hex() { head -c "$1" /dev/urandom | od -An -v -tx1 | tr -d ' \n'; }
b64() { head -c "$1" /dev/urandom | base64 -w0; }
declare -A value=(
    [POSTGRES_PASSWORD]=$(hex 24)
    [YALFAN_APP_PASSWORD]=$(hex 24)
    [JWT_SIGNING_KEY]=$(b64 48)
    [IBAN_ENCRYPTION_KEY]=$(b64 32)
)
# A missing tool or device must stop here, not leave a short key in the file.
if [ "${#value[POSTGRES_PASSWORD]}" -ne 48 ] || [ "${#value[YALFAN_APP_PASSWORD]}" -ne 48 ] ||
    [ "${#value[JWT_SIGNING_KEY]}" -ne 64 ] || [ "${#value[IBAN_ENCRYPTION_KEY]}" -ne 44 ]; then
    echo 'new-env: a secret came out the wrong length; nothing was written' >&2
    exit 1
fi
for key in "${secrets[@]}"; do
    if [ -z "${known[$key]:-}" ]; then
        echo "new-env: $example has no $key line; nothing was written" >&2
        exit 1
    fi
done

# The overrides. An error names the line's number or key, never its value: values are phone
# numbers and names.
given=()
if [ ! -t 0 ]; then
    number=0
    while IFS= read -r line || [ -n "$line" ]; do
        number=$((number + 1))
        # Windows ends lines with CR and may start a stream with a byte order mark.
        line=${line%$'\r'}
        if [ "$number" -eq 1 ]; then line=${line#$'\xEF\xBB\xBF'}; fi
        case $line in '' | '#'*) continue ;; esac
        if ! [[ $line =~ ^([A-Z][A-Z0-9_]*)= ]]; then
            echo "new-env: input line $number is not KEY=value; nothing was written" >&2
            exit 1
        fi
        key=${BASH_REMATCH[1]}
        for secret in "${secrets[@]}"; do
            if [ "$key" = "$secret" ]; then
                echo "new-env: $key is only ever made here; nothing was written" >&2
                exit 1
            fi
        done
        if [ -z "${known[$key]:-}" ]; then
            echo "new-env: $example has no $key; nothing was written" >&2
            exit 1
        fi
        value[$key]=${line#*=}
        given+=("$key")
    done
fi

# noclobber: the shell creates the file only if it is still absent (O_EXCL), and umask gives 600.
umask 077
set -o noclobber
for line in "${lines[@]}"; do
    line=${line%$'\r'}
    if [[ $line =~ ^([A-Z][A-Z0-9_]*)= ]] && [ -n "${value[${BASH_REMATCH[1]}]+set}" ]; then
        printf '%s=%s\n' "${BASH_REMATCH[1]}" "${value[${BASH_REMATCH[1]}]}"
    else
        printf '%s\n' "$line"
    fi
done > "$target"

echo "new-env: wrote $target (mode 600); made ${secrets[*]}${given[*]:+; given ${given[*]}}"
