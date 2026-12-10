#!/usr/bin/env bash
# Provisions or updates the production infrastructure (ADR-0011, docs/deployment.md). Idempotent: safe to re-run.
#
#   az login && infra/deploy.sh
#
# Environment variables (all optional):
#   RESOURCE_GROUP     default rg-coachdili-prod
#   LOCATION           default switzerlandnorth
#   CUSTOM_HOST_NAMES  comma-separated, e.g. coachdili.ch,www.coachdili.ch. Only set once the DNS records exist.
#   TRAINER_EMAIL      login of the seeded trainer account, default info@coachdili.ch
set -euo pipefail

RESOURCE_GROUP="${RESOURCE_GROUP:-rg-coachdili-prod}"
LOCATION="${LOCATION:-switzerlandnorth}"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
OPTIONAL_SECRETS="stripe-secret-key stripe-webhook-secret seed-trainer-password"
export CUSTOM_HOST_NAMES="${CUSTOM_HOST_NAMES:-}"
export TRAINER_EMAIL="${TRAINER_EMAIL:-info@coachdili.ch}"

log() { printf '\n==> %s\n' "$*"; }

secret_exists() { az keyvault secret show --vault-name "$1" --name "$2" --query id -o tsv >/dev/null 2>&1; }

# Writes a secret without putting its value on the command line. Retries while a new role assignment propagates.
set_secret() {
  local vault="$1" name="$2" value="$3" file attempt
  file="$(mktemp)"
  printf '%s' "$value" >"$file"
  for attempt in 1 2 3 4 5 6; do
    if az keyvault secret set --vault-name "$vault" --name "$name" --file "$file" --encoding utf-8 --output none 2>/dev/null; then
      rm -f "$file"
      return 0
    fi
    echo "   Key Vault not writable yet (role assignment propagating), retry $attempt/6 in 20s…"
    sleep 20
  done
  rm -f "$file"
  echo "Could not write secret $name to $vault." >&2
  return 1
}

configured_optional_secrets() {
  local vault="$1" result="" name
  for name in $OPTIONAL_SECRETS; do
    if secret_exists "$vault" "$name"; then result="${result:+$result,}$name"; fi
  done
  printf '%s' "$result"
}

# Prints the deployment outputs as JSON. They are read from the finished deployment: the stdout of
# "az deployment group create" can be empty after long runs. "|| return 1" is required: set -e is not
# active inside $(deploy), so a failed deployment would otherwise continue with empty outputs.
deploy() {
  local name
  name="coachdili-$(date +%Y%m%d%H%M%S)"
  log "Deploying infra/main.bicep to $RESOURCE_GROUP ($name)" >&2
  az deployment group create \
    --resource-group "$RESOURCE_GROUP" \
    --name "$name" \
    --parameters "$SCRIPT_DIR/main.bicepparam" \
    --output none || return 1
  az deployment group show --resource-group "$RESOURCE_GROUP" --name "$name" --query properties.outputs --output json
}

# Allows every possible outbound IP of the web app to reach PostgreSQL. Only missing rules are created.
sync_postgres_firewall() {
  local server="$1" webapp="$2" existing ip
  log "PostgreSQL firewall rules for the App Service outbound IPs"
  existing="$(az postgres flexible-server firewall-rule list --resource-group "$RESOURCE_GROUP" --server-name "$server" \
    --query "[].startIpAddress" --output tsv)"
  for ip in $(az webapp show --resource-group "$RESOURCE_GROUP" --name "$webapp" \
    --query possibleOutboundIpAddresses --output tsv | tr ',' ' '); do
    if grep -qxF "$ip" <<<"$existing"; then continue; fi
    echo "   adding $ip"
    az postgres flexible-server firewall-rule create --resource-group "$RESOURCE_GROUP" --server-name "$server" \
      --name "app-service-${ip//./-}" --start-ip-address "$ip" --end-ip-address "$ip" --output none
  done
}

output() { python3 -c "import json,sys; print(json.load(sys.stdin)['$1']['value'])" <<<"$OUTPUTS"; }

command -v az >/dev/null || { echo "Azure CLI (az) is required: https://aka.ms/azcli" >&2; exit 1; }
az account show --query "{subscription:name, id:id}" --output table

log "Resource group $RESOURCE_GROUP ($LOCATION)"
az group create --name "$RESOURCE_GROUP" --location "$LOCATION" --output none

ADMIN_PRINCIPAL_ID="$(az ad signed-in-user show --query id -o tsv)"
export ADMIN_PRINCIPAL_ID

VAULT="$(az keyvault list --resource-group "$RESOURCE_GROUP" --query "[0].name" -o tsv)"
if [[ -n "$VAULT" ]] && secret_exists "$VAULT" postgres-admin-password; then
  POSTGRES_ADMIN_PASSWORD="$(az keyvault secret show --vault-name "$VAULT" --name postgres-admin-password --query value -o tsv)"
else
  POSTGRES_ADMIN_PASSWORD="$(openssl rand -base64 48 | tr -dc 'A-Za-z0-9' | cut -c1-32)"
fi
export POSTGRES_ADMIN_PASSWORD

# Keep the image the deploy workflow put there; a re-run must not roll the app back to the placeholder.
WEBAPP="$(az webapp list --resource-group "$RESOURCE_GROUP" --query "[0].name" -o tsv)"
CONTAINER_IMAGE=""
if [[ -n "$WEBAPP" ]]; then
  CONTAINER_IMAGE="$(az webapp config show --resource-group "$RESOURCE_GROUP" --name "$WEBAPP" --query linuxFxVersion -o tsv)"
  CONTAINER_IMAGE="${CONTAINER_IMAGE#DOCKER|}"
  if [[ "$CONTAINER_IMAGE" == mcr.microsoft.com/* ]]; then CONTAINER_IMAGE=""; fi
fi
export CONTAINER_IMAGE

CONFIGURED_SECRETS=""
if [[ -n "$VAULT" ]]; then CONFIGURED_SECRETS="$(configured_optional_secrets "$VAULT")"; fi
export CONFIGURED_SECRETS

echo "   The first run takes ~10–15 minutes (PostgreSQL)."
OUTPUTS="$(deploy)"
VAULT="$(output keyVaultName)"
WEBAPP="$(output webAppName)"
DEFAULT_HOST="$(output webAppDefaultHostName)"
sync_postgres_firewall "$(output postgresServerName)" "$WEBAPP"

log "Secrets in Key Vault $VAULT"
if ! secret_exists "$VAULT" smtp-password; then
  read -rsp "SMTP password for info@coachdili.ch (Infomaniak): " value; echo
  [[ -n "$value" ]] || { echo "The SMTP password is required." >&2; exit 1; }
  set_secret "$VAULT" smtp-password "$value"
fi
for name in $OPTIONAL_SECRETS; do
  if secret_exists "$VAULT" "$name"; then
    echo "   $name: set"
    continue
  fi
  read -rsp "$name (Enter to skip for now): " value; echo
  if [[ -n "$value" ]]; then set_secret "$VAULT" "$name" "$value"; fi
done

NEW_CONFIGURED_SECRETS="$(configured_optional_secrets "$VAULT")"
if [[ "$NEW_CONFIGURED_SECRETS" != "$CONFIGURED_SECRETS" ]]; then
  CONFIGURED_SECRETS="$NEW_CONFIGURED_SECRETS"
  OUTPUTS="$(deploy)"
fi

log "Restarting $WEBAPP (reloads Key Vault references)"
az webapp restart --resource-group "$RESOURCE_GROUP" --name "$WEBAPP" --output none

github_environment() {
  local repo app_host
  repo="$(gh repo view --json nameWithOwner -q .nameWithOwner)" || return 1
  gh api --method PUT "repos/$repo/environments/production" --silent || return 1
  gh variable set AZURE_CLIENT_ID --env production --body "$(output deployClientId)" || return 1
  gh variable set AZURE_TENANT_ID --env production --body "$(az account show --query tenantId -o tsv)" || return 1
  gh variable set AZURE_SUBSCRIPTION_ID --env production --body "$(az account show --query id -o tsv)" || return 1
  gh variable set AZURE_RESOURCE_GROUP --env production --body "$RESOURCE_GROUP" || return 1
  gh variable set ACR_NAME --env production --body "$(output registryName)" || return 1
  gh variable set WEBAPP_NAME --env production --body "$WEBAPP" || return 1
  gh variable set POSTGRES_SERVER_NAME --env production --body "$(output postgresServerName)" || return 1
  gh variable set KEY_VAULT_NAME --env production --body "$VAULT" || return 1
  app_host="${CUSTOM_HOST_NAMES%%,*}"
  gh variable set APP_URL --env production --body "https://${app_host:-$DEFAULT_HOST}" || return 1
}

log "GitHub environment 'production' and its variables"
# Needs admin rights on the repository (gh auth switch to the owner account if several accounts are logged in).
if ! command -v gh >/dev/null || ! github_environment; then
  echo "   Could not configure GitHub. Set the variables manually (docs/deployment.md §2)." >&2
fi

log "Done. App: https://$DEFAULT_HOST"
cat <<EOF

DNS records for the custom domain (docs/deployment.md §3):
  coachdili.ch          A      $(dig +short "$DEFAULT_HOST" | tail -n 1)
  asuid.coachdili.ch    TXT    $(output customDomainVerificationId)
  www.coachdili.ch      CNAME  $DEFAULT_HOST
  asuid.www.coachdili.ch TXT   $(output customDomainVerificationId)
EOF
