#!/usr/bin/env bash
# Prepares a Keycloak realm for the public "click to try" demo login. Idempotent; safe to run daily.
#
# - Enables direct access grants on the SPA client (this realm only).
# - Disables account clients and the UPDATE_PASSWORD action for the entire demo realm.
# - Disables brute-force protection (the demo password is public; lockouts would be a denial of service).
# - Disables and logs out any existing demo-admin account.
# - Creates demo-member if missing, reconciles credentials and direct realm roles.
# - Prints the member's Keycloak id for the corresponding app database User row.
#
# Only run this against the demo tenant's realm. Never against a real organization's realm.
#
# Usage: KEYCLOAK_ADMIN_PASSWORD=... DEMO_LOGIN_PASSWORD=... ./setup-demo-login.sh --realm <realm> [--keycloak-url URL]

set -euo pipefail

REALM=""
KEYCLOAK_URL="${KEYCLOAK_URL:-http://localhost:8080}"
ADMIN_USERNAME="${KEYCLOAK_ADMIN_USER:-admin}"
CLIENT_ID="student-registrar-spa"

while [ $# -gt 0 ]; do
  case "$1" in
    --realm) REALM="$2"; shift 2 ;;
    --keycloak-url) KEYCLOAK_URL="$2"; shift 2 ;;
    --admin-username) ADMIN_USERNAME="$2"; shift 2 ;;
    --client-id) CLIENT_ID="$2"; shift 2 ;;
    *) echo "Unknown argument: $1" >&2; exit 2 ;;
  esac
done

[ -n "$REALM" ] || { echo "--realm is required" >&2; exit 2; }
[ -n "${KEYCLOAK_ADMIN_PASSWORD:-}" ] || { echo "Set KEYCLOAK_ADMIN_PASSWORD" >&2; exit 2; }
[ -n "${DEMO_LOGIN_PASSWORD:-}" ] || { echo "Set DEMO_LOGIN_PASSWORD" >&2; exit 2; }
command -v jq >/dev/null || { echo "jq is required" >&2; exit 2; }

KEYCLOAK_URL="${KEYCLOAK_URL%/}"
ADMIN_API="$KEYCLOAK_URL/admin/realms/$REALM"

TOKEN=$(curl -fsS -X POST "$KEYCLOAK_URL/realms/master/protocol/openid-connect/token" \
  -d "username=$ADMIN_USERNAME" --data-urlencode "password=$KEYCLOAK_ADMIN_PASSWORD" \
  -d "grant_type=password" -d "client_id=admin-cli" | jq -r .access_token)

api() { # method path [json-body]
  local method="$1" path="$2" body="${3:-}"
  if [ -n "$body" ]; then
    curl -fsS -X "$method" "$ADMIN_API$path" -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" -d "$body"
  else
    curl -fsS -X "$method" "$ADMIN_API$path" -H "Authorization: Bearer $TOKEN"
  fi
}

legacy_admins=$(api GET '/users?username=demo-admin&exact=true')
[ "$(echo "$legacy_admins" | jq 'length')" -le 1 ] || { echo "Multiple demo-admin accounts found in '$REALM'." >&2; exit 1; }
legacy_admin=$(echo "$legacy_admins" | jq '.[0]')
if [ "$legacy_admin" != "null" ]; then
  legacy_admin_id=$(echo "$legacy_admin" | jq -er '.id | select(type == "string" and length > 0)')
  if [ "$(echo "$legacy_admin" | jq -r '.enabled')" = "true" ]; then
    api PUT "/users/$legacy_admin_id" "$(echo "$legacy_admin" | jq '.enabled = false')" >/dev/null
  fi
  api POST "/users/$legacy_admin_id/logout" >/dev/null
  echo "Disabled demo-admin and logged out its sessions."
fi

CLIENT=$(api GET "/clients?clientId=$CLIENT_ID" | jq '.[0]')
[ "$CLIENT" != "null" ] || { echo "Client '$CLIENT_ID' not found in realm '$REALM'." >&2; exit 1; }
if [ "$(echo "$CLIENT" | jq -r .directAccessGrantsEnabled)" != "true" ]; then
  api PUT "/clients/$(echo "$CLIENT" | jq -r .id)" "$(echo "$CLIENT" | jq '.directAccessGrantsEnabled = true')" >/dev/null
  echo "Enabled direct access grants on '$CLIENT_ID'."
fi

for account_client_id in account-console account; do
  account_client=$(api GET "/clients?clientId=$account_client_id" | jq '.[0]')
  [ "$account_client" != "null" ] || { echo "Client '$account_client_id' not found in realm '$REALM'." >&2; exit 1; }
  if [ "$(echo "$account_client" | jq -r .enabled)" = "true" ]; then
    api PUT "/clients/$(echo "$account_client" | jq -r .id)" "$(echo "$account_client" | jq '.enabled = false')" >/dev/null
    echo "Disabled '$account_client_id' client."
  fi
done

password_action=$(api GET "/authentication/required-actions/UPDATE_PASSWORD")
echo "$password_action" | jq -e '.alias == "UPDATE_PASSWORD" and (.enabled | type == "boolean")' >/dev/null || {
  echo "Invalid UPDATE_PASSWORD action returned for realm '$REALM'." >&2
  exit 1
}
if [ "$(echo "$password_action" | jq -r .enabled)" = "true" ]; then
  api PUT "/authentication/required-actions/UPDATE_PASSWORD" "$(echo "$password_action" | jq '.enabled = false')" >/dev/null
  echo "Disabled UPDATE_PASSWORD action in '$REALM'."
fi

api PUT "" "$(jq -n --arg realm "$REALM" '{realm: $realm, bruteForceProtected: false}')" >/dev/null

setup_user() { # username first last role
  local username="$1" first="$2" last="$3" role="$4" user user_id existing unexpected response status body refresh_token
  user=$(api GET "/users?username=$username&exact=true" | jq '.[0]')
  user_id=$(echo "$user" | jq -r '.id // empty')
  if [ -z "$user_id" ]; then
    api POST "/users" "$(jq -n --arg u "$username" --arg f "$first" --arg l "$last" \
      '{username: $u, email: ($u + "@demo.invalid"), firstName: $f, lastName: $l, enabled: true, emailVerified: true}')" >/dev/null
    user=$(api GET "/users?username=$username&exact=true" | jq '.[0]')
    user_id=$(echo "$user" | jq -r '.id // empty')
    echo "Created $username."
  fi

  [ -n "$user_id" ] && [ "$(echo "$user" | jq -r '.enabled')" = "true" ] || {
    echo "Demo user '$username' was not found or is disabled." >&2; return 1;
  }
  response=$(curl -sS -X POST "$KEYCLOAK_URL/realms/$REALM/protocol/openid-connect/token" \
    --data-urlencode "username=$username" --data-urlencode "password=$DEMO_LOGIN_PASSWORD" \
    --data-urlencode "client_id=$CLIENT_ID" -d "grant_type=password" -w '\n%{http_code}')
  status=${response##*$'\n'}
  body=${response%$'\n'*}
  if [ "$status" = "200" ]; then
    refresh_token=$(echo "$body" | jq -er '.refresh_token | select(type == "string" and length > 0)')
    curl -fsS -X POST "$KEYCLOAK_URL/realms/$REALM/protocol/openid-connect/logout" \
      --data-urlencode "client_id=$CLIENT_ID" --data-urlencode "refresh_token=$refresh_token" >/dev/null
  elif { [ "$status" = "400" ] || [ "$status" = "401" ]; } && echo "$body" | jq -e '.error == "invalid_grant" and .error_description == "Invalid user credentials"' >/dev/null; then
    api PUT "/users/$user_id/reset-password" \
      "$(jq -n --arg p "$DEMO_LOGIN_PASSWORD" '{type: "password", value: $p, temporary: false}')" >/dev/null
  else
    echo "Could not verify credentials for '$username' (HTTP $status); refusing to reset." >&2
    return 1
  fi

  existing=$(api GET "/users/$user_id/role-mappings/realm")
  unexpected=$(echo "$existing" | jq -c --arg r "$role" --arg default "default-roles-$REALM" '[.[] | select(.name != $r and .name != $default)]')
  if [ "$unexpected" != "[]" ]; then
    api DELETE "/users/$user_id/role-mappings/realm" "$unexpected" >/dev/null
    echo "Removed unexpected direct realm roles from $username."
  fi
  if ! echo "$existing" | jq -e --arg r "$role" 'any(.[]; .name == $r)' >/dev/null; then
    api POST "/users/$user_id/role-mappings/realm" "[$(api GET "/roles/$role" | jq -c '{id, name}')]" >/dev/null
  fi

  echo "$username  role=$role  KeycloakId=$user_id"
}

setup_user demo-member Demo Family Member

echo "Done. Ensure the app database has User rows with these KeycloakIds in the demo tenant."
