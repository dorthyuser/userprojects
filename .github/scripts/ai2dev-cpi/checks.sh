#!/usr/bin/env bash
# The flows' checks after every deploy (written by AI2Dev). Mandatory: one that fails fails the workflow. They look
# from inside Azure and send no business data:
#   1 Deploy      the Azure resources are deployed
#   2 App         each app runs, its functions loaded
#   3 Systems     each system reached from Azure, its TLS fine; an OAuth2 credential gets a token — the
#                 app's own check (Ai2DevCheck): no message is sent
#   4 Flows       each flow called by another flow answers with the key the calling flow has
# One line per check and flow: in the log and the run's summary.
# Environment: RESOURCE_GROUP, REPO, BRANCH, DEPLOYMENT, FACTS (the flows).
set -uo pipefail
cd "${GITHUB_WORKSPACE:-$(pwd)}"
source .github/scripts/ai2dev-cpi/lib.sh
FACTS="${FACTS:-.github/ai2dev/cpi-flows.json}"
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
ROWS=()
ADDRESSES=()
FAILED=0

row() { # $1 OK | WARN | FAIL, $2 the check, $3 the flow, $4 what was found
  local MARK='✅'
  [[ "$1" == WARN ]] && MARK='⚠️'
  [[ "$1" == FAIL ]] && { MARK='❌'; FAILED=1; }
  ROWS+=("| $MARK $1 | $2 | ${3//|/\\|} | ${4//|/\\|} |")
  printf '%-4s  %-11s  %-40s  %s\n' "$1" "$2" "$3" "$4"
}

# A result of the app's check ({ kind, name, host, status, error }) → "OK|WARN|FAIL<TAB>what it means"
classify() {
  jq -r '
    (.host // "?") as $h | (.error // "") as $e |
    if .kind == "flow" then
      if .status == 200 then "OK\t\($h): the called flow answers with this flow'"'"'s key"
      elif .status == 401 or .status == 403 then "FAIL\t\($h): the called flow refused the key (\(.status)): run the workflow again, it sets the key anew"
      elif .status != null then "FAIL\t\($h): the called flow'"'"'s app answers HTTP \(.status)"
      else "FAIL\t\($h): the called flow'"'"'s app does not answer (\($e))" end
    elif .kind == "token" then
      if $e == "not set" then "FAIL\tits token address, client ID or client secret is empty"
      elif .status != null and .status >= 200 and .status < 300 then "OK\t\($h): the token service gave a token"
      elif .status == 400 or .status == 401 or .status == 403 then "FAIL\t\($h): the token service refused the client (HTTP \(.status)): the client ID, the client secret, or the scope"
      elif .status != null then "WARN\t\($h): the token service answers HTTP \(.status)"
      else "FAIL\t\($h): the token service does not answer (\($e))" end
    elif .status != null then
      if .status == 407 then "FAIL\t\($h): a proxy asks for a login (407)"
      elif .status == 403 then "WARN\t\($h): answers 403 without a login: normal for many systems, or Azure'"'"'s address is not allowed there"
      elif .status >= 500 then "WARN\t\($h): reachable, but answers HTTP \(.status)"
      else "OK\t\($h): reachable from Azure (HTTP \(.status))" end
    elif ($e | test("timeout|timedout|connectionerror|connectionrefused|networkunreachable|hostunreachable"; "i")) then
      "FAIL\t\($h): no answer (\($e)): does its firewall allow calls from Azure?"
    elif ($e | test("nameresolution|hostnotfound|trynoagain"; "i")) then "FAIL\t\($h): its name is not known from Azure (\($e)): is it a private address?"
    elif ($e | test("secureconnection|tls|ssl|certificate"; "i")) then "FAIL\t\($h): TLS failed (\($e)): is its certificate trusted?"
    else "FAIL\t\($h): \($e)" end' <<< "$1" | tr -d '\r'
}

# ── 1. The deploy ────────────────────────────────────────────────────────────────────────────────────────────────────
DEPLOY=$(az deployment group show -g "$RESOURCE_GROUP" -n "$DEPLOYMENT" --query properties.provisioningState -o tsv 2>/dev/null | tr -d '\r')
if [[ "$DEPLOY" == Succeeded ]]; then row OK "1 Deploy" "all flows" "the Azure resources in $RESOURCE_GROUP are deployed"
else row FAIL "1 Deploy" "all flows" "the deployment $DEPLOYMENT in $RESOURCE_GROUP: ${DEPLOY:-missing}"; fi

mapfile -t ITEMS < <(jq -c '.flows[]' "$FACTS" | tr -d '\r')
for ITEM in "${ITEMS[@]}"; do
  FOLDER=$(jq -r .folder <<< "$ITEM" | tr -d '\r')
  NAME=$(jq -r .flowName <<< "$ITEM" | tr -d '\r')
  APP=$(app_of "$FOLDER")
  if [[ -z "$APP" ]]; then row FAIL "2 App" "$NAME" "no app tagged with the folder $FOLDER"; continue; fi
  SITE=$(az resource show -g "$RESOURCE_GROUP" -n "$APP" --resource-type Microsoft.Web/sites --query "{id: id, host: properties.defaultHostName, state: properties.state}" -o json)
  SITE_ID=$(jq -r .id <<< "$SITE" | tr -d '\r'); HOST=$(jq -r .host <<< "$SITE" | tr -d '\r'); SITE_STATE=$(jq -r .state <<< "$SITE" | tr -d '\r')

  # ── 2. The app runs, its functions loaded (a new app's host takes a while: asked again) ────────────────────────────
  for TRY in $(seq 1 18); do
    LOADED=$(functions_of "$APP")
    [[ " $LOADED " == *" Ai2DevCheck "* ]] && break
    sleep 10
  done
  COUNT=$(wc -w <<< "$LOADED" | tr -d ' ')
  RUNS=""
  if [[ "$SITE_STATE" == Running && " $LOADED " == *" Ai2DevCheck "* && "$COUNT" -gt 1 ]]; then
    RUNS=1
    row OK "2 App" "$NAME" "$APP runs, its functions loaded"
  else
    row FAIL "2 App" "$NAME" "$APP: ${SITE_STATE:-unknown}; functions loaded: ${LOADED:-none} (a missing setting stops the app at its start: Application Insights names it)"
  fi

  # ── 3 and 4. The systems and the flows it calls, from inside Azure (the app's check) ───────────────────────────────
  if [[ "$(jq -r '.checkTargets // 0' <<< "$ITEM" | tr -d '\r')" == 0 ]]; then
    row OK "3 Systems" "$NAME" "no fixed address to check"
  elif [[ -n "$RUNS" ]]; then
    ANSWER=""
    KEY=$(key_of "$APP" functionKeys.default || true)
    mask "$KEY"
    printf 'header = "x-functions-key: %s"\n' "$KEY" > "$WORK/curl.txt"
    for TRY in $(seq 1 12); do
      ANSWER=$(curl -s --max-time 120 -K "$WORK/curl.txt" "https://$HOST/ai2dev/check")
      jq -e 'type == "array"' <<< "$ANSWER" >/dev/null 2>&1 && break
      ANSWER=""; sleep 10
    done
    rm -f "$WORK/curl.txt"
    if [[ -z "$ANSWER" ]]; then row FAIL "3 Systems" "$NAME" "the app's check did not answer"
    else
      mapfile -t RESULTS < <(jq -c '.[]' <<< "$ANSWER" | tr -d '\r')
      (( ${#RESULTS[@]} )) || row OK "3 Systems" "$NAME" "no web address in its settings"
      for RESULT in "${RESULTS[@]}"; do
        LINE=$(classify "$RESULT")
        CHECK="3 Systems"; [[ "$(jq -r .kind <<< "$RESULT" | tr -d '\r')" == flow ]] && CHECK="4 Flows"
        row "${LINE%%$'\t'*}" "$CHECK" "$NAME / $(jq -r .name <<< "$RESULT" | tr -d '\r')" "${LINE#*$'\t'}"
      done
    fi
  fi
  while IFS= read -r ADDRESS; do
    [[ -n "$ADDRESS" ]] && row WARN "4 Flows" "$NAME" "calls the flow on $ADDRESS, which is not on this branch: commit it to this branch too"
  done < <(jq -r '.links[]? | select(.folder == null) | .address' <<< "$ITEM" | tr -d '\r')

  case "$(jq -r .trigger.kind <<< "$ITEM" | tr -d '\r')" in
    http) ADDRESSES+=("| $NAME | \`https://$HOST/$(jq -r .trigger.route <<< "$ITEM" | tr -d '\r')\` |") ;;
    processdirect) ADDRESSES+=("| $NAME | called by other flows (ProcessDirect) |") ;;
    once) ADDRESSES+=("| $NAME | runs once after each deploy of its code |") ;;
    timer) ADDRESSES+=("| $NAME | runs on its schedule: $(jq -r '.trigger.text // .trigger.schedule' <<< "$ITEM" | tr -d '\r') |") ;;
  esac
done

{
  echo "## The checks after the deploy"
  echo
  echo "| Result | Check | Flow | What was found |"
  echo "|---|---|---|---|"
  printf '%s\n' "${ROWS[@]}"
  echo
  [[ "$FAILED" == 1 ]] && echo "**A check failed**: the flows are deployed but not ready. The line above says what to fix." \
    || echo "Every check passed."
  if (( ${#ADDRESSES[@]} )); then
    echo
    echo "## Where the flows are"
    echo
    echo "| Flow | Address |"
    echo "|---|---|"
    printf '%s\n' "${ADDRESSES[@]}"
    echo
    echo "The senders call the address with the app's function key in the header \`x-functions-key\` (DEPLOY.md, step 3)."
  fi
} >> "${GITHUB_STEP_SUMMARY:-/dev/null}"
[[ "$FAILED" == 1 ]] && echo "::error::A check failed: the run's summary says which and why"
exit "$FAILED"
