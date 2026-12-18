#!/usr/bin/env bash
# API Management in front of the SAP PI/PO interfaces of PO1_export_20261216 (written by AI2Dev): PI/PO's addresses, with API Management's host,
# go to the interfaces' Functions and Logic Apps. Run by the workflow after the interfaces' jobs; their app names come in
# the environment. Keys and signatures become secret named values: none reaches a policy or this log.
set -euo pipefail
if [[ -z "${API_MANAGEMENT:-}" ]]; then
  echo "::notice::No API Management (apiManagementName is empty in setup/platform.bicepparam): the interfaces are called at their own addresses"
  exit 0
fi
APIM_ID=$(az apim show -g "$RESOURCE_GROUP" -n "$API_MANAGEMENT" --query id -o tsv | tr -d '\r')
GATEWAY=$(az apim show -g "$RESOURCE_GROUP" -n "$API_MANAGEMENT" --query gatewayUrl -o tsv | tr -d '\r'); GATEWAY=${GATEWAY#https://}
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT

# Each interface's app: the one its deploy tagged with this repository, branch and folder (no job output carries its
# name — GitHub drops outputs holding a secret's value)
app_of() { # $1 folder → the app's name, or nothing
  az resource list -g "$RESOURCE_GROUP" --resource-type Microsoft.Web/sites \
    --query "[?tags.\"ai2dev-folder\"=='$1' && tags.\"ai2dev-branch\"=='$BRANCH' && tags.\"ai2dev-repo\"=='$REPO'].name | [0]" -o tsv | tr -d '\r'
}
APP_SI_CUSTOMERLOOKUP_OUT=$(app_of 'SI_CustomerLookup_Out')
APP_SI_PRICEUPDATE_OUT=$(app_of 'SI_PriceUpdate_Out')

named_value() { # $1 id, $2 value (secret)
  echo "::add-mask::$2"
  if az apim nv show -g "$RESOURCE_GROUP" --service-name "$API_MANAGEMENT" --named-value-id "$1" -o none 2>/dev/null; then
    az apim nv update -g "$RESOURCE_GROUP" --service-name "$API_MANAGEMENT" --named-value-id "$1" --value "$2" --secret true -o none
  else
    az apim nv create -g "$RESOURCE_GROUP" --service-name "$API_MANAGEMENT" --named-value-id "$1" --display-name "$1" --value "$2" --secret true -o none
  fi
}

WHEN_pi_plain=""

# SI_CustomerLookup_Out: PI/PO plain HTTP adapter → Logic App (workflow SI_CustomerLookup_Out, trigger manual)
if [[ -n "${APP_SI_CUSTOMERLOOKUP_OUT:-}" ]]; then
  SITE_ID=$(az logicapp show -g "$RESOURCE_GROUP" -n "$APP_SI_CUSTOMERLOOKUP_OUT" --query id -o tsv | tr -d '\r')
  # A Logic App just deployed takes a while to start its workflows: its trigger address is asked for again
  CALLBACK=""
  for TRY in $(seq 1 18); do
    CALLBACK=$(az rest --method post --url "https://management.azure.com$SITE_ID/hostruntime/runtime/webhooks/workflow/api/management/workflows/SI_CustomerLookup_Out/triggers/manual/listCallbackUrl?api-version=2018-11-01" -o json 2>/dev/null) && break
    CALLBACK=""
    sleep 10
  done
  SIG=$(jq -r '.queries.sig // empty' <<< "$CALLBACK" 2>/dev/null || true)
  BASE=$(jq -r '.basePath // empty' <<< "$CALLBACK" 2>/dev/null || true)
  if [[ -z "$SIG" || -z "$BASE" ]]; then
    echo "::warning::SI_CustomerLookup_Out: the Logic App's workflow did not answer for 3 minutes (its host status: Logic App → Diagnose and solve problems), so its route is left as it was — run this job again once it runs"
    KEEP_pi_plain=1
  else
    named_value ai2dev-si-customerlookup-out-sig "$SIG"
    LA_HOST=${BASE#https://}; LA_HOST=${LA_HOST%%/*}
    LA_PATH="/${BASE#https://*/}"
    QUERY=""
    for Q in $(jq -r '.queries | to_entries[] | select(.key != "sig") | @base64' <<< "$CALLBACK"); do
      NAME=$(base64 -d <<< "$Q" | jq -r .key); VALUE=$(base64 -d <<< "$Q" | jq -r .value)
      QUERY+="<set-query-parameter name=\"$NAME\" exists-action=\"override\"><value>$VALUE</value></set-query-parameter>"
    done
    WHEN_pi_plain+='<when condition="@(context.Request.Url.Query.GetValueOrDefault(&quot;interface&quot;, &quot;&quot;) == &quot;SI_CustomerLookup_Out&quot;)"><set-backend-service base-url="https://'"$LA_HOST"'" /><rewrite-uri template="'"$LA_PATH"'" copy-unmatched-params="false" />'"$QUERY"'<set-query-parameter name="sig" exists-action="override"><value>{{ai2dev-si-customerlookup-out-sig}}</value></set-query-parameter></when>'
    echo "Route: SI_CustomerLookup_Out → Logic App $APP_SI_CUSTOMERLOOKUP_OUT"
  fi
  unset SIG CALLBACK
else
  echo "::warning::SI_CustomerLookup_Out: no app of this branch is tagged with its folder (not deployed yet?), so its route is left as it was"
  KEEP_pi_plain=1
fi

# SI_PriceUpdate_Out: PI/PO plain HTTP adapter → Azure Function (route /BS_ERP/SI_PriceUpdate_Out)
if [[ -n "${APP_SI_PRICEUPDATE_OUT:-}" ]]; then
  KEY=$(az functionapp keys list -g "$RESOURCE_GROUP" -n "$APP_SI_PRICEUPDATE_OUT" --query functionKeys.default -o tsv | tr -d '\r')
  HOST=$(az functionapp show -g "$RESOURCE_GROUP" -n "$APP_SI_PRICEUPDATE_OUT" --query "defaultHostName || properties.defaultHostName" -o tsv | tr -d '\r')
  named_value ai2dev-si-priceupdate-out-key "$KEY"
  unset KEY
  WHEN_pi_plain+='<when condition="@(context.Request.Url.Query.GetValueOrDefault(&quot;interface&quot;, &quot;&quot;) == &quot;SI_PriceUpdate_Out&quot;)"><set-backend-service base-url="https://'"$HOST"'" /><rewrite-uri template="/BS_ERP/SI_PriceUpdate_Out" copy-unmatched-params="false" /><set-header name="x-functions-key" exists-action="override"><value>{{ai2dev-si-priceupdate-out-key}}</value></set-header></when>'
  echo "Route: SI_PriceUpdate_Out → Function $APP_SI_PRICEUPDATE_OUT"
else
  echo "::warning::SI_PriceUpdate_Out: no app of this branch is tagged with its folder (not deployed yet?), so its route is left as it was"
  KEEP_pi_plain=1
fi

# PI/PO plain HTTP adapter (AI2Dev): POST /sap/xi/adapter_plain
if [[ -n "${KEEP_pi_plain:-}" ]]; then
  echo "::warning::PI/PO plain HTTP adapter (AI2Dev): one of its interfaces has no route yet, so its policy is left as it was (run this job again once all are deployed)"
elif [[ -n "$WHEN_pi_plain" ]]; then
  az apim api show -g "$RESOURCE_GROUP" --service-name "$API_MANAGEMENT" --api-id pi-plain -o none 2>/dev/null \
    || az apim api create -g "$RESOURCE_GROUP" --service-name "$API_MANAGEMENT" --api-id pi-plain --display-name 'PI/PO plain HTTP adapter (AI2Dev)' \
         --path 'sap/xi' --protocols https --subscription-required true -o none
  az apim api operation show -g "$RESOURCE_GROUP" --service-name "$API_MANAGEMENT" --api-id pi-plain --operation-id post -o none 2>/dev/null \
    || az apim api operation create -g "$RESOURCE_GROUP" --service-name "$API_MANAGEMENT" --api-id pi-plain --operation-id post \
         --display-name 'POST /adapter_plain' --method POST --url-template '/adapter_plain' -o none
  POLICY='<policies><inbound><base /><choose>'"$WHEN_pi_plain"'<otherwise><return-response><set-status code="404" reason="Not Found" /><set-body>No such interface</set-body></return-response></otherwise></choose></inbound><backend><base /></backend><outbound><base /></outbound><on-error><base /></on-error></policies>'
  jq -n --arg value "$POLICY" '{ properties: { format: "rawxml", value: $value } }' > "$WORK/policy.json"
  az rest --method put --url "https://management.azure.com$APIM_ID/apis/pi-plain/policies/policy?api-version=2022-08-01" --body @"$WORK/policy.json" -o none
  echo "API PI/PO plain HTTP adapter (AI2Dev): https://$GATEWAY/sap/xi/adapter_plain"
fi

# The senders' subscription: its key is what the senders send (header Ocp-Apim-Subscription-Key, or the query's
# subscription-key) — in the portal under API Management → Subscriptions, never in this log
SUBSCRIPTION_URL="https://management.azure.com$APIM_ID/subscriptions/ai2dev-pipo-senders?api-version=2022-08-01"
az rest --method get --url "$SUBSCRIPTION_URL" -o none 2>/dev/null \
  || az rest --method put --url "$SUBSCRIPTION_URL" --body '{"properties":{"scope":"/apis","displayName":"PI/PO senders (AI2Dev)","state":"active"}}' -o none
echo "Senders sign in with the key of the subscription ai2dev-pipo-senders (API Management → Subscriptions)"
