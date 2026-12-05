#!/usr/bin/env bash
# Tell the running site an update is coming (md/PublishPlan.md).
# Every open page shows a countdown banner; the site replies with how many
# signed-in non-admin users are connected, and we only wait out the warning
# when that's above 0. Never fails the deploy: an old build or a site that's
# down just means no warning.
#
# Env: SITE_URL, FTP_HOST, FTP_USER, FTP_PASS, WARN_SECONDS (default 60)
set -uo pipefail
WARN_SECONDS="${WARN_SECONDS:-60}"

# Proof we're allowed: a one-time token uploaded over FTP to the content root
# (never served), then sent back in a header. The site deletes it once used.
TOKEN="$(openssl rand -hex 32)"
TOKEN_FILE="$(mktemp)"
printf '%s' "$TOKEN" > "$TOKEN_FILE"

if ! curl --silent --show-error --fail --user "$FTP_USER:$FTP_PASS" \
        --upload-file "$TOKEN_FILE" "ftp://$FTP_HOST/update-notice.token"; then
    echo "Couldn't upload the update token; publishing without a warning."
    rm -f "$TOKEN_FILE"
    exit 0
fi
rm -f "$TOKEN_FILE"

# --data "" : IIS refuses a POST with no body (411). -f : an error status
# prints nothing rather than an HTML error page.
OTHERS="$(curl --silent --fail --max-time 30 -X POST --data "" \
    -H "X-Update-Token: $TOKEN" \
    "$SITE_URL/maintenance/update-notice?seconds=$WARN_SECONDS" | tr -d '\r\n ')"

# The site deletes the token when it accepts it; clean up in case it didn't.
curl --silent --user "$FTP_USER:$FTP_PASS" --quote "DELE update-notice.token" \
    "ftp://$FTP_HOST/" > /dev/null 2>&1 || true

if [[ ! "$OTHERS" =~ ^[0-9]+$ ]]; then
    echo "No answer from the update notice (older build or site down); carrying on."
elif (( OTHERS > 0 )); then
    echo "$OTHERS signed-in user(s) connected; waiting ${WARN_SECONDS}s so they can finish."
    sleep "$WARN_SECONDS"
else
    echo "Nobody signed in is connected; publishing now."
fi
exit 0
