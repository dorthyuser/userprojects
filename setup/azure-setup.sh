#!/usr/bin/env bash
# The Azure setup of the SAP PI/PO landscape "sap-demo-landscape-3" — the Bicep deploy (written by AI2Dev). Run it ONCE, before
# the workflow can deploy, as someone with Owner on the subscription (it creates role assignments), in Azure Cloud Shell
# (Bash), which has az and jq — from AI2Dev's setup download (no GitHub access needed):
#   upload ai2dev-setup-sap-demo-landscape-3.zip (Cloud Shell → Manage files → Upload), then
#   unzip -o ai2dev-setup-sap-demo-landscape-3.zip && code ai2dev-setup-sap-demo-landscape-3/setup/platform.bicepparam
#   bash ai2dev-setup-sap-demo-landscape-3/setup/azure-setup.sh
# or from a clone of the branch: git clone -b pipo-sap-demo3-bicep https://github.com/dorthyuser/userprojects.git && cd userprojects && bash setup/azure-setup.sh
# First set the values marked ← in setup/platform.bicepparam: this checks them before anything is made.
#
# It makes the platform (setup/platform.bicep) the deployment stack "ai2dev-platform-sap-demo-landscape-3", protected from deletion: the
# deploy identity GitHub Actions signs in as (OpenID Connect — no password in GitHub), trusted by the branch only; Key
# Vault; the private network with its one outbound IP; API Management. It asks for the receivers' passwords (typed
# hidden, twice) into Key Vault, and writes the branch's repository secrets (github-secrets.env: the Azure sign-in's
# three IDs) and variables (github-variables.env: the resource group, the interfaces' settings). Safe to run again.
# Environment instead of the questions: SUBSCRIPTION_ID, RESOURCE_GROUP, REGION.
set -euo pipefail
cd "$(dirname "$0")/.."
PLATFORM_STACK='ai2dev-platform-sap-demo-landscape-3'
OWNER_REPO='dorthyuser/userprojects'
BRANCH='pipo-sap-demo3-bicep'
OUT="github-secrets.env"
VARS="github-variables.env"
for CMD in az jq; do command -v "$CMD" >/dev/null || { echo "$CMD not found (Azure Cloud Shell has both)"; exit 1; }; done
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT

echo "0. The values in setup/platform.bicepparam"
az bicep version >/dev/null 2>&1 || az bicep install >/dev/null
if ! az bicep build-params --file setup/platform.bicepparam --stdout > "$WORK/params.json" 2> "$WORK/err.txt"; then
  grep -E "Error|error" "$WORK/err.txt" | sed 's#.*platform.bicepparam#  setup/platform.bicepparam#' | head -10
  echo "Correct setup/platform.bicepparam at the line above, then run this again"; exit 1
fi
param() { jq -r --arg k "$1" '.parametersJson | fromjson | .parameters[$k].value // empty | if type == "object" or type == "array" then tojson else tostring end' "$WORK/params.json"; }
for NAME in keyVaultName storageAccountName; do
  [[ "$(param "$NAME")" == *"<"* ]] && { echo "Set $NAME in setup/platform.bicepparam first (still: $(param "$NAME"))"; exit 1; }
done
KEY_VAULT=$(param keyVaultName); APIM=$(param apiManagementName); STORAGE=$(param storageAccountName)
VNET=$(param vnetName); NAT=$(param natGatewayName); EXISTING_IP=$(param existingPublicIpId)
[[ -n "$APIM" && -z "$(param publisherEmail)" ]] && echo "   (API Management: publisherEmail is needed if $APIM is new)"

CURRENT=$(az account show --query id -o tsv 2>/dev/null | tr -d '\r' || true)
[[ -n "${SUBSCRIPTION_ID:-}" ]] || read -rp "Subscription ID [${CURRENT:-none}]: " SUBSCRIPTION_ID
SUBSCRIPTION_ID=${SUBSCRIPTION_ID:-$CURRENT}
[[ -n "${RESOURCE_GROUP:-}" ]] || read -rp "Resource group [rg-sap-demo-landscape-3]: " RESOURCE_GROUP
RESOURCE_GROUP=${RESOURCE_GROUP:-rg-sap-demo-landscape-3}

echo "1. Subscription $SUBSCRIPTION_ID, resource group $RESOURCE_GROUP"
az account set --subscription "$SUBSCRIPTION_ID"
for PROVIDER in Microsoft.Web Microsoft.Storage Microsoft.KeyVault Microsoft.ManagedIdentity Microsoft.Insights \
    Microsoft.OperationalInsights Microsoft.App Microsoft.ServiceBus Microsoft.Network Microsoft.ApiManagement; do
  az provider register --namespace "$PROVIDER" -o none
done
if ! az group show -n "$RESOURCE_GROUP" -o none 2>/dev/null; then
  [[ -n "${REGION:-}" ]] || read -rp "Region of the new resource group (az account list-locations -o table): " REGION
  az group create -n "$RESOURCE_GROUP" -l "$REGION" -o none
fi

echo "2. What is there already"
OURS=$(az stack group show -g "$RESOURCE_GROUP" -n "$PLATFORM_STACK" --query "resources[].id" -o tsv 2>/dev/null | tr -d '\r' || true)
ours() { grep -qi "/$1/$2$" <<< "$OURS"; }
export AI2DEV_KEY_VAULT_EXISTS=false AI2DEV_APIM_EXISTS=false AI2DEV_STORAGE_EXISTS=false
if az keyvault show -n "$KEY_VAULT" -o none 2>/dev/null; then
  ours vaults "$KEY_VAULT" || { AI2DEV_KEY_VAULT_EXISTS=true; echo "   Key Vault $KEY_VAULT exists: used as it is"; }
elif [[ -n "$(az keyvault list-deleted --query "[?name=='$KEY_VAULT'].name" -o tsv 2>/dev/null)" ]]; then
  echo "Key Vault $KEY_VAULT was deleted and is kept for 90 days: recover it (az keyvault recover -n $KEY_VAULT), purge it"
  echo "(az keyvault purge -n $KEY_VAULT — its secrets are lost), or choose another keyVaultName"; exit 1
fi
if [[ -n "$APIM" ]]; then
  if az apim show -g "$RESOURCE_GROUP" -n "$APIM" -o none 2>/dev/null; then
    ours service "$APIM" || { AI2DEV_APIM_EXISTS=true; echo "   API Management $APIM exists: used as it is"; }
  elif [[ -n "$(az apim deletedservice list --query "[?name=='$APIM'].name" -o tsv 2>/dev/null)" ]]; then
    echo "API Management $APIM was deleted and is kept for 48 hours: purge it (az apim deletedservice purge --service-name $APIM"
    echo "--location <its region>) or choose another apiManagementName"; exit 1
  fi
fi
if [[ -n "$STORAGE" ]] && az storage account show -n "$STORAGE" -o none 2>/dev/null; then
  ours storageAccounts "$STORAGE" || { AI2DEV_STORAGE_EXISTS=true; echo "   Storage account $STORAGE exists: used as it is"; }
fi
if [[ -n "$VNET" ]] && az network vnet show -g "$RESOURCE_GROUP" -n "$VNET" -o none 2>/dev/null && ! ours virtualNetworks "$VNET"; then
  echo "The VNet $VNET exists and is not this platform's: the stack would set its subnets. Choose another vnetName."; exit 1
fi
if [[ -n "$NAT" && -z "$EXISTING_IP" ]] && ! ours publicIPAddresses "pip-$NAT"; then
  echo
  echo "   The NAT gateway gets a NEW public IP: the receivers' firewalls must then allow that new address."
  FREE=$(az network public-ip list -g "$RESOURCE_GROUP" --query "[?ipConfiguration == null && natGateway == null && sku.name == 'Standard'].[name, ipAddress, id]" -o tsv 2>/dev/null | tr -d '\r' || true)
  if [[ -n "$FREE" ]]; then
    echo "   Free public IPs in $RESOURCE_GROUP — to keep one the receivers already allow, set existingPublicIpId to its ID:"
    while IFS=$'\t' read -r N A I; do echo "     $N  $A  $I"; done <<< "$FREE"
  fi
  read -rp "   Make a new IP? [y/N] " ANSWER
  [[ "${ANSWER,,}" == y* ]] || { echo "Set existingPublicIpId in setup/platform.bicepparam, then run this again"; exit 1; }
fi

echo "3. The platform: the deployment stack $PLATFORM_STACK (a few minutes; API Management up to 30 when new)"
export AI2DEV_OWNER_OBJECT_ID
AI2DEV_OWNER_OBJECT_ID=$(az ad signed-in-user show --query id -o tsv 2>/dev/null | tr -d '\r' || true)
stack_create() { # $1 deny settings: denyDelete | none
  az stack group create -n "$PLATFORM_STACK" -g "$RESOURCE_GROUP" --template-file setup/platform.bicep \
    --parameters setup/platform.bicepparam --action-on-unmanage detachAll --deny-settings-mode "$1" \
    --description "AI2Dev: the platform of the SAP PI/PO landscape sap-demo-landscape-3" --yes -o none 2> "$WORK/stack.err"
}
# Deny-delete needs Azure to register the tenant for it once; when Azure cannot (DeploymentStackTenantRegistrationFailed,
# seen 14 Dec 2026), the platform is made without it and its outbound IP and Key Vault get a delete lock instead
LOCKS=""
if ! stack_create denyDelete; then
  if grep -q DeploymentStackTenantRegistrationFailed "$WORK/stack.err"; then
    echo "   Azure could not switch deny-delete on for this tenant now: the platform is made without it, and its outbound"
    echo "   IP and Key Vault get a delete lock (ai2dev-keep) instead"
    stack_create none || { cat "$WORK/stack.err"; exit 1; }
    LOCKS=1
  else
    cat "$WORK/stack.err"; exit 1
  fi
fi
az stack group show -g "$RESOURCE_GROUP" -n "$PLATFORM_STACK" --query outputs -o json > "$WORK/outputs.json"
output() { jq -r --arg k "$1" 'to_entries | map(select((.key | ascii_downcase) == ($k | ascii_downcase))) | (.[0].value.value // "") | tostring' "$WORK/outputs.json"; }
CLIENT_ID=$(output clientId); TENANT_ID=$(output tenantId); NAT_IP=$(output natIp)
if [[ -n "$LOCKS" ]]; then
  lock() { # $1 a resource ID: deleting it needs its lock removed first, on purpose
    az rest --method put --url "https://management.azure.com$1/providers/Microsoft.Authorization/locks/ai2dev-keep?api-version=2020-05-01" \
      --body '{"properties":{"level":"CanNotDelete","notes":"AI2Dev: the landscape platform (the address the receivers allow, the passwords)"}}' -o none \
      && echo "   Delete lock: ${1##*/}"
  }
  lock "$(az keyvault show -n "$KEY_VAULT" --query id -o tsv | tr -d '\r')"
  [[ -n "$NAT_IP" ]] && lock "${EXISTING_IP:-$(az network public-ip show -g "$RESOURCE_GROUP" -n "pip-$NAT" --query id -o tsv | tr -d '\r')}"
fi
echo "   Deploy identity $(param identityName) (client $CLIENT_ID), trusted by $OWNER_REPO, branch $BRANCH"
echo "   Key Vault $KEY_VAULT${NAT_IP:+, outbound IP $NAT_IP}${APIM:+, API Management $(output gatewayUrl)}"

echo "4. The receivers' passwords into Key Vault $KEY_VAULT (typed hidden, twice; Enter to keep a stored one)"
MISSING=()
store_password() { # $1 the secret's name, $2 whose password it is
  local VALUE AGAIN FILE TRY STORED=""
  az keyvault secret show --vault-name "$KEY_VAULT" -n "$1" -o none 2>/dev/null && STORED=1
  while true; do
    if [[ -n "$STORED" ]]; then read -rsp "   $2 — stored already; a new one, or Enter to keep it: " VALUE; else read -rsp "   $2: " VALUE; fi
    echo
    [[ -z "$VALUE" ]] && break
    read -rsp "   The same again: " AGAIN; echo
    [[ "$VALUE" == "$AGAIN" ]] && break
    echo "   They differ: again"
  done
  unset AGAIN
  if [[ -z "$VALUE" ]]; then [[ -n "$STORED" ]] || MISSING+=("$2"); return 0; fi
  FILE=$(mktemp); chmod 600 "$FILE"; printf '%s' "$VALUE" > "$FILE"; unset VALUE
  for TRY in 1 2 3 4 5 6 7 8 9 10 11 12; do
    az keyvault secret set --vault-name "$KEY_VAULT" -n "$1" --file "$FILE" --encoding utf-8 -o none 2>/dev/null && break
    sleep 10   # your new role on the vault takes a moment
  done
  rm -f "$FILE"
  if az keyvault secret show --vault-name "$KEY_VAULT" -n "$1" -o none 2>/dev/null; then echo "   stored: $1"; else echo "   could not store $1"; MISSING+=("$2"); fi
}
store_password 'si-customerlookup-out--receiver-password' 'SI_CustomerLookup_Out — the password of user PI_SERVICE on BS_ERP (PI/PO called erp.example.com)'
store_password 'si-priceupdate-out--storesoptions--password' 'SI_PriceUpdate_Out — the password of user PI_SERVICE on BS_STORES (PI/PO called stores.example.com)'

echo "5. The branch's repository secrets ($OUT) and variables ($VARS)"
umask 077
cat > "$OUT" <<EOF
# Repository SECRETS of the branch $BRANCH in $OWNER_REPO (the AI2Dev setup, Bicep deploy, $(date -u +%Y-%m-%d)): the
# Azure sign-in's three IDs (OpenID Connect: no password). As the repository's owner or an admin:
#   gh secret set -f $OUT -R $OWNER_REPO
PIPO3B_AZURE_CLIENT_ID=$CLIENT_ID
PIPO3B_AZURE_TENANT_ID=$TENANT_ID
PIPO3B_AZURE_SUBSCRIPTION_ID=$SUBSCRIPTION_ID
EOF
cat > "$VARS" <<EOF
# Repository VARIABLES of the branch $BRANCH in $OWNER_REPO (the AI2Dev setup, Bicep deploy, $(date -u +%Y-%m-%d)): the
# resource group and each interface's settings. Nothing secret: the passwords are in Key Vault. Confirm the
# addresses, set every <replace>, then:
#   gh variable set -f $VARS -R $OWNER_REPO
# and run the workflow again (Actions → AI2Dev landscape → Re-run all jobs).
PIPO3B_AZURE_RG_NAME=$RESOURCE_GROUP

# SI_CustomerLookup_Out (folder SI_CustomerLookup_Out, Logic App): where and as whom Azure reaches its systems. They start as
# PI/PO called them: CONFIRM each address (or set the one Azure reaches), set every <replace>
PIPO3B_SI_CUSTOMERLOOKUP_OUT_Receiver_Url=https://erp.example.com/sap/bc/srt/customer_read
PIPO3B_SI_CUSTOMERLOOKUP_OUT_Receiver_SoapAction=CustomerRead
PIPO3B_SI_CUSTOMERLOOKUP_OUT_Receiver_User=PI_SERVICE

# SI_PriceUpdate_Out (folder SI_PriceUpdate_Out, Azure Function): where and as whom Azure reaches its systems. They start as
# PI/PO called them: CONFIRM each address (or set the one Azure reaches), set every <replace>
PIPO3B_SI_PRICEUPDATE_OUT_StoresOptions__Url=https://stores.example.com/ws/price
PIPO3B_SI_PRICEUPDATE_OUT_StoresOptions__SoapAction=PriceUpdate
PIPO3B_SI_PRICEUPDATE_OUT_StoresOptions__User=PI_SERVICE
PIPO3B_SI_PRICEUPDATE_OUT_StoresOptions__TimeoutSeconds=30
EOF
sed -i '/^$/N;/^\n$/D' "$VARS"
echo
echo "Done. Next:"
echo "  - In $VARS: confirm the addresses Azure reaches the systems at (PIPO3B_SI_CUSTOMERLOOKUP_OUT_Receiver_Url, PIPO3B_SI_PRICEUPDATE_OUT_StoresOptions__Url), and set the <replace> values ($(grep -v '^#' "$VARS" | grep -c '<replace>' || true) left)"
echo "  - gh secret set -f $OUT -R $OWNER_REPO   (3 secrets: the Azure sign-in)"
echo "  - gh variable set -f $VARS -R $OWNER_REPO   (the resource group and the settings), then re-run the workflow of the branch $BRANCH"
[[ -n "$NAT_IP" ]] && echo "  - The interfaces call out from $NAT_IP: the receivers' firewalls allow this address"
(( ${#MISSING[@]} )) && printf '  - Still to store (run this again): %s\n' "${MISSING[@]}"
echo "  - The connected systems: setup/sap-connection.md"
