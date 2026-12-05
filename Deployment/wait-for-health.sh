#!/usr/bin/env bash
# After the publish, call /health until it answers 200 (md/PublishPlan.md).
# Under IIS the app only starts on its first request, so this is also what
# starts it and runs its migrations.
#
# Env: SITE_URL, TRIES (default 24), every 5 seconds.
set -uo pipefail
TRIES="${TRIES:-24}"

for ((i = 1; i <= TRIES; i++)); do
    if curl --silent --fail --max-time 30 "$SITE_URL/health" > /dev/null; then
        echo "Site is up after $i check(s)."
        exit 0
    fi
    echo "Not up yet ($i/$TRIES)..."
    sleep 5
done

echo "Site didn't answer /health after $TRIES checks."
exit 2
