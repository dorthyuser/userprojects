#!/usr/bin/env bash
# The flows that call other flows of this branch (CPI's ProcessDirect), connected (written by AI2Dev): each calling flow
# has a key in its app settings (infra/main.bicep makes it); this gives the called flow's app the same key, as its
# function key "ai2dev-flows". The key never shows in a log. Environment: RESOURCE_GROUP, REPO, BRANCH, FACTS (the flows).
set -euo pipefail
cd "${GITHUB_WORKSPACE:-$(pwd)}"
source .github/scripts/ai2dev-cpi/lib.sh
FACTS="${FACTS:-.github/ai2dev/cpi-flows.json}"
WORK=$(mktemp -d); chmod 700 "$WORK"
trap 'rm -rf "$WORK"' EXIT
FAILED=0
while IFS=$'\t' read -r CALLED CALLING; do
  APP=$(app_of "$CALLED"); FROM=$(app_of "$CALLING")
  [[ -n "$APP" && -n "$FROM" ]] || { echo "::error::$CALLING calls $CALLED: one of them has no app"; FAILED=1; continue; }
  KEY=$(az functionapp config appsettings list -g "$RESOURCE_GROUP" -n "$FROM" --query "[?name=='AI2DEV_FLOW_KEY'].value | [0]" -o tsv | tr -d '\r')
  [[ -n "$KEY" ]] || { echo "::error::$CALLING has no key for the flows it calls"; FAILED=1; continue; }
  mask "$KEY"
  ID=$(az resource show -g "$RESOURCE_GROUP" -n "$APP" --resource-type Microsoft.Web/sites --query id -o tsv | tr -d '\r')
  printf '%s' "$KEY" | jq -Rs '{properties: {name: "ai2dev-flows", value: .}}' > "$WORK/key.json"
  # A new app's host takes a moment before it takes a key: asked again
  DONE=""
  for TRY in $(seq 1 12); do
    if az rest --method put --url "$ARM$ID/host/default/functionKeys/ai2dev-flows?api-version=2023-12-01" --body "@$WORK/key.json" -o none 2>"$WORK/err.txt"; then DONE=1; break; fi
    sleep 10
  done
  rm -f "$WORK/key.json"
  if [[ -n "$DONE" ]]; then echo "$CALLING can call $CALLED"
  else echo "::error::$CALLED did not take the key of the flows that call it: $(head -c 300 "$WORK/err.txt")"; FAILED=1; fi
done < <(jq -r '[.flows[] | .folder as $from | .links[]? | select(.folder != null) | [.folder, $from]] | unique_by(.[0]) | .[] | @tsv' "$FACTS" | tr -d '\r')
exit "$FAILED"
