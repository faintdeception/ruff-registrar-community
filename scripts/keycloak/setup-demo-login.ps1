#Requires -Version 7.0

<#
.SYNOPSIS
    Prepares a Keycloak realm for the public "click to try" demo login. Idempotent; safe to run daily.

.DESCRIPTION
    - Enables direct access grants on the SPA client (this realm only).
    - Disables account clients and the UPDATE_PASSWORD action for the entire demo realm.
    - Disables brute-force protection, because the demo password is public and lockouts would be a denial of service.
    - Disables and logs out any existing demo-admin account.
    - Creates demo-member if missing and reconciles its credentials and direct realm roles.
    - Prints the member's Keycloak id for the corresponding app database User row.

    Only run this against the demo tenant's realm. Never against a real organization's realm.
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string]$Realm,
    [string]$KeycloakUrl = $(if ($env:KEYCLOAK_URL) { $env:KEYCLOAK_URL } else { 'http://localhost:8080' }),
    [string]$AdminUsername = $(if ($env:KEYCLOAK_ADMIN_USER) { $env:KEYCLOAK_ADMIN_USER } else { 'admin' }),
    [string]$AdminPassword = $env:KEYCLOAK_ADMIN_PASSWORD,
    [string]$DemoPassword = $env:DEMO_LOGIN_PASSWORD,
    [string]$ClientId = 'student-registrar-spa',
    [switch]$SkipCertificateCheck
)

$ErrorActionPreference = 'Stop'
$KeycloakUrl = $KeycloakUrl.TrimEnd('/')
$PSDefaultParameterValues['Invoke-RestMethod:SkipCertificateCheck'] = [bool]$SkipCertificateCheck

if ([string]::IsNullOrWhiteSpace($AdminPassword)) { throw 'Set KEYCLOAK_ADMIN_PASSWORD or pass -AdminPassword.' }
if ([string]::IsNullOrWhiteSpace($DemoPassword)) { throw 'Set DEMO_LOGIN_PASSWORD or pass -DemoPassword.' }

$token = (Invoke-RestMethod -Method Post -Uri "$KeycloakUrl/realms/master/protocol/openid-connect/token" `
    -ContentType 'application/x-www-form-urlencoded' `
    -Body @{ username = $AdminUsername; password = $AdminPassword; grant_type = 'password'; client_id = 'admin-cli' }).access_token
$headers = @{ Authorization = "Bearer $token" }
$admin = "$KeycloakUrl/admin/realms/$Realm"

function Invoke-Admin {
    param([string]$Method, [string]$Path, $Body)
    $parameters = @{ Method = $Method; Uri = "$admin$Path"; Headers = $headers }
    if ($null -ne $Body) {
        $parameters.ContentType = 'application/json'
        $parameters.Body = ConvertTo-Json -InputObject $Body -Depth 10 -Compress
    }
    Invoke-RestMethod @parameters
}

$legacyAdmins = @(Invoke-Admin Get '/users?username=demo-admin&exact=true' | ForEach-Object { $_ })
if ($legacyAdmins.Count -gt 1) { throw "Multiple demo-admin accounts found in realm '$Realm'." }
if ($legacyAdmins.Count -eq 1) {
    $legacyAdmin = $legacyAdmins[0]
    if (-not $legacyAdmin.id) { throw 'The demo-admin account has no Keycloak ID.' }
    if ($legacyAdmin.enabled) {
        $legacyAdmin.enabled = $false
        Invoke-Admin Put "/users/$($legacyAdmin.id)" $legacyAdmin | Out-Null
    }
    Invoke-Admin Post "/users/$($legacyAdmin.id)/logout" | Out-Null
    Write-Host 'Disabled demo-admin and logged out its sessions.'
}

# SPA client: allow the password grant used by the demo button.
$client = (Invoke-Admin Get "/clients?clientId=$ClientId" | ForEach-Object { $_ } | Select-Object -First 1)
if (-not $client) { throw "Client '$ClientId' not found in realm '$Realm'." }
if (-not $client.directAccessGrantsEnabled) {
    $client.directAccessGrantsEnabled = $true
    Invoke-Admin Put "/clients/$($client.id)" $client | Out-Null
    Write-Host "Enabled direct access grants on '$ClientId'."
}

foreach ($accountClientId in @('account-console', 'account')) {
    $accountClient = (Invoke-Admin Get "/clients?clientId=$accountClientId" | ForEach-Object { $_ } | Select-Object -First 1)
    if (-not $accountClient) { throw "Client '$accountClientId' not found in realm '$Realm'." }
    if ($accountClient.enabled) {
        $accountClient.enabled = $false
        Invoke-Admin Put "/clients/$($accountClient.id)" $accountClient | Out-Null
        Write-Host "Disabled '$accountClientId' client."
    }
}

$passwordAction = Invoke-Admin Get '/authentication/required-actions/UPDATE_PASSWORD'
if (-not $passwordAction -or $passwordAction.alias -ne 'UPDATE_PASSWORD' -or $passwordAction.enabled -isnot [bool]) {
    throw "Invalid UPDATE_PASSWORD action returned for realm '$Realm'."
}
if ($passwordAction.enabled) {
    $passwordAction.enabled = $false
    Invoke-Admin Put '/authentication/required-actions/UPDATE_PASSWORD' $passwordAction | Out-Null
    Write-Host "Disabled UPDATE_PASSWORD action in '$Realm'."
}

Invoke-Admin Put '' @{ realm = $Realm; bruteForceProtected = $false } | Out-Null

$accounts = @(
    @{ Username = 'demo-member'; First = 'Demo'; Last = 'Family';    Role = 'Member' }
)

foreach ($account in $accounts) {
    $user = (Invoke-Admin Get "/users?username=$($account.Username)&exact=true" | ForEach-Object { $_ } | Select-Object -First 1)
    if (-not $user) {
        Invoke-Admin Post '/users' @{
            username = $account.Username
            email = "$($account.Username)@demo.invalid"
            firstName = $account.First
            lastName = $account.Last
            enabled = $true
            emailVerified = $true
        } | Out-Null
        $user = (Invoke-Admin Get "/users?username=$($account.Username)&exact=true" | ForEach-Object { $_ } | Select-Object -First 1)
        Write-Host "Created $($account.Username)."
    }

    if (-not $user -or -not $user.id -or -not $user.enabled) {
        throw "Demo user '$($account.Username)' was not found or is disabled."
    }

    $credentialsMatch = $false
    try {
        $demoToken = Invoke-RestMethod -Method Post -Uri "$KeycloakUrl/realms/$Realm/protocol/openid-connect/token" `
            -ContentType 'application/x-www-form-urlencoded' `
            -Body @{ username = $account.Username; password = $DemoPassword; grant_type = 'password'; client_id = $ClientId }
        if ([string]::IsNullOrWhiteSpace($demoToken.refresh_token)) {
            throw "Keycloak did not return a refresh token for '$($account.Username)'."
        }
        $credentialsMatch = $true
    }
    catch {
        $details = $_.ErrorDetails.Message
        $errorResponse = if ($details) { $details | ConvertFrom-Json -ErrorAction SilentlyContinue } else { $null }
        if ([int]$_.Exception.Response.StatusCode -notin @(400, 401) -or
            $errorResponse.error -ne 'invalid_grant' -or
            $errorResponse.error_description -ne 'Invalid user credentials') {
            throw
        }
    }
    if ($credentialsMatch) {
        Invoke-RestMethod -Method Post -Uri "$KeycloakUrl/realms/$Realm/protocol/openid-connect/logout" `
            -ContentType 'application/x-www-form-urlencoded' `
            -Body @{ client_id = $ClientId; refresh_token = $demoToken.refresh_token } | Out-Null
    }
    else {
        Invoke-Admin Put "/users/$($user.id)/reset-password" @{ type = 'password'; value = $DemoPassword; temporary = $false } | Out-Null
    }

    $role = Invoke-Admin Get "/roles/$($account.Role)"
    $existing = @(Invoke-Admin Get "/users/$($user.id)/role-mappings/realm" | ForEach-Object { $_ })
    $unexpected = @($existing | Where-Object { $_.name -ne $role.name -and $_.name -ne "default-roles-$Realm" })
    if ($unexpected.Count -gt 0) {
        Invoke-Admin Delete "/users/$($user.id)/role-mappings/realm" $unexpected | Out-Null
        Write-Host "Removed unexpected direct realm roles from $($account.Username)."
    }
    if ($existing.name -notcontains $role.name) {
        Invoke-Admin Post "/users/$($user.id)/role-mappings/realm" @(@{ id = $role.id; name = $role.name }) | Out-Null
    }

    Write-Host "$($account.Username)  role=$($account.Role)  KeycloakId=$($user.id)"
}

Write-Host 'Done. Ensure the app database has User rows with these KeycloakIds in the demo tenant.'
