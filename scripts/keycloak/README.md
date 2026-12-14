# Keycloak Bootstrap & Seeding

This directory contains scripts and assets to bootstrap a new Keycloak instance for the Student Registrar application.

## Goals
- One-time, fail-fast bootstrap for production install (no test users).
- Optional dev/test seed with deterministic test users & roles.
- Operator prompted for initial real Administrator account.
- Realm configuration expressed as code (JSON) for reproducibility.

## Components
- `bootstrap-keycloak.sh` – Creates realm, roles, application client, and prompts for the first Administrator user (no test users). Designed to run exactly once.
- `bootstrap-keycloak.ps1` – PowerShell equivalent of bootstrap-keycloak.sh for Windows-first local/dev workflows.
- `seed-test-users.sh` – Adds development / test users (Administrator, Educator, Member variants) – NOT for production.
- `seed-test-users.ps1` – PowerShell equivalent of seed-test-users.sh for Windows-first local/dev workflows.
- `add-spa-client.ps1` – PowerShell equivalent of add-spa-client.sh for Windows-first local/dev workflows.
- `realm-student-registrar.template.json` – Minimal sanitized realm definition used as a baseline. Dynamic values (hostnames, client redirect URIs) are applied by bootstrap script.
- `add-spa-client.sh` – Adds/updates the public SPA client used by the frontend.

## SPA client setup (local vs ACA)

### Local development
```bash
KEYCLOAK_ADMIN_PASSWORD=admin123! \
  ./scripts/keycloak/add-spa-client.sh \
  --keycloak-url http://localhost:8080
```

```powershell
$env:KEYCLOAK_ADMIN_PASSWORD='admin123!'
./scripts/keycloak/add-spa-client.ps1 -KeycloakUrl http://localhost:8080
Remove-Item Env:KEYCLOAK_ADMIN_PASSWORD
```

### Azure Container Apps (ACA)
```bash
KEYCLOAK_ADMIN_PASSWORD='<admin-password>' \
  ./scripts/keycloak/add-spa-client.sh \
  --keycloak-url https://keycloak.<env>.<region>.azurecontainerapps.io \
  --redirect-uris "https://frontend.<env>.<region>.azurecontainerapps.io/*" \
  --web-origins "https://frontend.<env>.<region>.azurecontainerapps.io"
```

You can also provide the same values via `REDIRECT_URIS` and `WEB_ORIGINS` env vars.

## Usage

### Production / First Install (Interactive)
```
./scripts/keycloak/bootstrap-keycloak.sh --keycloak-url http://keycloak:8080 \
  --admin-username admin --realm student-registrar
```

PowerShell:
```powershell
./scripts/keycloak/bootstrap-keycloak.ps1 -KeycloakUrl http://localhost:8080 -AdminUsername admin -Realm student-registrar
```
Prompts:
1. Master (Keycloak) admin password
2. First application admin username
3. First application admin email
4. Temp password (marked temporary; user must change on first login)

If the realm exists the script exits with code 10 (no changes).

### Non-Interactive (CI / Automated Install)
Avoid putting secrets directly in command line history; prefer files or env vars.

Option A (env vars + flags):
```
export KEYCLOAK_ADMIN_PASSWORD="$(cat /run/secrets/kc_admin_pass)"
export INITIAL_ADMIN_TEMP_PASS="TempAdmin!12345"
./scripts/keycloak/bootstrap-keycloak.sh \
  --realm student-registrar \
  --keycloak-url http://keycloak:8080 \
  --admin-username admin \
  --initial-admin-username registrar-admin \
  --initial-admin-email admin@example.org
```

Option B (password file):
```
./scripts/keycloak/bootstrap-keycloak.sh \
  --admin-password-file /run/secrets/kc_admin_pass \
  --initial-admin-username registrar-admin \
  --initial-admin-email admin@example.org \
  --initial-admin-temp-pass TempAdmin!12345
```

Exit codes:
- 0 success
- 10 realm already exists (safe to treat as success in idempotent automation)
- >0 other failure

### Dev / Test Seeding
After bootstrap (or using an existing dev realm), seed deterministic Keycloak users:
```
./scripts/keycloak/seed-test-users.sh --keycloak-url http://localhost:8080 --realm student-registrar
```
Creates deterministic Keycloak users used by automated tests.

PowerShell:
```powershell
./scripts/keycloak/seed-test-users.ps1 -KeycloakUrl http://localhost:8080 -Realm student-registrar
```

Seeded system users:
- `scoopadmin / ChangeThis123!` → `Administrator`
- `scoopmember / MemberPass123!` → `Member`
- `scoopeducator / EducatorPass123!` → `Educator`

WSL note:
- If Windows hosts the local Keycloak instance and WSL cannot reach `http://localhost:8080`, `seed-test-users.sh` now attempts to resolve the Windows host IP automatically and reuse the same command.

For the browser E2E suite, prefer the testing setup scripts because they create the expected role-specific users (`admin1`, `educator1`, `member1`, and `parenteducator1`). On Windows, the PowerShell script also synchronizes local database rows with live Keycloak user IDs:

```powershell
./scripts/testing/setup-test-users.ps1 -AdminPassword 'admin123!'
```

## Public demo "click to try" login

`setup-demo-login.ps1` / `setup-demo-login.sh` (the `.sh` needs `curl` and `jq`) prepare a **demo-only** realm for a one-click member login. They disable and log out an existing `demo-admin`, enable direct grants on `student-registrar-spa`, disable brute-force protection, and reconcile `demo-member` with a public password. They do not create an administrator. Never run them against a real organization's realm.

```powershell
$env:KEYCLOAK_ADMIN_PASSWORD = '...'; $env:DEMO_LOGIN_PASSWORD = '...'
./setup-demo-login.ps1 -Realm dreampipe-studios-org -KeycloakUrl https://<keycloak-host>
```

One-time wiring:
1. Run the script and note the printed `KeycloakId` values.
2. Insert a matching member `Users` row, then capture a baseline only after reviewing reset safety.
3. Set on the API: `DemoLogin__Enabled=true`, `DemoLogin__TenantSubdomain`, `DemoLogin__Member__Username=demo-member`, and `DemoLogin__Member__Password` (same password as `DEMO_LOGIN_PASSWORD`).
4. Verify the account and effective roles before enabling the login; scheduling remains future work.

When demo login is enabled, API startup requires the configured tenant subdomain to be protected by `DemoTenantSafety` (`dreampipe-studios` or `live-demo-stg`). To use a different demo tenant, add its slug to that shared Stripe safety policy and test the payment paths before enabling login.

Guardrails: while `DemoLogin:Enabled` is true, the API rejects sensitive writes, including `/api/payments`, and rejects all requests from demo accounts bearing an Administrator, Educator, or Instructor role. `POST /api/users/me/sync` remains allowed for a non-elevated member.

The scripts disable the `account-console` and `account` clients and the `UPDATE_PASSWORD` action **for the entire realm**. Self-service account management, password changes and first-login password changes are unavailable for every user in that realm; administrators can still reset passwords through the Keycloak admin API. Use a dedicated demo realm only.

The scripts reconcile the demo member's direct realm roles, retaining only the Member role and the realm's default role. They do not reconcile client roles or composite roles. They disable and log out the specifically named `demo-admin`; they do not discover differently named legacy public administrators. Review effective roles and disable any such legacy accounts before enabling public access. Keycloak logout does not necessarily invalidate already-issued JWT access tokens; the user has indicated no existing demo-admin sessions are expected, but verify this operationally before rollout.

Credential reconciliation first tests the configured password and logs out that temporary test session. If the password already works, it is not reset, allowing repeat runs with `passwordHistory(3)`. If credentials do not match, Keycloak's password policy still applies; a previously used password can be rejected, requiring a new compliant demo password and corresponding API configuration. Other token errors abort instead of triggering a password reset. This has been tested with a disposable Keycloak 26.4 realm, not the staging realm.

For a local Aspire stack, Keycloak is served over HTTPS with a dev certificate (`https://localhost:8080`), so add `-SkipCertificateCheck` to the PowerShell script.

## Regenerating Realm Template
1. Make interactive changes in a disposable Keycloak instance.
2. Export realm without users:
```
docker exec -it <kc-container> /opt/keycloak/bin/kc.sh export --realm student-registrar --dir /tmp/export --users skip
```
3. Copy `/tmp/export/student-registrar-realm.json` out, sanitize secrets, rename to `realm-student-registrar.template.json`.
4. Commit changes.

## Notes
- Do NOT commit real secrets or certificates.
- Test scripts rely on stable usernames from `seed-test-users.sh`.
- Future: Add automated smoke test invoking token endpoint with seeded client.
