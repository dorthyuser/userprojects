# A deployment stack's progress, resource by resource, as Terraform shows it (written by AI2Dev): the stack is started
# with --no-wait, then watch_stack prints each resource as Azure works on it — creating, done ✓, FAILED ✗ — with the time
# since the start, and a line each minute while nothing changes (API Management is the slowest). Sourced by
# setup/azure-setup.sh and the workflow's deploy step.
#   OLD=$(stack_deployment RG STACK); az stack group create … --no-wait; watch_stack RG STACK "$OLD"
# watch_stack returns 0 when the stack succeeded; otherwise it prints Azure's error and returns 1.

ai2dev_elapsed() { # $1 start (seconds since 1970) → "42s" or "3m 05s"
  local S=$(( $(date +%s) - $1 ))
  if (( S >= 60 )); then printf '%dm %02ds' $((S / 60)) $((S % 60)); else printf '%ds' "$S"; fi
}

stack_deployment() { # $1 resource group, $2 stack → the ID of its current deployment, or nothing
  az stack group show -g "$1" -n "$2" --query deploymentId -o tsv 2>/dev/null | tr -d '\r' || true
}

watch_stack() { # $1 resource group, $2 stack, $3 the deployment before this one (nothing for a new stack)
  local RG="$1" STACK="$2" OLD="${3:-}" START LAST NOW DEP STATE SEEN="|" KEY WORD TYPE NAME PSTATE
  START=$(date +%s); LAST=$START
  echo "   (resource by resource; Azure reports every few seconds)"
  while true; do
    sleep 8
    STATE=$(az stack group show -g "$RG" -n "$STACK" --query provisioningState -o tsv 2>/dev/null | tr -d '\r' || true)
    DEP=$(stack_deployment "$RG" "$STACK")
    # Until Azure has started this run's deployment, the stack still shows the previous one
    if [[ -n "$DEP" && "$DEP" != "$OLD" ]]; then
      while IFS=$'\t' read -r TYPE NAME PSTATE; do
        [[ -z "$NAME" ]] && continue
        KEY="$TYPE/$NAME=$PSTATE"
        [[ "$SEEN" == *"|$KEY|"* ]] && continue
        SEEN+="$KEY|"; LAST=$(date +%s)
        case "$PSTATE" in
          Succeeded) WORD='done ✓' ;;
          Failed) WORD='FAILED ✗' ;;
          *) WORD='creating' ;;
        esac
        printf '   %-9s %-30s %-40s (%s)\n' "$WORD" "${TYPE##*/}" "${NAME##*/}" "$(ai2dev_elapsed "$START")"
      done < <(az deployment operation group list -g "$RG" -n "${DEP##*/}" \
        --query "[?properties.targetResource].[properties.targetResource.resourceType, properties.targetResource.resourceName, properties.provisioningState]" \
        -o tsv 2>/dev/null | tr -d '\r' || true)
    fi
    # The stack's own state is this run's as soon as Azure accepted it (a failure before any deployment included)
    case "${STATE,,}" in
      succeeded) echo "   The stack $STACK: succeeded ($(ai2dev_elapsed "$START"))"; return 0 ;;
      failed|canceled)
        echo "   The stack $STACK: $STATE ($(ai2dev_elapsed "$START"))"
        az stack group show -g "$RG" -n "$STACK" --query error -o json 2>/dev/null || true
        return 1 ;;
    esac
    NOW=$(date +%s)
    if (( NOW - LAST >= 60 )); then
      echo "   … still working ($(ai2dev_elapsed "$START"))${STACK_SLOW_NOTE:+: $STACK_SLOW_NOTE}"
      LAST=$NOW
    fi
  done
}
