#!/usr/bin/env bash
# Azure setup for the SAP PI/PO landscape "sap-demo-landscape" — 2 interfaces on the branch
# pipo-sap-2 of dorthyuser/userprojects, written by AI2Dev.
#
# Run it once, before the workflow can deploy, in Azure Cloud Shell (Bash) or wherever the Azure CLI is signed in
# (az login), as someone with Owner on the subscription: it creates role assignments. Set the values below first.
# Safe to run again: what exists is kept (a password you leave empty stays as stored).
#
# It creates or reuses, in one resource group:
#   - the deploy identity GitHub Actions signs in as (OpenID Connect: no password or key in GitHub), trusted by the
#     branch pipo-sap-2 only: Contributor on the resource group, and the right to give the interfaces' apps the data
#     roles they need — Key Vault secrets, Blob, Storage queues, Service Bus — and no other role;
#   - a Key Vault for the receivers' passwords: you type each one, hidden; GitHub gets only a reference to it;
#   - the Service Bus namespace's name (the first deploy creates it, with each interface's queue);
#   - one Workflow Standard plan's name for the Logic Apps (the first deploy creates it; about US$180 a month);
#   - optionally API Management (PI/PO's addresses for the senders) and the private network (a subnet per interface
#     behind a NAT gateway: one fixed outbound IP, the address the receivers' firewalls allow);
# then writes github-secrets.env: the repository secrets of the branch, the Azure ones filled in. Next steps: the
# README of the branch.
set -euo pipefail

# ── Your values ─────────────────────────────────────────────────────────────────────────────────────────────────────
SUBSCRIPTION_ID="<subscription-id>"           # az account list -o table
RESOURCE_GROUP="rg-sap-demo-landscape"              # new or existing: everything of the landscape goes here
REGION="<region>"                             # with Flex Consumption: az functionapp list-flexconsumption-locations -o table
KEY_VAULT="kv-sap-demo-lan-<4 letters>"       # 3–24 letters, digits and -, unique in Azure (an existing vault is used)
SERVICE_BUS="sb-sap-demo-landscape-<4 letters>"   # 6–50 letters, digits and -, unique in Azure (the first deploy creates it)
LOGIC_APP_PLAN="plan-la-sap-demo-landscape"       # the Logic Apps' shared Workflow Standard plan (the first deploy creates it)
IDENTITY="id-ai2dev-deploy-sap-demo-landscape"   # the deploy identity
API_MANAGEMENT=""                             # optional: an API Management service (new: Consumption tier) — the senders keep PI/PO's addresses
PUBLISHER_EMAIL=""                            # with a new API Management: its publisher's e-mail
# The private network (optional; leave VNET empty for none). An existing VNet of the resource group is used as it is.
VNET=""
VNET_ADDRESS="10.40.0.0/16"                   # a new VNet's address space
NAT_GATEWAY=""                                # new or existing: one fixed outbound IP for the interfaces' calls
# Free /27 ranges of the VNet, one per interface, in this order: SI_CustomerLookup_Out, SI_PriceUpdate_Out
SUBNET_PREFIXES=("10.40.1.0/27" "10.40.1.32/27")
# ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

for VALUE in "$SUBSCRIPTION_ID" "$REGION" "$KEY_VAULT" "$SERVICE_BUS"; do
  [[ "$VALUE" == *"<"* ]] && { echo "Set the values at the top of this script first (still: $VALUE)"; exit 1; }
done
[[ -n "$API_MANAGEMENT" && -z "$PUBLISHER_EMAIL" ]] && ! az apim show -g "$RESOURCE_GROUP" -n "$API_MANAGEMENT" -o none 2>/dev/null \
  && { echo "A new API Management needs PUBLISHER_EMAIL"; exit 1; }
OWNER_REPO='dorthyuser/userprojects'
BRANCH='pipo-sap-2'
OUT="github-secrets.env"

echo "1. Subscription $SUBSCRIPTION_ID"
az account set --subscription "$SUBSCRIPTION_ID"
TENANT_ID=$(az account show --query tenantId -o tsv | tr -d '\r')
for PROVIDER in Microsoft.Web Microsoft.Storage Microsoft.KeyVault Microsoft.ManagedIdentity Microsoft.Insights \
    Microsoft.OperationalInsights Microsoft.App Microsoft.EventGrid Microsoft.ServiceBus Microsoft.Network Microsoft.ApiManagement; do
  az provider register --namespace "$PROVIDER" -o none
done

echo "2. Resource group $RESOURCE_GROUP"
az group show -n "$RESOURCE_GROUP" -o none 2>/dev/null || az group create -n "$RESOURCE_GROUP" -l "$REGION" -o none
RG_ID=$(az group show -n "$RESOURCE_GROUP" --query id -o tsv | tr -d '\r')

echo "3. The deploy identity $IDENTITY, trusted by $OWNER_REPO, branch $BRANCH"
az identity show -g "$RESOURCE_GROUP" -n "$IDENTITY" -o none 2>/dev/null || az identity create -g "$RESOURCE_GROUP" -n "$IDENTITY" -l "$REGION" -o none
CLIENT_ID=$(az identity show -g "$RESOURCE_GROUP" -n "$IDENTITY" --query clientId -o tsv | tr -d '\r')
PRINCIPAL_ID=$(az identity show -g "$RESOURCE_GROUP" -n "$IDENTITY" --query principalId -o tsv | tr -d '\r')
CREDENTIAL='gh-pipo-sap-2'
az identity federated-credential show -g "$RESOURCE_GROUP" --identity-name "$IDENTITY" -n "$CREDENTIAL" -o none 2>/dev/null \
  || az identity federated-credential create -g "$RESOURCE_GROUP" --identity-name "$IDENTITY" -n "$CREDENTIAL" \
       --issuer https://token.actions.githubusercontent.com --subject "repo:$OWNER_REPO:ref:refs/heads/$BRANCH" \
       --audiences api://AzureADTokenExchange -o none

# A role for a principal, once; a new identity takes a moment to be known everywhere, so it is tried again
give_role() { # $1 principal, $2 principal type, $3 role, $4 scope, [$5 condition]
  local TRY
  for TRY in 1 2 3 4 5 6 7 8 9 10 11 12; do
    [[ "$(az role assignment list --scope "$4" --role "$3" --query "length([?principalId=='$1'])" -o tsv 2>/dev/null | tr -d '\r')" =~ ^[1-9] ]] && return 0
    if [[ -n "${5:-}" ]]; then
      az role assignment create --assignee-object-id "$1" --assignee-principal-type "$2" --role "$3" --scope "$4" \
        --condition "$5" --condition-version 2.0 -o none 2>/dev/null && return 0
    else
      az role assignment create --assignee-object-id "$1" --assignee-principal-type "$2" --role "$3" --scope "$4" -o none 2>/dev/null && return 0
    fi
    sleep 10
  done
  echo "Could not give $3 on $4: are you Owner of the subscription?"; exit 1
}
# Only these roles may the deploy give (Key Vault Secrets User, Storage Blob Data Owner and Contributor, Storage Queue
# Data Contributor, Service Bus Data Sender and Receiver) — to give them, and to take them back
DATA_ROLES='4633458b-17de-408a-b874-0445c86b69e6, b7e6dc6d-f1e8-4753-8033-0f276bb0955b, ba92f5b4-2d11-453d-a403-e96b0029c9fe, 974c5e8b-45b9-4653-ba55-5f855dd0fb88, 69a216fc-b8fb-44d8-bc22-1f3c2cd27a39, 4f6d3b9b-027b-4f4c-9142-0e5a2a2247e0'
CONDITION="((!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})) OR (@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {$DATA_ROLES})) AND ((!(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})) OR (@Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {$DATA_ROLES}))"
give_role "$PRINCIPAL_ID" ServicePrincipal Contributor "$RG_ID"
give_role "$PRINCIPAL_ID" ServicePrincipal "Role Based Access Control Administrator" "$RG_ID" "$CONDITION"
echo "   Contributor and (for the apps' data roles only) Role Based Access Control Administrator on $RESOURCE_GROUP"

echo "4. Key Vault $KEY_VAULT"
if ! az keyvault show -n "$KEY_VAULT" -o none 2>/dev/null; then
  az keyvault create -n "$KEY_VAULT" -g "$RESOURCE_GROUP" -l "$REGION" --enable-rbac-authorization true -o none
fi
KV_ID=$(az keyvault show -n "$KEY_VAULT" --query id -o tsv | tr -d '\r')
if [[ "$(az keyvault show -n "$KEY_VAULT" --query properties.enableRbacAuthorization -o tsv | tr -d '\r')" != "true" ]]; then
  echo "   The vault uses access policies, not Azure roles: the deploy cannot give the apps access. Switch it to Azure RBAC"
  echo "   (Key Vault → Access configuration), or give each app's identity 'get' on secrets after the first deploy."
fi
ME=$(az ad signed-in-user show --query id -o tsv 2>/dev/null | tr -d '\r' || true)
[[ -n "$ME" ]] && give_role "$ME" User "Key Vault Secrets Officer" "$KV_ID"
store_password() { # $1 secret name, $2 what
  local VALUE FILE TRY STORED=""
  az keyvault secret show --vault-name "$KEY_VAULT" -n "$1" -o none 2>/dev/null && STORED=1
  if [[ -n "$STORED" ]]; then read -rsp "   $2 — stored already; type a new one to replace it, or Enter to keep it: " VALUE
  else read -rsp "   $2: " VALUE; fi
  echo
  if [[ -z "$VALUE" ]]; then
    [[ -z "$STORED" ]] && MISSING_PASSWORDS+=("$2 (Key Vault secret $1)")
    return 0
  fi
  FILE=$(mktemp); chmod 600 "$FILE"; printf '%s' "$VALUE" > "$FILE"; unset VALUE
  for TRY in 1 2 3 4 5 6 7 8 9 10 11 12; do
    az keyvault secret set --vault-name "$KEY_VAULT" -n "$1" --file "$FILE" --encoding utf-8 -o none 2>/dev/null && break
    sleep 10   # your new role on the vault takes a moment
  done
  rm -f "$FILE"
  az keyvault secret show --vault-name "$KEY_VAULT" -n "$1" -o none 2>/dev/null && echo "   stored: $1" || { echo "   could not store $1 (your role on the vault?)"; MISSING_PASSWORDS+=("$2"); }
}
MISSING_PASSWORDS=()
echo "   The receivers' passwords (typed hidden; Enter to skip one for now):"
store_password 'si-customerlookup-out--receiver-password' 'SI_CustomerLookup_Out: Receiver_Password'
store_password 'si-priceupdate-out--storesreceiver--password' 'SI_PriceUpdate_Out: StoresReceiver__Password'


echo "6. API Management"
if [[ -n "$API_MANAGEMENT" ]]; then
  if ! az apim show -g "$RESOURCE_GROUP" -n "$API_MANAGEMENT" -o none 2>/dev/null; then
    echo "   Creating $API_MANAGEMENT (Consumption tier; a few minutes)..."
    az apim create -g "$RESOURCE_GROUP" -n "$API_MANAGEMENT" -l "$REGION" --sku-name Consumption \
      --publisher-email "$PUBLISHER_EMAIL" --publisher-name 'AI2Dev: sap-demo-landscape' -o none
  fi
  echo "   $(az apim show -g "$RESOURCE_GROUP" -n "$API_MANAGEMENT" --query gatewayUrl -o tsv | tr -d '\r') — the senders' new host"
else
  echo "   none: the interfaces are called at their own addresses"
fi

echo "7. Private network"
NAT_IP=""
if [[ -n "$VNET" ]]; then
  az network vnet show -g "$RESOURCE_GROUP" -n "$VNET" -o none 2>/dev/null \
    || az network vnet create -g "$RESOURCE_GROUP" -n "$VNET" -l "$REGION" --address-prefixes "$VNET_ADDRESS" -o none
  if [[ -n "$NAT_GATEWAY" ]]; then
    if ! az network nat gateway show -g "$RESOURCE_GROUP" -n "$NAT_GATEWAY" -o none 2>/dev/null; then
      az network public-ip create -g "$RESOURCE_GROUP" -n "pip-$NAT_GATEWAY" -l "$REGION" --sku Standard -o none
      az network nat gateway create -g "$RESOURCE_GROUP" -n "$NAT_GATEWAY" -l "$REGION" --public-ip-addresses "pip-$NAT_GATEWAY" -o none
    fi
    NAT_IP=$(az network public-ip show --ids "$(az network nat gateway show -g "$RESOURCE_GROUP" -n "$NAT_GATEWAY" --query "publicIpAddresses[0].id" -o tsv | tr -d '\r')" --query ipAddress -o tsv | tr -d '\r')
  fi
  subnet() { # $1 name, $2 address range, $3 delegation → SUBNET_ID
    if ! az network vnet subnet show -g "$RESOURCE_GROUP" --vnet-name "$VNET" -n "$1" -o none 2>/dev/null; then
      az network vnet subnet create -g "$RESOURCE_GROUP" --vnet-name "$VNET" -n "$1" --address-prefixes "$2" --delegations "$3" \
        ${NAT_GATEWAY:+--nat-gateway "$NAT_GATEWAY"} -o none
    fi
    SUBNET_ID=$(az network vnet subnet show -g "$RESOURCE_GROUP" --vnet-name "$VNET" -n "$1" --query id -o tsv | tr -d '\r')
    echo "   subnet $1"
  }
  subnet 'snet-si-customerlookup-out' "${SUBNET_PREFIXES[0]}" Microsoft.Web/serverFarms; SUBNET_SI_CUSTOMERLOOKUP_OUT="$SUBNET_ID"
  subnet 'snet-si-priceupdate-out' "${SUBNET_PREFIXES[1]}" Microsoft.App/environments; SUBNET_SI_PRICEUPDATE_OUT="$SUBNET_ID"
else
  echo "   none: the interfaces call out from Azure's shared addresses (set VNET for a fixed IP or a VPN to your network)"
fi

echo "8. $OUT"
umask 077
cat > "$OUT" <<EOF
# Repository secrets of the branch $BRANCH in $OWNER_REPO (the AI2Dev setup, $(date -u +%Y-%m-%d)).
# Set every <replace> (the interfaces' README says what each one is), then — as the repository's owner or an admin —
#   gh secret set -f $OUT -R $OWNER_REPO
# or add each one under Settings → Secrets and variables → Actions. Then re-run the workflow of the branch.
# No password is in this file: the passwords are in Key Vault $KEY_VAULT, the secrets refer to them.
# Azure: the deploy's sign-in and target (shared by every interface of the landscape)
PIPO_SAP_DEMO_LANDSCAPE_AZURE_CLIENT_ID=$CLIENT_ID
PIPO_SAP_DEMO_LANDSCAPE_AZURE_TENANT_ID=$TENANT_ID
PIPO_SAP_DEMO_LANDSCAPE_AZURE_SUBSCRIPTION_ID=$SUBSCRIPTION_ID
PIPO_SAP_DEMO_LANDSCAPE_AZURE_RG_NAME=$RESOURCE_GROUP
PIPO_SAP_DEMO_LANDSCAPE_AZURE_REGION=$REGION
PIPO_SAP_DEMO_LANDSCAPE_AZURE_SERVICEBUS_NAMESPACE=$SERVICE_BUS
PIPO_SAP_DEMO_LANDSCAPE_AZURE_LOGICAPP_PLAN=$LOGIC_APP_PLAN
${API_MANAGEMENT:+PIPO_SAP_DEMO_LANDSCAPE_AZURE_APIM_NAME=$API_MANAGEMENT}

# SI_CustomerLookup_Out (folder SI_CustomerLookup_Out, Logic App) — the addresses and users start as PI/PO called the systems: change them to where and as whom Azure reaches them
${VNET:+PIPO_SAP_DEMO_LANDSCAPE_SI_CUSTOMERLOOKUP_OUT_AZURE_SUBNET_ID=$SUBNET_SI_CUSTOMERLOOKUP_OUT}
PIPO_SAP_DEMO_LANDSCAPE_SI_CUSTOMERLOOKUP_OUT_Receiver_Url=https://erp.example.com/sap/bc/srt/customer_read
PIPO_SAP_DEMO_LANDSCAPE_SI_CUSTOMERLOOKUP_OUT_Receiver_SoapAction=CustomerRead
PIPO_SAP_DEMO_LANDSCAPE_SI_CUSTOMERLOOKUP_OUT_Receiver_User=PI_SERVICE
PIPO_SAP_DEMO_LANDSCAPE_SI_CUSTOMERLOOKUP_OUT_Receiver_Password=@Microsoft.KeyVault(VaultName=$KEY_VAULT;SecretName=si-customerlookup-out--receiver-password)

# SI_PriceUpdate_Out (folder SI_PriceUpdate_Out, Azure Function) — the addresses and users start as PI/PO called the systems: change them to where and as whom Azure reaches them
${VNET:+PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_AZURE_SUBNET_ID=$SUBNET_SI_PRICEUPDATE_OUT}
PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_StoresReceiver__Url=https://stores.example.com/ws/price
PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_StoresReceiver__SoapAction=PriceUpdate
PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_StoresReceiver__TimeoutSeconds=30
PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_StoresReceiver__User=PI_SERVICE
PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_StoresReceiver__Password=@Microsoft.KeyVault(VaultName=$KEY_VAULT;SecretName=si-priceupdate-out--storesreceiver--password)
# PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_ServiceBusConnection: leave unset — the deploy makes it (a send/listen rule of the queue)
EOF
sed -i '/^$/N;/^\n$/D' "$OUT"
echo
echo "Done. Next:"
echo "  - Set the <replace> values in $OUT ($(grep -c '<replace>' "$OUT" || true) left), then: gh secret set -f $OUT -R $OWNER_REPO"
echo "  - Re-run the workflow of the branch $BRANCH (Actions)."
[[ -n "$NAT_IP" ]] && echo "  - The interfaces call out from $NAT_IP: the receivers' firewalls allow this address."
(( ${#MISSING_PASSWORDS[@]} )) && printf '  - Still to store in Key Vault (run this script again): %s\n' "${MISSING_PASSWORDS[@]}"
echo "  - The connected systems: setup/sap-connection.md of the branch."
