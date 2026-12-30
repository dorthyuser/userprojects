#!/usr/bin/env bash
# One flow: its code built and deployed to the Function app the Bicep deploy made (written by AI2Dev) — only when it
# changed: a flow whose folder is the one deployed last, in an app that runs it, is left as it is.
#   deploy-code.sh <folder> <the function project's .csproj, in the folder>
# Environment: RESOURCE_GROUP, REPO (owner/name), BRANCH; FORCE=true deploys an unchanged flow too.
# Step output: deployed=true | false (a run-once flow runs after a deploy only).
set -euo pipefail
cd "${GITHUB_WORKSPACE:-$(pwd)}"
source .github/scripts/ai2dev-cpi/lib.sh
FOLDER="$1"; CSPROJ="$2"
[[ -f "$FOLDER/$CSPROJ" ]] || { echo "::error::$FOLDER/$CSPROJ is not in the repository"; exit 1; }
for CMD in az dotnet zip git; do command -v "$CMD" >/dev/null || { echo "::error::$CMD not found"; exit 1; }; done
result() { echo "deployed=$1" >> "${GITHUB_OUTPUT:-/dev/null}"; }

APP=$(app_of "$FOLDER")
[[ -n "$APP" ]] || { echo "::error::No app of this branch is tagged with the folder $FOLDER: did the infrastructure job deploy it?"; exit 1; }

# What the app runs: kept as a deployment record of the resource group, so it goes when the resource group goes
RECORD="ai2dev-code-$APP"
TREE=$(git rev-parse "HEAD:$FOLDER")
LAST=$(az deployment group show -g "$RESOURCE_GROUP" -n "$RECORD" --query properties.outputs.tree.value -o tsv 2>/dev/null | tr -d '\r' || true)
if [[ "${FORCE:-false}" != true && "$LAST" == "$TREE" && " $(functions_of "$APP") " == *" Ai2DevCheck "* ]]; then
  echo "Unchanged since its last deploy: $APP keeps running it"
  echo "- **$FOLDER**: unchanged, not deployed again" >> "${GITHUB_STEP_SUMMARY:-/dev/null}"
  result false
  exit 0
fi

WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
echo "Function app $APP: building $CSPROJ"
dotnet publish "$FOLDER/$CSPROJ" -c Release -o "$WORK/publish" -nologo -v:q
(cd "$WORK/publish" && zip -qr "$WORK/app.zip" .)

# A new app's identity and roles take a moment to work everywhere: the upload is tried again
DONE=""
for TRY in 1 2 3 4 5 6; do
  if az functionapp deployment source config-zip -g "$RESOURCE_GROUP" -n "$APP" --src "$WORK/app.zip" -o none 2>"$WORK/err.txt"; then DONE=1; break; fi
  echo "Upload try $TRY: $(head -c 300 "$WORK/err.txt")"
  sleep 20
done
[[ -n "$DONE" ]] || { echo "::error::The code could not be deployed to $APP"; cat "$WORK/err.txt"; exit 1; }
result true

cat > "$WORK/record.json" <<JSON
{"\$schema":"https://schema.management.azure.com/schemas/2019-04-01/deploymentTemplate.json#","contentVersion":"1.0.0.0",
 "resources":[],"outputs":{"tree":{"type":"string","value":"$TREE"},"commit":{"type":"string","value":"$(git rev-parse HEAD)"}}}
JSON
az deployment group create -g "$RESOURCE_GROUP" -n "$RECORD" --template-file "$WORK/record.json" -o none \
  || echo "::warning::What was deployed could not be recorded: the next run deploys $FOLDER again"
echo "Deployed: $FOLDER → $APP"
echo "- **$FOLDER**: deployed to \`$APP\`" >> "${GITHUB_STEP_SUMMARY:-/dev/null}"
