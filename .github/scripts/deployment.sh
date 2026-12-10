#!/bin/bash
set -euo pipefail

# =============================
# Azure .NET Function Build + Deploy (Production)
# Function name = Project name (auto-detected)
# =============================

# === Input Arguments ===
GIT_REPO=$1
BRANCH=$2
RESOURCE_GROUP=$3
LOCATION=$4
STORAGE_ACCOUNT=$5
DOTNET_VERSION=$6

echo "-------------------------------------------------------"
echo "GIT_REPO        = $GIT_REPO"
echo "BRANCH          = $BRANCH"
echo "RESOURCE_GROUP  = $RESOURCE_GROUP"
echo "LOCATION        = $LOCATION"
echo "STORAGE_ACCOUNT = $STORAGE_ACCOUNT"
echo "DOTNET_VERSION  = $DOTNET_VERSION"
echo "-------------------------------------------------------"

# === Preflight Checks ===
echo "Checking dependencies..."
for cmd in az git zip dotnet; do
  command -v $cmd >/dev/null || {
    echo "ERROR: $cmd not found"
    exit 1
  }
done

# === Parse .NET version ===
CLEANED="$(echo "$DOTNET_VERSION" | tr -cd '0-9.')"
DOTNET_MAJOR_MINOR="$CLEANED"

if [[ "$DOTNET_MAJOR_MINOR" =~ ^[0-9]+$ ]]; then
  DOTNET_MAJOR_MINOR="$DOTNET_MAJOR_MINOR.0"
fi

# === Step 1: Clone Repo to temp ===
TEMP_DIR="/tmp/azure-temp-$(date +%s)"

echo "Cloning repository..."
rm -rf "$TEMP_DIR"

git clone -b "$BRANCH" "$GIT_REPO" "$TEMP_DIR" --depth=1

cd "$TEMP_DIR"

# === Step 2: Detect correct csproj ===

REPO_NAME=$(basename "$GIT_REPO" .git)

echo "Detecting project file..."

echo "Detecting project file..."

# Find real Azure Function project (exclude build artifacts)
CSPROJ_PATH=$(
find . -type f -name "*.csproj" \
  ! -path "*/obj/*" \
  ! -path "*/bin/*" \
  ! -iname "*workerextensions.csproj" \
  ! -iname "*test*.csproj" \
  ! -iname "*tests*.csproj" \
  | head -n 1
)

if [[ -z "$CSPROJ_PATH" ]]; then
  echo "ERROR: No valid Azure Function project found"
  exit 1
fi

PROJECT_NAME=$(basename "$CSPROJ_PATH" .csproj)

# Function App and storage account names are globally unique across Azure.
# Derive them from repo + branch + .NET version: different projects never
# collide, and redeploys of the same branch reuse the same resources.
NAME_HASH=$(printf '%s|%s|%s' "$GIT_REPO" "$BRANCH" "$DOTNET_MAJOR_MINOR" | sha256sum | cut -c1-8)
FUNCTION_APP_NAME="${PROJECT_NAME}-${NAME_HASH}"

# "auto" (or empty) = derive; any other value is used as given
if [[ -z "$STORAGE_ACCOUNT" || "$STORAGE_ACCOUNT" == "auto" || "$STORAGE_ACCOUNT" == "mystorageaccount123" ]]; then
  PROJECT_SLUG=$(echo "$PROJECT_NAME" | tr '[:upper:]' '[:lower:]' | tr -cd 'a-z0-9' | cut -c1-13)
  STORAGE_ACCOUNT="st${PROJECT_SLUG}${NAME_HASH}"
fi
echo "Storage Account: $STORAGE_ACCOUNT"

echo "Project detected: $PROJECT_NAME"
echo "Function App Name: $FUNCTION_APP_NAME"
echo "Project path: $CSPROJ_PATH"

BUILD_DIR="/tmp/azure-build-$FUNCTION_APP_NAME"
ZIP_NAME="$FUNCTION_APP_NAME.zip"

echo "Project detected: $PROJECT_NAME"
echo "Function App Name: $FUNCTION_APP_NAME"

# Move repo to final build location
rm -rf "$BUILD_DIR"
mv "$TEMP_DIR" "$BUILD_DIR"

cd "$BUILD_DIR"

# === Extract routes (ROBUST) ===
echo "Extracting routes..."

ROUTE_MAP=$(
awk '
BEGIN {
  fn=""
}

# Capture Function name
/\[Function\(/ {
  match($0, /\[Function\("([^"]+)"\)/, f)
  if (f[1]) {
    fn = f[1]
  }
}

# Capture HttpTrigger (can be on same OR different line)
/HttpTrigger/ {
  match($0, /"([^"]+)"/, m)
  match($0, /Route *= *"([^"]+)"/, r)

  if (fn != "" && m[1] && r[1]) {
    printf "%s,%s,%s\n", fn, m[1], r[1]
  }
}
' $(find . -name "*.cs")
)

if [[ -z "$ROUTE_MAP" ]]; then
  echo "ERROR: No functions found"
  exit 1
fi

echo "$ROUTE_MAP"

# === Step 4: Load Postgres connection ===

# The function project's folder: next to its .csproj (added by the migration)
LOCAL_SETTINGS_FILE="$(dirname "$CSPROJ_PATH")/local.settings.json"

if [[ ! -f "$LOCAL_SETTINGS_FILE" ]]; then
  echo "ERROR: local.settings.json not found"
  exit 1
fi

POSTGRES_CONNECTION=$(
awk -F': *"' '
/PostgresConnectionString/ {
  gsub(/",?$/, "", $2);
  print $2
}
' "$LOCAL_SETTINGS_FILE"
)

# === Step 5: Detect Azure Functions runtime ===

AZURE_FUNCTIONS_VERSION=$(
awk -F'[<>]' '
/AzureFunctionsVersion/ {
  gsub(/v/, "", $3);
  print $3
}
' "$CSPROJ_PATH"
)

echo "Functions runtime: v$AZURE_FUNCTIONS_VERSION"

# === Step 6: Build & Publish ===

echo "Publishing project..."

dotnet restore "$CSPROJ_PATH"

dotnet publish "$CSPROJ_PATH" \
  -c Release \
  -o "$BUILD_DIR/publish"
  
# Verify metadata exists (.NET isolated worker)

if grep -q '"workerIndexing"[[:space:]]*:[[:space:]]*"true"' "$BUILD_DIR/publish/worker.config.json" 2>/dev/null; then
  echo "Detected worker indexing (worker.config.json): the worker lists its functions (added by the migration)"
elif [[ -f "$BUILD_DIR/publish/functions.metadata" ]]; then
  echo "Detected .NET isolated metadata (functions.metadata)"
elif find "$BUILD_DIR/publish" -name "function.json" | grep -q .; then
  echo "Detected legacy metadata (function.json)"
else
  echo "ERROR: No Azure Functions metadata found"
  exit 1
fi

# === Step 7: Zip ===

cd "$BUILD_DIR/publish"

ls -l "$BUILD_DIR/publish"

zip -r "$BUILD_DIR/$ZIP_NAME" . >/dev/null

cd "$BUILD_DIR"

# === Step 8: Ensure Azure resources ===

echo "Ensuring Azure resources..."

az account show >/dev/null

az group create \
  --name "$RESOURCE_GROUP" \
  --location "$LOCATION" -o none

# Normalize storage name
STORAGE_ACCOUNT=$(echo "$STORAGE_ACCOUNT" \
  | tr '[:upper:]' '[:lower:]' \
  | tr -cd 'a-z0-9' \
  | cut -c1-23)

# Create storage if missing
STORAGE_EXISTS=$(az storage account show \
  --name "$STORAGE_ACCOUNT" \
  --resource-group "$RESOURCE_GROUP" \
  --query "name" -o tsv 2>/dev/null || echo "")

if [[ -z "$STORAGE_EXISTS" ]]; then

  echo "Creating storage account..."

  az storage account create \
    --name "$STORAGE_ACCOUNT" \
    --location "$LOCATION" \
    --resource-group "$RESOURCE_GROUP" \
    --sku Standard_LRS -o none
else
  echo "Storage exists."
fi

# Create function app if missing
APP_EXISTS=$(az functionapp show \
  --name "$FUNCTION_APP_NAME" \
  --resource-group "$RESOURCE_GROUP" \
  --query "name" -o tsv 2>/dev/null || echo "")

if [[ -z "$APP_EXISTS" ]]; then

  echo "Creating Function App..."

  # Flex Consumption: the .NET version as this region lists it (added by the migration)
  FLEX_VERSIONS=$(az functionapp list-flexconsumption-runtimes --location "$LOCATION" --runtime dotnet-isolated \
    --query "[].version" -o tsv 2>/dev/null | tr -d '\r' || true)
  FLEX_VERSION=$(grep -E "^${DOTNET_MAJOR_MINOR%%.*}(\.|$)" <<< "$FLEX_VERSIONS" | head -n 1 || true)
  if [[ -z "$FLEX_VERSION" ]]; then
    echo "::error::Flex Consumption in $LOCATION has no dotnet-isolated $DOTNET_MAJOR_MINOR (it lists: $(echo ${FLEX_VERSIONS:-nothing})). Set the AZURE_REGION secret to a region from: az functionapp list-flexconsumption-locations"
    exit 1
  fi
  DOTNET_MAJOR_MINOR="$FLEX_VERSION"

  az functionapp create \
    --name "$FUNCTION_APP_NAME" \
    --storage-account "$STORAGE_ACCOUNT" \
    --resource-group "$RESOURCE_GROUP" \
    --flexconsumption-location "$LOCATION" \
    --runtime dotnet-isolated \
    --runtime-version "$DOTNET_MAJOR_MINOR" -o none
else
  echo "Function App exists."
fi

# PostgresConnectionString only when the project's local.settings.json has one (added by the migration): a migrated
# PI/PO interface reads its own settings
if [[ -n "$POSTGRES_CONNECTION" ]]; then
  az functionapp config appsettings set \
    --name "$FUNCTION_APP_NAME" \
    --resource-group "$RESOURCE_GROUP" \
    --settings PostgresConnectionString="$POSTGRES_CONNECTION" -o none
fi

# === HTTPS only, TLS 1.2 or later (added by the migration) ===
# az functionapp create sets neither: plain HTTP would reach the function and older TLS would be accepted
az functionapp update --name "$FUNCTION_APP_NAME" --resource-group "$RESOURCE_GROUP" --set httpsOnly=true -o none
az functionapp config set --name "$FUNCTION_APP_NAME" --resource-group "$RESOURCE_GROUP" --min-tls-version 1.2 -o none
echo "HTTPS only, TLS 1.2 or later: set"

# === Private network: AZURE_SUBNET_ID (added by the migration) ===
# With the repo secret AZURE_SUBNET_ID (a subnet's resource ID; the subnet delegated to Microsoft.App/environments, /27 or
# larger) the app joins that subnet: its calls to private addresses go through the network — over VPN or ExpressRoute
# to on-premises systems — and a NAT gateway on the subnet gives its calls one fixed public IP
if [[ -n "${AZURE_SUBNET_ID:-}" ]]; then
  CURRENT_SUBNET=$(az functionapp vnet-integration list --name "$FUNCTION_APP_NAME" --resource-group "$RESOURCE_GROUP" \
    --query "[0].vnetResourceId" -o tsv 2>/dev/null | tr -d '\r' || true)
  if [[ "${CURRENT_SUBNET,,}" != "${AZURE_SUBNET_ID,,}" ]]; then
    az functionapp vnet-integration add --name "$FUNCTION_APP_NAME" --resource-group "$RESOURCE_GROUP" \
      --vnet "${AZURE_SUBNET_ID%/subnets/*}" --subnet "$AZURE_SUBNET_ID" -o none \
      || { echo "::error::The app could not join the subnet in AZURE_SUBNET_ID. The deploy's identity needs to join it (Network Contributor on the subnet when it is in another resource group), and the subnet must be delegated to Microsoft.App/environments"; exit 1; }
  fi
  echo "Private network: the app is in subnet ${AZURE_SUBNET_ID##*/subnets/}"
else
  echo "Private network: none (set the AZURE_SUBNET_ID repo secret to join a subnet)"
fi

# === Application Insights: the app's logs and requests, in its resource group (added by the migration) ===
AI_SET=$(az functionapp config appsettings list --name "$FUNCTION_APP_NAME" --resource-group "$RESOURCE_GROUP" \
  --query "length([?name=='APPLICATIONINSIGHTS_CONNECTION_STRING' && value])" -o tsv 2>/dev/null || echo 0)
if [[ "$AI_SET" == "0" ]]; then
  az extension add --name application-insights --only-show-errors -o none 2>/dev/null || true
  WORKSPACE_NAME="$(echo "$FUNCTION_APP_NAME" | cut -c1-58)-logs"
  WORKSPACE_ID=$(az monitor log-analytics workspace show --resource-group "$RESOURCE_GROUP" --workspace-name "$WORKSPACE_NAME" \
    --query id -o tsv 2>/dev/null || az monitor log-analytics workspace create --resource-group "$RESOURCE_GROUP" \
    --workspace-name "$WORKSPACE_NAME" --location "$LOCATION" --query id -o tsv 2>/dev/null || true)
  AI_CONNECTION=""
  if [[ -n "$WORKSPACE_ID" ]]; then
    AI_CONNECTION=$(az monitor app-insights component show --app "$FUNCTION_APP_NAME" --resource-group "$RESOURCE_GROUP" \
      --query connectionString -o tsv 2>/dev/null || az monitor app-insights component create --app "$FUNCTION_APP_NAME" \
      --resource-group "$RESOURCE_GROUP" --location "$LOCATION" --kind web --application-type web \
      --workspace "$WORKSPACE_ID" --query connectionString -o tsv 2>/dev/null || true)
  fi
  if [[ -n "$AI_CONNECTION" ]]; then
    az functionapp config appsettings set --name "$FUNCTION_APP_NAME" --resource-group "$RESOURCE_GROUP" \
      --settings APPLICATIONINSIGHTS_CONNECTION_STRING="$AI_CONNECTION" -o none
    echo "Application Insights connected: $FUNCTION_APP_NAME (workspace $WORKSPACE_NAME)"
  else
    echo "::warning::Application Insights could not be created in $RESOURCE_GROUP: the app runs without it. Check that the subscription has the Microsoft.Insights and Microsoft.OperationalInsights resource providers registered."
  fi
fi

# === App settings the code reads (added by the migration) ===
# The workflow passes each one as APPSETTING_<name> from the repo secret of the same name (the value may be a Key Vault
# reference); a setting without a secret keeps its value in Azure.
APP_SETTINGS=()
for VAR in $(compgen -v APPSETTING_ || true); do
  if [[ -n "${!VAR}" ]]; then
    APP_SETTINGS+=("${VAR#APPSETTING_}=${!VAR}")
  else
    echo "App setting ${VAR#APPSETTING_}: no repo secret with this name — keeps the value set in Azure"
  fi
done
if (( ${#APP_SETTINGS[@]} )); then
  echo "App settings from repo secrets: $(for S in "${APP_SETTINGS[@]}"; do printf '%s ' "${S%%=*}"; done)"
  az functionapp config appsettings set \
    --name "$FUNCTION_APP_NAME" \
    --resource-group "$RESOURCE_GROUP" \
    --settings "${APP_SETTINGS[@]}" -o none
fi

# === Step 9: Deploy ===

echo "Deploying..."

az functionapp deployment source config-zip \
  --src "$BUILD_DIR/$ZIP_NAME" \
  --name "$FUNCTION_APP_NAME" \
  --resource-group "$RESOURCE_GROUP" -o none

# Restart to ensure visibility
az functionapp restart \
  --name "$FUNCTION_APP_NAME" \
  --resource-group "$RESOURCE_GROUP"

sleep 5

# === Step 10: Get URL ===

APP_URL=$(az functionapp show \
  --name "$FUNCTION_APP_NAME" \
  --resource-group "$RESOURCE_GROUP" \
  --query defaultHostName -o tsv)

# The app's address (added by the migration): a new Flex Consumption app can be without defaultHostName for a while
for TRY in 1 2 3 4 5 6; do
  [[ -n "$APP_URL" ]] && break
  sleep 10
  APP_URL=$(az functionapp show --name "$FUNCTION_APP_NAME" --resource-group "$RESOURCE_GROUP" \
    --query "defaultHostName || hostNames[0]" -o tsv 2>/dev/null || true)
  [[ -n "$APP_URL" ]] || APP_URL=$(az resource show --resource-group "$RESOURCE_GROUP" --name "$FUNCTION_APP_NAME" \
    --resource-type Microsoft.Web/sites --query "properties.defaultHostName" -o tsv 2>/dev/null || true)
done
if [[ -z "$APP_URL" ]]; then
  APP_URL="$FUNCTION_APP_NAME.azurewebsites.net"
  echo "::warning::Azure did not report the app's host name: the URLs below assume $APP_URL (check Overview, Default domain, in the portal)"
fi

# No function key in the log (added by the migration): a log is readable by everyone with the repository. Callers send
# the key as the header x-functions-key (Function App → App keys).
echo "Every function needs its key: header x-functions-key (Function App → App keys)"

echo "-------------------------------------------------------"
echo "Deployment complete"
echo "-------------------------------------------------------"

# The route prefix in host.json — "api" when it sets none (added by the migration)
ROUTE_PREFIX=api
HOST_JSON="$(dirname "$CSPROJ_PATH")/host.json"
if grep -q '"routePrefix"' "$HOST_JSON" 2>/dev/null; then
  ROUTE_PREFIX=$(grep -o '"routePrefix"[[:space:]]*:[[:space:]]*"[^"]*"' "$HOST_JSON" | sed 's/.*"\([^"]*\)"$/\1/' || true)
fi

while IFS=',' read -r FN METHOD ROUTE; do
  echo "$METHOD https://$APP_URL/${ROUTE_PREFIX:+$ROUTE_PREFIX/}$ROUTE"
done <<< "$ROUTE_MAP"

echo "-------------------------------------------------------"