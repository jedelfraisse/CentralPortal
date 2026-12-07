#!/usr/bin/env bash
# Tell the running site an update is coming (md/PublishPlan.md).
# Every open page shows a countdown banner; the site replies with how many
# people have it open (visitors, members and admins alike), and we wait out
# the warning when that's above 0. Never fails the deploy: an old build or a
# site that's down just means no warning.
#
# The portal's reply also lists every other hosted site (one URL per line
# after the count). The host may run a subdomain as its own process, which
# shares the files but not memory, so each of those is announced to as well.
#
# Env: SITE_URL, FTP_HOST, FTP_USER, FTP_PASS, WARN_SECONDS (default 30)
set -uo pipefail
WARN_SECONDS="${WARN_SECONDS:-30}"

# announce URL: prints the site's reply (empty on failure).
# Proof we're allowed: a one-time token uploaded over FTP to the content root
# (never served), then sent back in a header. The site deletes it once used,
# so each announcement gets a fresh one.
announce() {
    local url="$1" token token_file reply
    token="$(openssl rand -hex 32)"
    token_file="$(mktemp)"
    printf '%s' "$token" > "$token_file"

    if ! curl --silent --show-error --fail --user "$FTP_USER:$FTP_PASS" \
            --upload-file "$token_file" "ftp://$FTP_HOST/update-notice.token" >&2; then
        echo "Couldn't upload the update token for $url." >&2
        rm -f "$token_file"
        return 0
    fi
    rm -f "$token_file"

    # --data "" : IIS refuses a POST with no body (411). -f : an error status
    # prints nothing rather than an HTML error page.
    reply="$(curl --silent --fail --max-time 30 -X POST --data "" \
        -H "X-Update-Token: $token" \
        "$url/maintenance/update-notice?seconds=$WARN_SECONDS" | tr -d '\r')"

    # The site deletes the token when it accepts it; clean up in case it didn't.
    curl --silent --user "$FTP_USER:$FTP_PASS" --quote "DELE update-notice.token" \
        "ftp://$FTP_HOST/" > /dev/null 2>&1 || true

    printf '%s' "$reply"
}

# first_number REPLY: the count on the reply's first line, or nothing.
first_number() {
    local first
    first="$(printf '%s\n' "$1" | head -n 1 | tr -d ' ')"
    [[ "$first" =~ ^[0-9]+$ ]] && printf '%s' "$first"
}

REPLY_TEXT="$(announce "$SITE_URL")"
CONNECTED="$(first_number "$REPLY_TEXT")"

if [[ -z "$CONNECTED" ]]; then
    echo "No answer from the update notice (older build or site down); carrying on."
    exit 0
fi
echo "$SITE_URL: $CONNECTED connected."

while IFS= read -r other; do
    [[ "$other" =~ ^https?:// ]] || continue
    count="$(first_number "$(announce "$other")")"
    if [[ -z "$count" ]]; then
        echo "$other: no answer; carrying on."
    else
        echo "$other: $count connected."
        (( count > CONNECTED )) && CONNECTED="$count"
    fi
done < <(printf '%s\n' "$REPLY_TEXT" | tail -n +2)

if (( CONNECTED > 0 )); then
    echo "Someone is connected; waiting ${WARN_SECONDS}s so they can finish."
    sleep "$WARN_SECONDS"
else
    echo "Nobody is connected; publishing now."
fi
exit 0
