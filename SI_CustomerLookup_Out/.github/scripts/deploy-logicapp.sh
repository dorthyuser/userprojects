#!/usr/bin/env bash
# Builds and deploys this Logic App Standard project (migrated by AI2Dev from SAP PI/PO). Called by the workflow:
#   deploy-logicapp.sh <owner/repository> <branch> <resource group> <region>
# Environment: AZURE_SUBNET_ID (optional, a subnet delegated to Microsoft.Web/serverFarms), AZURE_LOGICAPP_PLAN
# (optional, an existing Workflow Standard plan in the resource group), APPSETTING_<name> (the workflow's app settings).
set -euo pipefail
REPO="$1"; BRANCH="$2"; RESOURCE_GROUP="$3"; LOCATION="$4"
cd "$(dirname "$0")/../.."
for cmd in az dotnet zip; do command -v "$cmd" >/dev/null || { echo "::error::$cmd not found"; exit 1; }; done

# Names: the workflow's, and a hash of the repository and branch (one Logic App per interface and branch)
WORKFLOW=$(basename "$(dirname "$(find . -maxdepth 2 -name workflow.json ! -path './.github/*' | head -n 1)")")
[[ -n "$WORKFLOW" && "$WORKFLOW" != "." ]] || { echo "::error::no workflow (<name>/workflow.json) in the project"; exit 1; }
NAME_HASH=$(printf '%s|%s' "$REPO" "$BRANCH" | sha256sum | cut -c1-8)
SLUG=$(echo "$WORKFLOW" | tr '[:upper:]' '[:lower:]' | tr -c 'a-z0-9-' '-' | tr -s '-' | sed 's/^-//; s/-$//' | cut -c1-30)
LOGIC_APP="la-${SLUG}-${NAME_HASH}"
PLAN="${AZURE_LOGICAPP_PLAN:-plan-la-${SLUG}-${NAME_HASH}}"
STORAGE="stla$(echo "$SLUG" | tr -cd 'a-z0-9' | cut -c1-12)${NAME_HASH}"
echo "Workflow: $WORKFLOW · Logic App: $LOGIC_APP · plan: $PLAN · storage: $STORAGE"

echo "1. The local functions (.NET 10)"
SDK=$(dotnet --list-sdks | awk '/^10\./ {print $1}' | tail -n 1)
[[ -n "$SDK" ]] || { echo "::error::no .NET 10 SDK on the runner"; exit 1; }
(cd Functions && dotnet new globaljson --sdk-version "$SDK" --roll-forward latestFeature --force >/dev/null)
dotnet build Functions/Functions.csproj -c Release -nologo -v:q
[[ -f lib/custom/net10.0/Functions.dll ]] || { echo "::error::the local functions were not built into lib/custom/net10.0"; exit 1; }
rm -f Functions/global.json

echo "2. The Azure resources"
az group create --name "$RESOURCE_GROUP" --location "$LOCATION" -o none
az storage account show -g "$RESOURCE_GROUP" -n "$STORAGE" -o none 2>/dev/null \
  || az storage account create -g "$RESOURCE_GROUP" -n "$STORAGE" -l "$LOCATION" --sku Standard_LRS --kind StorageV2 \
       --min-tls-version TLS1_2 --allow-blob-public-access false -o none
# Logic Apps Standard on a Workflow Standard plan runs on Windows. The Azure CLI makes Linux plans unless told otherwise
# (2.9x: "--is-linux defaults to true"): a Logic App on a Linux plan gets no Workflows runtime — its host finds no
# workflow ("0 functions found", "Sequence contains no elements"). An existing Linux plan or app is never deleted here.
az appservice plan show -g "$RESOURCE_GROUP" -n "$PLAN" -o none 2>/dev/null \
  || az appservice plan create -g "$RESOURCE_GROUP" -n "$PLAN" -l "$LOCATION" --sku WS1 --is-linux false -o none
PLAN_ID=$(az appservice plan show -g "$RESOURCE_GROUP" -n "$PLAN" --query id -o tsv | tr -d '\r')
if [[ "$(az resource show --ids "$PLAN_ID" --query properties.reserved -o tsv 2>/dev/null | tr -d '\r')" == "true" ]]; then
  echo "::error::The plan $PLAN is a Linux plan, and Logic Apps Standard runs on Windows: delete the plan (and a Logic App on it), or set AZURE_LOGICAPP_PLAN to a Windows Workflow Standard plan, then deploy again"
  exit 1
fi
if az logicapp show -g "$RESOURCE_GROUP" -n "$LOGIC_APP" -o none 2>/dev/null \
   && [[ "$(az logicapp show -g "$RESOURCE_GROUP" -n "$LOGIC_APP" --query kind -o tsv | tr -d '\r')" == *linux* ]]; then
  echo "::error::The Logic App $LOGIC_APP exists as a Linux app, where the Workflows runtime does not run: delete it (az logicapp delete -g $RESOURCE_GROUP -n $LOGIC_APP) and its Linux plan, then deploy again"
  exit 1
fi
if ! az logicapp show -g "$RESOURCE_GROUP" -n "$LOGIC_APP" -o none 2>/dev/null; then
  echo "Creating the Logic App $LOGIC_APP..."
  az logicapp create -g "$RESOURCE_GROUP" -n "$LOGIC_APP" --plan "$PLAN" --storage-account "$STORAGE" \
    --functions-version 4 --https-only true --disable-app-insights true -o none
fi
SITE_ID=$(az logicapp show -g "$RESOURCE_GROUP" -n "$LOGIC_APP" --query id -o tsv | tr -d '\r')
# HTTPS only, TLS 1.2 or later (every deploy)
az resource update --ids "$SITE_ID" --set properties.httpsOnly=true -o none
az resource update --ids "$SITE_ID/config/web" --set properties.minTlsVersion=1.2 properties.ftpsState=Disabled -o none
# The managed identity (Key Vault references, blob access): on; its role on the vault is given once by someone who may
PRINCIPAL=$(az webapp identity assign -g "$RESOURCE_GROUP" -n "$LOGIC_APP" --identities '[system]' --query principalId -o tsv | tr -d '\r')
echo "Managed identity: $PRINCIPAL"
# A landscape's project (PROJECT_SUBDIR): tagged with its repository, branch and folder — how the landscape's API
# Management step finds it (a job output cannot carry its name: GitHub drops outputs holding a secret's value)
if [[ -n "${PROJECT_SUBDIR:-}" ]]; then
  az resource tag --ids "$SITE_ID" --is-incremental --tags "ai2dev-repo=$REPO" "ai2dev-branch=$BRANCH" "ai2dev-folder=$PROJECT_SUBDIR" -o none
fi
# Key Vault references in the settings: the identity may read those vaults' secrets — given by the deploy when its
# identity may (a landscape's setup script lets it give this role only), otherwise the log names it
SETTING_VALUES=$(for VAR in $(compgen -v APPSETTING_ || true); do printf '%s\n' "${!VAR}"; done)
for VAULT in $(grep -o 'VaultName=[A-Za-z0-9-]*' <<< "$SETTING_VALUES" | cut -d= -f2 | sort -u || true); do
  VAULT_ID=$(az keyvault show --name "$VAULT" --query id -o tsv 2>/dev/null | tr -d '\r' || true)
  if [[ -z "$VAULT_ID" ]]; then echo "::warning::A setting refers to Key Vault $VAULT, which the deploy cannot see"; continue; fi
  HAS=$(az role assignment list --scope "$VAULT_ID" --role "Key Vault Secrets User" --query "length([?principalId=='$PRINCIPAL'])" -o tsv 2>/dev/null | tr -d '\r' || true)
  if [[ -n "$HAS" && "$HAS" != "0" ]]; then
    echo "Access: Key Vault Secrets User on $VAULT (given before)"
  elif az role assignment create --assignee-object-id "$PRINCIPAL" --assignee-principal-type ServicePrincipal \
       --role "Key Vault Secrets User" --scope "$VAULT_ID" -o none 2>/dev/null; then
    echo "Access: Key Vault Secrets User on $VAULT"
  else
    echo "::warning::The Logic App's identity ($PRINCIPAL) needs Key Vault Secrets User on $VAULT and the deploy may not give it: run the landscape's setup script, or someone who may assign roles gives it once"
  fi
done

# The private network: the subnet, and every outbound call routed through it (a NAT gateway there = one fixed IP)
if [[ -n "${AZURE_SUBNET_ID:-}" ]]; then
  CURRENT=$(az webapp vnet-integration list -g "$RESOURCE_GROUP" -n "$LOGIC_APP" --query "[0].vnetResourceId" -o tsv 2>/dev/null | tr -d '\r' || true)
  if [[ "${CURRENT,,}" != "${AZURE_SUBNET_ID,,}" ]]; then
    az webapp vnet-integration add -g "$RESOURCE_GROUP" -n "$LOGIC_APP" --vnet "${AZURE_SUBNET_ID%/subnets/*}" --subnet "$AZURE_SUBNET_ID" -o none \
      || { echo "::error::The Logic App could not join the subnet in AZURE_SUBNET_ID (delegated to Microsoft.Web/serverFarms?)"; exit 1; }
  fi
  az resource update --ids "$SITE_ID" --set properties.vnetRouteAllEnabled=true -o none
  echo "Private network: subnet ${AZURE_SUBNET_ID##*/subnets/}, all outbound traffic through it"
else
  echo "Private network: none (set the AZURE_SUBNET_ID repo secret to join a subnet)"
fi

# Application Insights in the resource group (once)
if [[ "$(az logicapp config appsettings list -g "$RESOURCE_GROUP" -n "$LOGIC_APP" --query "length([?name=='APPLICATIONINSIGHTS_CONNECTION_STRING'])" -o tsv | tr -d '\r')" == "0" ]]; then
  az extension add --name application-insights --only-show-errors -o none 2>/dev/null || true
  WS_ID=$(az monitor log-analytics workspace show -g "$RESOURCE_GROUP" -n "$LOGIC_APP-logs" --query id -o tsv 2>/dev/null \
    || az monitor log-analytics workspace create -g "$RESOURCE_GROUP" -n "$LOGIC_APP-logs" -l "$LOCATION" --query id -o tsv)
  AI=$(az monitor app-insights component create --app "$LOGIC_APP" -g "$RESOURCE_GROUP" -l "$LOCATION" --kind web --application-type web \
    --workspace "$(echo "$WS_ID" | tr -d '\r')" --query connectionString -o tsv | tr -d '\r')
  az logicapp config appsettings set -g "$RESOURCE_GROUP" -n "$LOGIC_APP" --settings "APPLICATIONINSIGHTS_CONNECTION_STRING=$AI" -o none
  echo "Application Insights connected"
fi

# The host's settings for Logic Apps with .NET 10 local functions (Microsoft, Nov 2026), and the workflow's own
SETTINGS=(APP_KIND=workflowApp FUNCTIONS_EXTENSION_VERSION=~4 FUNCTIONS_WORKER_RUNTIME=dotnet
  FUNCTIONS_INPROC_NET8_ENABLED=1 LOGIC_APPS_CUSTOMCODE_DOTNETVERSION=net10.0 AzureWebJobsFeatureFlags=EnableMultiLanguageWorker
  AzureFunctionsJobHost__extensionBundle__id=Microsoft.Azure.Functions.ExtensionBundle.Workflows
  "AzureFunctionsJobHost__extensionBundle__version=[1.*, 2.0.0)")
for VAR in $(compgen -v APPSETTING_ || true); do
  if [[ -n "${!VAR}" ]]; then SETTINGS+=("${VAR#APPSETTING_}=${!VAR}"); else echo "App setting ${VAR#APPSETTING_}: no repo secret — keeps its value in Azure"; fi
done
az logicapp config appsettings set -g "$RESOURCE_GROUP" -n "$LOGIC_APP" --settings "${SETTINGS[@]}" -o none
echo "App settings: $(for S in "${SETTINGS[@]}"; do printf '%s ' "${S%%=*}"; done)"

echo "3. Deploy"
# What runs: the workflows, host.json, connections, parameters, Artifacts/ and lib/custom/ — not what .funcignore lists
EXCLUDE=('.git/*' '.github/*' 'replay/*')
if [[ -f .funcignore ]]; then
  while IFS= read -r LINE || [[ -n "$LINE" ]]; do
    LINE="${LINE%%#*}"; LINE="${LINE//[$'\t\r ']/}"
    [[ -z "$LINE" ]] && continue
    if [[ "$LINE" == */ ]]; then EXCLUDE+=("${LINE}*"); else EXCLUDE+=("$LINE"); fi
  done < .funcignore
fi
rm -f /tmp/logicapp.zip
zip -qr /tmp/logicapp.zip . -x "${EXCLUDE[@]}"
az logicapp deployment source config-zip -g "$RESOURCE_GROUP" -n "$LOGIC_APP" --src /tmp/logicapp.zip -o none
echo "Deployed: $LOGIC_APP (workflow $WORKFLOW). Its trigger URL holds a signature, so it is not printed: the portal's"
echo "workflow Overview → Workflow URL, or API Management in front of it."
# The app's name and workflow for the workflow's next jobs (a landscape's API Management wiring)
if [[ -n "${GITHUB_OUTPUT:-}" ]]; then
  echo "app=$LOGIC_APP" >> "$GITHUB_OUTPUT"
  echo "workflow=$WORKFLOW" >> "$GITHUB_OUTPUT"
fi
