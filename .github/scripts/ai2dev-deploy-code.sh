#!/usr/bin/env bash
# One interface of the landscape: its code built and deployed to the app the Bicep deploy made (written by AI2Dev).
#   ai2dev-deploy-code.sh function <folder> <the function project's .csproj, in the folder>
#   ai2dev-deploy-code.sh logicapp <folder>
# Environment: RESOURCE_GROUP, REPO (owner/name), BRANCH — the app is the one tagged with them and the folder.
set -euo pipefail
KIND="$1"; FOLDER="$2"; CSPROJ="${3:-}"
ROOT="${GITHUB_WORKSPACE:-$(pwd)}"
[[ -d "$ROOT/$FOLDER" ]] || { echo "::error::The folder $FOLDER is not in the repository"; exit 1; }
for CMD in az dotnet zip; do command -v "$CMD" >/dev/null || { echo "::error::$CMD not found"; exit 1; }; done

APP=$(az resource list -g "$RESOURCE_GROUP" --resource-type Microsoft.Web/sites \
  --query "[?tags.\"ai2dev-folder\"=='$FOLDER' && tags.\"ai2dev-branch\"=='$BRANCH' && tags.\"ai2dev-repo\"=='$REPO'].name | [0]" -o tsv | tr -d '\r')
[[ -n "$APP" ]] || { echo "::error::No app of this branch is tagged with the folder $FOLDER: did the infrastructure job deploy it?"; exit 1; }
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT

# A new app's identity and roles take a moment to work everywhere: the upload is tried again
deploy_zip() { # $1 functionapp | logicapp, $2 the zip
  local TRY
  for TRY in 1 2 3 4 5 6; do
    if az "$1" deployment source config-zip -g "$RESOURCE_GROUP" -n "$APP" --src "$2" -o none 2>"$WORK/err.txt"; then return 0; fi
    echo "Upload try $TRY: $(head -c 300 "$WORK/err.txt")"
    sleep 20
  done
  echo "::error::The code could not be deployed to $APP"
  cat "$WORK/err.txt"
  exit 1
}

if [[ "$KIND" == function ]]; then
  [[ -f "$ROOT/$FOLDER/$CSPROJ" ]] || { echo "::error::$FOLDER/$CSPROJ not found"; exit 1; }
  echo "Function app $APP: building $CSPROJ"
  dotnet publish "$ROOT/$FOLDER/$CSPROJ" -c Release -o "$WORK/publish" -nologo -v:q
  (cd "$WORK/publish" && zip -qr "$WORK/app.zip" .)
  deploy_zip functionapp "$WORK/app.zip"
elif [[ "$KIND" == logicapp ]]; then
  cd "$ROOT/$FOLDER"
  echo "Logic App $APP: the local functions (.NET 10)"
  SDK=$(dotnet --list-sdks | awk '/^10\./ {print $1}' | tail -n 1)
  [[ -n "$SDK" ]] || { echo "::error::no .NET 10 SDK on the runner"; exit 1; }
  (cd Functions && dotnet new globaljson --sdk-version "$SDK" --roll-forward latestFeature --force >/dev/null)
  dotnet build Functions/Functions.csproj -c Release -nologo -v:q
  [[ -f lib/custom/net10.0/Functions.dll ]] || { echo "::error::the local functions were not built into lib/custom/net10.0"; exit 1; }
  rm -f Functions/global.json
  # What runs: the workflows, host.json, connections, parameters, Artifacts/ and lib/custom/ — not what .funcignore lists
  EXCLUDE=('.git/*' '.github/*' 'replay/*')
  if [[ -f .funcignore ]]; then
    while IFS= read -r LINE || [[ -n "$LINE" ]]; do
      LINE="${LINE%%#*}"; LINE="${LINE//[$'\t\r ']/}"
      [[ -z "$LINE" ]] && continue
      if [[ "$LINE" == */ ]]; then EXCLUDE+=("${LINE}*"); else EXCLUDE+=("$LINE"); fi
    done < .funcignore
  fi
  zip -qr "$WORK/app.zip" . -x "${EXCLUDE[@]}"
  deploy_zip logicapp "$WORK/app.zip"
else
  echo "::error::Unknown kind $KIND (function or logicapp)"
  exit 1
fi
echo "Deployed: $FOLDER → $APP"
