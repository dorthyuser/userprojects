#!/usr/bin/env bash
# The platform's names for a job of the landscape's workflow (written by AI2Dev): the outputs of the setup's deployment
# stack (setup/platform.bicep) into the job's environment — Key Vault's name, the subnets, the file storage, API
# Management, the NAT gateway's IP. Nothing secret. Environment: RESOURCE_GROUP, PLATFORM_STACK.
set -euo pipefail
OUT=$(az stack group show -g "$RESOURCE_GROUP" -n "$PLATFORM_STACK" --query outputs -o json 2>/dev/null) || {
  echo "::error::The landscape's platform (the deployment stack $PLATFORM_STACK) is not in the resource group: run setup/azure-setup.sh first (README.md, step 1)"
  exit 1
}
value() { # $1 output name (any case) → its value; an object as JSON
  jq -r --arg k "$1" 'to_entries | map(select((.key | ascii_downcase) == ($k | ascii_downcase))) | (.[0].value.value // "")
    | if type == "object" or type == "array" then tojson else tostring end' <<< "$OUT"
}
{
  echo "AI2DEV_KEY_VAULT=$(value keyVaultName)"
  echo "AI2DEV_SUBNET_IDS=$(value subnetIds)"
  echo "AI2DEV_STORAGE_ACCOUNT=$(value storageAccountName)"
  echo "API_MANAGEMENT=$(value apiManagementName)"
  echo "AI2DEV_NAT_IP=$(value natIp)"
} >> "${GITHUB_ENV:-/dev/stdout}"
echo "Platform $PLATFORM_STACK: Key Vault $(value keyVaultName), API Management $(value apiManagementName || true), outbound IP $(value natIp || true)"
