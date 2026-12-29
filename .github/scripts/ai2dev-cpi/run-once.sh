#!/usr/bin/env bash
# A flow on CPI's Run Once timer runs once each time it is deployed (written by AI2Dev): this calls it, with the app's
# admin key, after its code was deployed.
#   run-once.sh <folder> <route>
# Environment: RESOURCE_GROUP, REPO, BRANCH.
set -euo pipefail
cd "${GITHUB_WORKSPACE:-$(pwd)}"
source .github/scripts/ai2dev-cpi/lib.sh
FOLDER="$1"; ROUTE="$2"
APP=$(app_of "$FOLDER")
[[ -n "$APP" ]] || { echo "::error::No app of this branch is tagged with the folder $FOLDER"; exit 1; }
HOST=$(az functionapp show -g "$RESOURCE_GROUP" -n "$APP" --query properties.defaultHostName -o tsv 2>/dev/null | tr -d '\r')
[[ -n "$HOST" ]] || HOST=$(az resource show -g "$RESOURCE_GROUP" -n "$APP" --resource-type Microsoft.Web/sites --query properties.defaultHostName -o tsv | tr -d '\r')
KEY=$(key_of "$APP" masterKey) || { echo "::error::$APP gave no admin key"; exit 1; }
mask "$KEY"
CONFIG=$(mktemp); trap 'rm -f "$CONFIG"' EXIT
printf 'header = "x-functions-key: %s"\n' "$KEY" > "$CONFIG"
# The host is still starting (404, 502, 503) when nothing ran yet: only then is it called again — never after an answer
# of the flow, so it runs once
for TRY in $(seq 1 18); do
  CODE=$(curl -s -o /dev/null -w '%{http_code}' --connect-timeout 20 --max-time 240 -X POST -d '' -K "$CONFIG" "https://$HOST/$ROUTE" || true)
  case "$CODE" in 404|502|503) sleep 10 ;; *) break ;; esac
done
case "$CODE" in
  2*) echo "$FOLDER ran once (HTTP $CODE)"; echo "- **$FOLDER**: ran once" >> "${GITHUB_STEP_SUMMARY:-/dev/null}" ;;
  000|504) echo "::warning::$FOLDER was started and is still running after 4 minutes: Application Insights ($APP) shows how it ends" ;;
  *)
    # Its deploy counts as not done: the next run of the workflow deploys the flow again and calls it again
    az deployment group delete -g "$RESOURCE_GROUP" -n "ai2dev-code-$APP" -o none 2>/dev/null || true
    echo "::error::$FOLDER was called once after its deploy and answered HTTP $CODE: Application Insights ($APP) shows why. Correct the cause (a secret or an address, for example), then run the workflow again: Actions → this run → Re-run all jobs. It deploys the flow and calls it again"
    exit 1 ;;
esac
