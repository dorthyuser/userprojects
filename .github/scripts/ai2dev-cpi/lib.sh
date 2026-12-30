# What the deploy's scripts share (written by AI2Dev; sourced, never run). Environment: RESOURCE_GROUP, REPO
# (owner/name), BRANCH — the apps are the ones the Bicep deploy tagged with them and the flow's folder.
ARM="https://management.azure.com"

# A key the scripts use: hidden in GitHub's log (the runner takes this line); run elsewhere, nothing is printed
mask() { [[ -n "${GITHUB_ACTIONS:-}" && -n "${1:-}" ]] && echo "::add-mask::$1"; return 0; }

app_of() { # $1 folder → its Function app's name, or nothing
  az resource list -g "$RESOURCE_GROUP" --resource-type Microsoft.Web/sites \
    --query "[?tags.\"ai2dev-folder\"=='$1' && tags.\"ai2dev-branch\"=='$BRANCH' && tags.\"ai2dev-repo\"=='$REPO'].name | [0]" -o tsv 2>/dev/null | tr -d '\r'
}

functions_of() { # $1 app → the functions its host loaded, on one line
  az functionapp function list -g "$RESOURCE_GROUP" -n "$1" --query "[].name" -o tsv 2>/dev/null | tr -d '\r' | sed 's#.*/##' | tr '\n' ' '
}

key_of() { # $1 app, $2 functionKeys.default | masterKey → the key (a new app's host takes a moment: asked again)
  local KEY TRY
  for TRY in $(seq 1 12); do
    KEY=$(az functionapp keys list -g "$RESOURCE_GROUP" -n "$1" --query "$2" -o tsv 2>/dev/null | tr -d '\r')
    [[ -n "$KEY" ]] && { printf '%s' "$KEY"; return 0; }
    sleep 10
  done
  return 1
}
