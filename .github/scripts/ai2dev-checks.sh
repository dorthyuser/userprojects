#!/usr/bin/env bash
# The landscape's checks after every deploy (written by AI2Dev). Mandatory: one that fails fails the workflow. They
# look from inside Azure and send no business data:
#   1. Deploy     the deployment stack succeeded, none of its resources failed
#   2. App        each app runs, its functions or workflows loaded
#   3. Key Vault  each app's Key Vault references resolved (read again first: Azure keeps them up to 24 hours)
#   4. Receiver   each receiver reached from Azure's outbound IP, its TLS and its login not refused — the app's own check
#                 (Ai2DevCheck / the ai2dev-check workflow): a GET on the receiver's address, no message
#   5. API Mgmt   the gateway answers with the senders' key (an interface that does not exist: no app is called), and
#                 every interface has its route
#   6. Queue      each asynchronous interface's queue as it needs it; an in-order queue not stopped
# One line per check and interface: in the log and the run's summary.
# Environment: RESOURCE_GROUP, REPO, BRANCH, LANDSCAPE_STACK, API_MANAGEMENT and AI2DEV_NAT_IP (the platform's), FACTS
# (default .github/ai2dev/landscape.json: the landscape's interfaces).
set -uo pipefail
FACTS="${FACTS:-.github/ai2dev/landscape.json}"
NAT_IP="${AI2DEV_NAT_IP:-}"
ARM="https://management.azure.com"
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
ROWS=()
FAILED=0

# A key the checks use: hidden in GitHub's log (the runner takes this line); run elsewhere, nothing is printed
mask() { [[ -n "${GITHUB_ACTIONS:-}" ]] && echo "::add-mask::$1"; return 0; }

row() { # $1 OK | WARN | FAIL, $2 the check, $3 the interface, $4 what was found
  local MARK='✅'
  [[ "$1" == WARN ]] && MARK='⚠️'
  [[ "$1" == FAIL ]] && { MARK='❌'; FAILED=1; }
  ROWS+=("| $MARK $1 | $2 | $3 | ${4//|/\\|} |")
  printf '%-4s  %-10s  %-28s  %s\n' "$1" "$2" "$3" "$4"
}

app_of() { # $1 folder → the app's name (tagged by the Bicep deploy)
  az resource list -g "$RESOURCE_GROUP" --resource-type Microsoft.Web/sites \
    --query "[?tags.\"ai2dev-folder\"=='$1' && tags.\"ai2dev-branch\"=='$BRANCH' && tags.\"ai2dev-repo\"=='$REPO'].name | [0]" -o tsv 2>/dev/null | tr -d '\r'
}

# A receiver's result (the app's check: { name, host, status, error }) → "OK|WARN|FAIL<TAB>what it means"
classify() {
  jq -r --arg ip "${NAT_IP:-its outbound IP}" '
    (.host // "?") as $h | (.error // "") as $e |
    if $e == "not set" then "FAIL\tits address setting is empty"
    elif $e == "not an address" then "FAIL\tits address setting is not an address"
    elif $e == "not checked" then "WARN\t\($h): not checked (no host and port in its address)"
    elif $e == "connected" then "OK\t\($h): its port answers from Azure (its login is the interface client'"'"'s own)"
    elif .status != null then
      if .status == 401 then "FAIL\t\($h): login refused (401) — the password in Key Vault, or the user, is wrong"
      elif .status == 407 then "FAIL\t\($h): a proxy asks for a login (407)"
      elif .status == 403 then "FAIL\t\($h): refused (403) — Azure'"'"'s IP \($ip) is not allowed there, or the user lacks rights"
      elif .status >= 500 then "WARN\t\($h): answers HTTP \(.status) — reachable, but its login could not be judged"
      else "OK\t\($h): reachable from Azure, TLS fine, login not refused (HTTP \(.status))" end
    elif ($e | test("timeout|timedout|connectionerror|connectionrefused|networkunreachable|hostunreachable"; "i")) then
      "FAIL\t\($h): no answer (\($e)) — does its firewall allow Azure'"'"'s IP \($ip), and is the route (VPN) up?"
    elif ($e | test("nameresolution|hostnotfound|trynoagain"; "i")) then "FAIL\t\($h): its name is not known from Azure (\($e)) — private DNS?"
    elif ($e | test("secureconnection|tls|ssl|certificate"; "i")) then "FAIL\t\($h): TLS failed (\($e)) — is its certificate trusted?"
    else "FAIL\t\($h): \($e)" end' <<< "$1"
}

# ── 1. The deploy ────────────────────────────────────────────────────────────────────────────────────────────────────
STACK=$(az stack group show -g "$RESOURCE_GROUP" -n "$LANDSCAPE_STACK" -o json 2>/dev/null || echo '{}')
STATE=$(jq -r '.provisioningState // "missing"' <<< "$STACK")
COUNT=$(jq -r '(.resources // []) | length' <<< "$STACK")
FAILS=$(jq -r '[(.failedResources // [])[] | (.id // "" | split("/") | last)] | join(", ")' <<< "$STACK")
if [[ "${STATE,,}" == succeeded && -z "$FAILS" ]]; then
  row OK "1 Deploy" "the landscape" "stack $LANDSCAPE_STACK succeeded: $COUNT resources"
else
  row FAIL "1 Deploy" "the landscape" "stack $LANDSCAPE_STACK: $STATE${FAILS:+ — failed: $FAILS}"
fi

mapfile -t ITEMS < <(jq -c '.interfaces[]' "$FACTS")
NAMESPACE=$(az resource list -g "$RESOURCE_GROUP" --resource-type Microsoft.ServiceBus/namespaces \
  --query "[?tags.\"ai2dev-branch\"=='$BRANCH' && tags.\"ai2dev-repo\"=='$REPO'].name | [0]" -o tsv 2>/dev/null | tr -d '\r')

for ITEM in "${ITEMS[@]}"; do
  FOLDER=$(jq -r .folder <<< "$ITEM")
  NAME=$(jq -r .interface <<< "$ITEM")
  TARGET=$(jq -r .target <<< "$ITEM")
  APP=$(app_of "$FOLDER")
  if [[ -z "$APP" ]]; then
    row FAIL "2 App" "$NAME" "no app tagged with the folder $FOLDER"
    continue
  fi
  SITE_ID=$(az resource show -g "$RESOURCE_GROUP" -n "$APP" --resource-type Microsoft.Web/sites --query id -o tsv | tr -d '\r')
  HOST=$(az resource show --ids "$SITE_ID" --query properties.defaultHostName -o tsv | tr -d '\r')

  # ── 2. The app runs, its functions or workflows loaded (a new app's host takes a while: asked again) ───────────────
  SITE_STATE=$(az resource show --ids "$SITE_ID" --query properties.state -o tsv | tr -d '\r')
  if [[ "$TARGET" == logicApps ]]; then
    WANT=$(jq -r '[.workflow, "ai2dev-check"] | map(select(. != null)) | join(" ")' <<< "$ITEM")
    for TRY in $(seq 1 18); do
      LOADED=$(az rest --method get --url "$ARM$SITE_ID/hostruntime/runtime/webhooks/workflow/api/management/workflows?api-version=2018-11-01" \
        --query "[].name" -o tsv 2>/dev/null | tr -d '\r' | tr '\n' ' ')
      MISSING=""; for W in $WANT; do [[ " $LOADED " == *" $W "* ]] || MISSING+=" $W"; done
      [[ -z "$MISSING" ]] && break
      sleep 10
    done
    if [[ "$SITE_STATE" == Running && -z "$MISSING" ]]; then row OK "2 App" "$NAME" "Logic App $APP running; workflows: ${LOADED% }"
    else row FAIL "2 App" "$NAME" "Logic App $APP: ${SITE_STATE:-unknown}${MISSING:+; workflows not loaded:$MISSING}"; fi
  else
    for TRY in $(seq 1 18); do
      LOADED=$(az functionapp function list -g "$RESOURCE_GROUP" -n "$APP" --query "[].name" -o tsv 2>/dev/null | tr -d '\r' | sed 's#.*/##' | tr '\n' ' ')
      [[ " $LOADED " == *" Ai2DevCheck "* ]] && break
      sleep 10
    done
    COUNT=$(wc -w <<< "$LOADED" | tr -d ' ')
    if [[ "$SITE_STATE" == Running && " $LOADED " == *" Ai2DevCheck "* && "$COUNT" -gt 1 ]]; then
      row OK "2 App" "$NAME" "Function app $APP running; $((COUNT - 1)) functions of the interface (+ Ai2DevCheck)"
    else
      row FAIL "2 App" "$NAME" "Function app $APP: ${SITE_STATE:-unknown}; functions loaded: ${LOADED:-none}"
    fi
  fi

  # ── 3. Key Vault references: read again, then each one resolved ────────────────────────────────────────────────────
  az rest --method post --url "$ARM$SITE_ID/config/configreferences/appsettings/refresh?api-version=2022-03-01" -o none 2>/dev/null || true
  BAD=""; TOTAL=0
  for TRY in $(seq 1 12); do
    az rest --method get --url "$ARM$SITE_ID/config/configreferences/appsettings?api-version=2023-12-01" -o json > "$WORK/refs.json" 2>/dev/null || echo '{"value":[]}' > "$WORK/refs.json"
    TOTAL=$(jq '[.value[] | select((.properties.reference // "") | test("^@Microsoft.KeyVault"; "i"))] | length' "$WORK/refs.json")
    BAD=$(jq -r '[.value[] | select((.properties.reference // "") | test("^@Microsoft.KeyVault"; "i"))
      | select(((.properties.status // "") | ascii_downcase) != "resolved")
      | "\(.name | split("/") | last): \(.properties.status // "unknown")"] | join(", ")' "$WORK/refs.json")
    [[ -z "$BAD" ]] && break
    sleep 10
  done
  if [[ "$TOTAL" == 0 ]]; then row OK "3 Key Vault" "$NAME" "no Key Vault references"
  elif [[ -z "$BAD" ]]; then row OK "3 Key Vault" "$NAME" "$TOTAL reference(s) resolved, read again now"
  else row FAIL "3 Key Vault" "$NAME" "not resolved: $BAD (the secret in Key Vault, or the app's role on it)"; fi

  # ── 4. The receivers, from inside Azure (the app's check) ──────────────────────────────────────────────────────────
  if [[ "$(jq -r '.checkTargets // 0' <<< "$ITEM")" == 0 ]]; then
    row OK "4 Receiver" "$NAME" "no receiver with an address to check"
  else
    ANSWER=""
    if [[ "$TARGET" == logicApps ]]; then
      for TRY in $(seq 1 12); do
        URL=$(az rest --method post --url "$ARM$SITE_ID/hostruntime/runtime/webhooks/workflow/api/management/workflows/ai2dev-check/triggers/manual/listCallbackUrl?api-version=2018-11-01" \
          --query value -o tsv 2>/dev/null | tr -d '\r')
        [[ -n "$URL" ]] && ANSWER=$(curl -s --max-time 120 "$URL") && jq -e 'type == "array"' <<< "$ANSWER" >/dev/null 2>&1 && break
        ANSWER=""; sleep 10
      done
    else
      KEY=$(az functionapp keys list -g "$RESOURCE_GROUP" -n "$APP" --query functionKeys.default -o tsv 2>/dev/null | tr -d '\r')
      mask "$KEY"
      PREFIX=$(jq -r '.routePrefix // "api"' <<< "$ITEM")
      for TRY in $(seq 1 12); do
        ANSWER=$(curl -s --max-time 120 -H "x-functions-key: $KEY" "https://$HOST/${PREFIX:+$PREFIX/}ai2dev/check")
        jq -e 'type == "array"' <<< "$ANSWER" >/dev/null 2>&1 && break
        ANSWER=""; sleep 10
      done
    fi
    if [[ -z "$ANSWER" ]]; then
      row FAIL "4 Receiver" "$NAME" "the app's check did not answer (is the app running?)"
    else
      mapfile -t RESULTS < <(jq -c '.[]' <<< "$ANSWER")
      for RESULT in "${RESULTS[@]}"; do
        LINE=$(classify "$RESULT")
        row "${LINE%%$'\t'*}" "4 Receiver" "$NAME / $(jq -r .name <<< "$RESULT")" "${LINE#*$'\t'}"
      done
    fi
  fi

  # ── 6. The asynchronous interface's queue ──────────────────────────────────────────────────────────────────────────
  QUEUE=$(jq -r '.queue // empty' <<< "$ITEM")
  if [[ -n "$QUEUE" ]]; then
    Q=$(az servicebus queue show -g "$RESOURCE_GROUP" --namespace-name "$NAMESPACE" -n "$QUEUE" -o json 2>/dev/null || echo '{}')
    WANT_SESSIONS=$(jq -r '.sessions' <<< "$ITEM")
    Q_STATUS=$(jq -r '.status // "missing"' <<< "$Q")
    SESSIONS=$(jq -r '.requiresSession // "?"' <<< "$Q")
    DUPLICATES=$(jq -r '.requiresDuplicateDetection // "?"' <<< "$Q")
    DEAD=$(jq -r '.countDetails.deadLetterMessageCount // 0' <<< "$Q")
    if [[ "$Q_STATUS" != Active || "$SESSIONS" != "$WANT_SESSIONS" || "$DUPLICATES" != true ]]; then
      row FAIL "6 Queue" "$NAME" "$NAMESPACE/$QUEUE: $Q_STATUS, sessions $SESSIONS (needs $WANT_SESSIONS), duplicate detection $DUPLICATES"
    elif [[ "$(jq -r '.inOrder // false' <<< "$ITEM")" == true ]]; then
      MASTER=$(az functionapp keys list -g "$RESOURCE_GROUP" -n "$APP" --query masterKey -o tsv 2>/dev/null | tr -d '\r')
      mask "$MASTER"
      PREFIX=$(jq -r '.routePrefix // "api"' <<< "$ITEM")
      STATUS=$(curl -s --max-time 60 -H "x-functions-key: $MASTER" "https://$HOST/${PREFIX:+$PREFIX/}inorder-queue/status")
      IN_ORDER=$(jq -r '(.state // .State // "unknown") | ascii_downcase' <<< "$STATUS" 2>/dev/null || echo unknown)
      if [[ "$IN_ORDER" == stopped ]]; then
        row FAIL "6 Queue" "$NAME" "in-order queue $QUEUE STOPPED: $(jq -r '.message // .Message // ""' <<< "$STATUS") — release it (README)"
      elif [[ "$IN_ORDER" == unknown ]]; then
        row WARN "6 Queue" "$NAME" "$NAMESPACE/$QUEUE as needed (sessions, duplicate detection); its in-order status did not answer"
      else
        row OK "6 Queue" "$NAME" "$NAMESPACE/$QUEUE: sessions, duplicate detection; in order: $IN_ORDER$([[ "$DEAD" != 0 ]] && echo ", dead letters: $DEAD")"
      fi
    else
      row OK "6 Queue" "$NAME" "$NAMESPACE/$QUEUE: duplicate detection on$([[ "$DEAD" != 0 ]] && echo ", dead letters: $DEAD")"
    fi
  fi
done

# ── 5. API Management ────────────────────────────────────────────────────────────────────────────────────────────────
if [[ -n "${API_MANAGEMENT:-}" && "$(jq '[.apis // [] | .[]] | length' "$FACTS")" != 0 ]]; then
  APIM_ID=$(az apim show -g "$RESOURCE_GROUP" -n "$API_MANAGEMENT" --query id -o tsv 2>/dev/null | tr -d '\r')
  GATEWAY=$(az apim show -g "$RESOURCE_GROUP" -n "$API_MANAGEMENT" --query gatewayUrl -o tsv 2>/dev/null | tr -d '\r')
  KEY=$(az rest --method post --url "$ARM$APIM_ID/subscriptions/ai2dev-pipo-senders/listSecrets?api-version=2022-08-01" --query primaryKey -o tsv 2>/dev/null | tr -d '\r')
  mask "$KEY"
  mapfile -t APIS < <(jq -c '.apis[]' "$FACTS")
  for API in "${APIS[@]}"; do
    ID=$(jq -r .id <<< "$API"); P=$(jq -r .path <<< "$API")
    CODE=$(curl -s -o "$WORK/apim.txt" -w '%{http_code}' --max-time 60 -X POST -H "Ocp-Apim-Subscription-Key: $KEY" \
      -H 'Content-Type: text/xml; charset=utf-8' --data '<check/>' "$GATEWAY$P?interface=ai2dev-check-no-such-interface")
    if grep -q 'No such interface' "$WORK/apim.txt"; then
      row OK "5 API Mgmt" "$ID" "$GATEWAY$P answers with the senders' key (an unknown interface: no app called)"
    elif [[ "$CODE" == 401 ]]; then row FAIL "5 API Mgmt" "$ID" "the senders' key (subscription ai2dev-pipo-senders) was refused"
    else row FAIL "5 API Mgmt" "$ID" "$GATEWAY$P answered HTTP $CODE: the API or its policy is not wired"; fi
    # The policy as raw XML, into a file: not JSON, so az rest only passes it through (on Windows it cannot print it)
    rm -f "$WORK/policy.xml"
    az rest --method get --url "$ARM$APIM_ID/apis/$ID/policies/policy?api-version=2022-08-01&format=rawxml" --output-file "$WORK/policy.xml" 2>/dev/null || true
    POLICY=$(cat "$WORK/policy.xml" 2>/dev/null || true)
    for IFACE in $(jq -r --arg id "$ID" '.interfaces[] | select(.api == $id) | .interface' "$FACTS"); do
      if grep -Eq "(&quot;|\")$IFACE(&quot;|\")" <<< "$POLICY"; then row OK "5 API Mgmt" "$IFACE" "routed ($ID)"
      else row FAIL "5 API Mgmt" "$IFACE" "no route in $ID's policy (the API Management job did not wire it)"; fi
    done
  done
fi

{
  echo "## AI2Dev checks after the deploy"
  echo
  echo "| Result | Check | Interface | What was found |"
  echo "|---|---|---|---|"
  printf '%s\n' "${ROWS[@]}"
  echo
  [[ "$FAILED" == 1 ]] && echo "**A check failed**: the landscape is deployed but not ready — the line above says what to fix." \
    || echo "Every check passed."
} >> "${GITHUB_STEP_SUMMARY:-/dev/null}"
[[ "$FAILED" == 1 ]] && echo "::error::A check failed: the run's summary says which and why"
exit "$FAILED"
