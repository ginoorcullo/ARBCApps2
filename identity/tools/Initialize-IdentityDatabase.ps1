<#
.SYNOPSIS
Creates identity's database and a limited login for each service, then copies a connection string for Render.

.DESCRIPTION
Automates quickstart steps 6.1 and 6.2 of identity/specs/001-identity-api. Run it before identity's first release, and again
after "Reset from parent", which removes the database identity and both logins. Needs Docker. For now it works on the testing
copy only: the conference-hub branch in Neon.

It stops before changing anything unless the string is direct, belongs to the conference-hub compute, and signs in as the owner
of Conference's database. Then it shows what it will do and asks. It runs limited-roles.sql, and proves that neither login can
open the other one's database. Rows in Conference's tables don't change.

Running it again is safe: it adds what is missing and never changes a password. Use that to get the string of conference_app
later, at quickstart step 8.4.

New logins get a random password that nobody sees. Neon keeps passwords typed in SQL in its history, so reset it in Neon before
using the login. The script waits for that, checks the new password and copies the string for Render.

This file holds no secrets. Strings are read from the clipboard, never printed or saved, and gone when the script ends.

.PARAMETER DockerNetwork
The Docker network psql runs in. Only for trying the script against local containers.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File identity/tools/Initialize-IdentityDatabase.ps1
#>
param([string]$DockerNetwork = 'bridge')

function Stop-Script([string]$Why) { Write-Host "STOP: $Why" -ForegroundColor Red; exit 1 }

# Clears the clipboard after each step. A step that someone forgets then finds nothing, instead of the value from the step
# before: a connection string has a compute ID in it too.
function Read-Copied([string]$Question) {
    $null = Read-Host "$Question, then press Enter here"
    $text = "$(Get-Clipboard -Raw)".Trim()
    Set-Clipboard -Value ' '
    return $text
}

# The login, password and database stay as they are in the string, where special characters are written as %40 and so on.
function Read-Url([string]$Question) {
    $match = [regex]::Match((Read-Copied $Question), 'postgres(?:ql)?://([^:/@\s]+):([^@/\s]+)@([^:/@\s]+)/([^?/\s''"]+)(\?[^\s''"]*)?')
    if (-not $match.Success) { Stop-Script "No connection string was copied. $script:soFar" }
    $part = $match.Groups
    if ($part[2].Value -match '\*\*') { Stop-Script "The password was copied as stars. Use the copy button in Neon. $script:soFar" }
    return [pscustomobject]@{
        Login = $part[1].Value; Password = $part[2].Value; Server = $part[3].Value; Database = $part[4].Value; Options = $part[5].Value
    }
}

function Get-Url($From, [string]$Login, [string]$Password, [string]$Server, [string]$Database) {
    return "postgresql://${Login}:$Password@$Server/$Database$($From.Options)"
}

# The connection string goes in through standard input. Docker would keep an environment variable on disk, and other programs on
# this computer can see a command's arguments. The first line stays empty, because Windows PowerShell can put a marker (BOM) in
# front of piped text.
function Invoke-Sql([string]$Url, [string]$Sql) {
    $lines = "`n$Url`n$Sql" | docker run --rm -i --network $DockerNetwork -v "${PSScriptRoot}:/tools:ro" postgres:18 sh -c 'read -r bom; read -r url; psql $url -X -At -v ON_ERROR_STOP=1 -f - 2>&1'
    $script:sqlExit = $LASTEXITCODE
    return $lines
}

# 32 random characters after one of each kind, because Neon refuses a password that looks weak. None of them needs escaping in a
# connection string.
function New-TemporaryPassword {
    $bytes = New-Object byte[] 24
    $random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $random.GetBytes($bytes) } finally { $random.Dispose() }
    return 'Tp4-' + [Convert]::ToBase64String($bytes).Replace('+', '-').Replace('/', '_')
}

$stateSql = @'
SELECT
    to_regclass('question."QuestionPool"') IS NOT NULL AND to_regclass('reference."QuestionStatus"') IS NOT NULL,
    (SELECT pg_get_userbyid(datdba) = current_user FROM pg_database WHERE datname = current_database()),
    coalesce((SELECT CASE WHEN pg_get_userbyid(datdba) = current_user THEN 'ours' ELSE 'other' END
              FROM pg_database WHERE datname = 'identity'), 'missing'),
    EXISTS (SELECT FROM pg_roles WHERE rolname = 'identity_app'),
    EXISTS (SELECT FROM pg_roles WHERE rolname = 'conference_app');
'@

# May each login connect to its own database, and to the other one? Run in Conference's database.
$connectSql = @'
SELECT
    has_database_privilege('identity_app', 'identity', 'CONNECT'), has_database_privilege('identity_app', current_database(), 'CONNECT'),
    has_database_privilege('conference_app', current_database(), 'CONNECT'), has_database_privilege('conference_app', 'identity', 'CONNECT');
'@

# Run as the limited login itself, in its own database. Can it use its schema, and is there nowhere that it can create a table?
# A console password reset should only change the password, and this would show it if more had changed.
function Get-LimitSql([string]$Schema) {
    return @"
SELECT has_schema_privilege('$Schema', 'USAGE')
    AND NOT has_database_privilege(current_database(), 'CREATE')
    AND NOT EXISTS (SELECT FROM pg_namespace WHERE has_schema_privilege(oid, 'CREATE'))
    AND NOT EXISTS (SELECT FROM pg_auth_members AS m JOIN pg_roles AS r ON r.oid = m.member WHERE r.rolname = current_user);
"@
}

# PostgreSQL checks the password first, so this answer also proves that the password was right.
function Assert-Refused([string]$Url, [string]$Login, [string]$Database) {
    $answer = "$(Invoke-Sql $Url 'SELECT 1;')"
    if ($script:sqlExit -eq 0) { Stop-Script "$Login can open database '$Database', and it must not. $script:soFar" }
    if ($answer -notmatch 'permission denied for database') {
        Stop-Script "$Login got an unexpected answer from database '$Database', so this check proves nothing. $script:soFar"
    }
}

docker version --format '{{.Server.Version}}' | Out-Null
if ($LASTEXITCODE -ne 0) { Stop-Script 'Docker is not running. Start Docker Desktop and run this again.' }

$script:soFar = 'Nothing was changed.'
try {
    # ---- Read and check the string ----------------------------------------------------------------------------------
    $owner = Read-Url "1) Neon > Connect: branch conference-hub, Conference's database, the branch's own role, pooling OFF. Copy the string"
    if ($owner.Server -match '-pooler') { Stop-Script "Turn connection pooling OFF and copy again. $script:soFar" }
    $computeId = Read-Copied '2) Neon > Branches > conference-hub: copy the compute ID (ep-...)'
    if ($computeId -notmatch '^ep-[a-z0-9-]+$') { Stop-Script "No compute ID was copied. It starts with ep-. $script:soFar" }
    $compute = ($owner.Server -split '\.')[0]
    if ($compute -ne $computeId) { Stop-Script "The string is for $compute, but conference-hub is $computeId. $script:soFar" }

    $ownerUrl = Get-Url $owner $owner.Login $owner.Password $owner.Server $owner.Database
    $state = "$(Invoke-Sql $ownerUrl $stateSql)" -split '\|'
    if ($script:sqlExit -eq 2) { Stop-Script "Could not sign in to database '$($owner.Database)' as '$($owner.Login)'. Copy the string again. $script:soFar" }
    if ($script:sqlExit -ne 0 -or $state.Count -ne 5) { Stop-Script "Could not read what is there. $script:soFar" }
    if ($state[0] -ne 't') { Stop-Script "Database '$($owner.Database)' doesn't have Conference's tables. Choose the right one in Neon's Connect window. $script:soFar" }
    if ($state[1] -ne 't') { Stop-Script "'$($owner.Login)' doesn't own database '$($owner.Database)'. Choose the role that owns it, which also runs the migrations. $script:soFar" }
    if ($state[2] -eq 'other') { Stop-Script "There is a database 'identity' that belongs to another role than '$($owner.Login)'. $script:soFar" }
    Write-Host 'OK: the string is for the conference-hub branch, and its role owns Conference''s database.' -ForegroundColor Green

    # ---- Ask --------------------------------------------------------------------------------------------------------
    $services = @(
        [pscustomobject]@{ Login = 'identity_app'; Own = 'identity'; Other = $owner.Database; Schema = 'identity'; IsNew = $state[3] -eq 'f' }
        [pscustomobject]@{ Login = 'conference_app'; Own = $owner.Database; Other = 'identity'; Schema = 'question'; IsNew = $state[4] -eq 'f' }
    )
    Write-Host "Database identity: $(if ($state[2] -eq 'missing') { "will be created, owned by '$($owner.Login)'" } else { 'is there already' })."
    foreach ($service in $services) {
        $plan = if ($service.IsNew) { 'will be created' } else { 'is there already, and keeps its password' }
        Write-Host "Login $($service.Login): $plan. It can open '$($service.Own)', and not '$($service.Other)'."
    }
    if ((Read-Host 'Type SETUP to go ahead') -cne 'SETUP') { Stop-Script "Cancelled. $script:soFar" }

    # ---- Set up -----------------------------------------------------------------------------------------------------
    $script:soFar = 'Running this again is safe.'
    $passwords = @{}
    foreach ($service in $services) { $passwords[$service.Login] = New-TemporaryPassword }
    $setUp = ($services | ForEach-Object { "\set $($_.Login)_password '$($passwords[$_.Login])'" }) + '\i /tools/limited-roles.sql'
    Invoke-Sql $ownerUrl ($setUp -join "`n") | ForEach-Object { Write-Host "  $_" }
    if ($script:sqlExit -ne 0) { Stop-Script "The set-up stopped, for the reason above. $script:soFar" }

    # ---- Prove that each login is refused by the other database -------------------------------------------------------
    if ("$(Invoke-Sql $ownerUrl $connectSql)" -ne 't|f|t|f') { Stop-Script "The logins can't open exactly the databases they should. $script:soFar" }
    foreach ($service in $services | Where-Object IsNew) {
        $null = Invoke-Sql (Get-Url $owner $service.Login $passwords[$service.Login] $owner.Server $service.Own) 'SELECT 1;'
        if ($script:sqlExit -ne 0) { Stop-Script "$($service.Login) can't sign in to '$($service.Own)'. $script:soFar" }
        Assert-Refused (Get-Url $owner $service.Login $passwords[$service.Login] $owner.Server $service.Other) $service.Login $service.Other
    }
    Write-Host "OK: each login can open its own database, and is refused by the other one's." -ForegroundColor Green

    # ---- A string for Render ----------------------------------------------------------------------------------------
    $script:soFar = 'The databases and logins are ready. Run this again to get the string.'
    Write-Host 'Next: the connection string of one login for Render. Use conference_app only from quickstart step 8.4 on.'
    Write-Host "Until then, Conference still needs its account tables, and conference_app can't read those."
    $chosen = (Read-Host 'Type identity_app or conference_app, or press Enter to stop here').Trim()
    if (-not $chosen) { Write-Host 'DONE, without a string for Render.' -ForegroundColor Green; exit 0 }
    $service = $services | Where-Object Login -EQ $chosen
    if (-not $service) { Stop-Script "There is no login '$chosen'. $script:soFar" }

    $copied = Read-Url "3) Neon > Connect: branch conference-hub, role $($service.Login). Click Reset password. Its window shows only the password, so close it and copy the whole string from the Connect window"
    if ($copied.Login -ne $service.Login) { Stop-Script "The string is for the role '$($copied.Login)'. $script:soFar" }
    if ((($copied.Server -split '\.')[0] -replace '-pooler$') -ne $computeId) { Stop-Script "The string is not for the conference-hub branch. $script:soFar" }

    # Render uses the pooled address, so that one is checked.
    $pooledServer = $owner.Server -replace '^([^.]+)', '$1-pooler'
    $answer = "$(Invoke-Sql (Get-Url $owner $service.Login $copied.Password $pooledServer $service.Own) (Get-LimitSql $service.Schema))"
    if ($script:sqlExit -ne 0) { Stop-Script "Could not sign in to database '$($service.Own)' as '$($service.Login)' with this password. $script:soFar" }
    if ($answer -ne 't') { Stop-Script "$($service.Login) doesn't have exactly the rights it should. Don't use it yet. $script:soFar" }
    Assert-Refused (Get-Url $owner $service.Login $copied.Password $owner.Server $service.Other) $service.Login $service.Other
    Write-Host "OK: $($service.Login) signs in with the new password, and has only its own rights." -ForegroundColor Green

    # .NET needs another format than the one Neon gives. The builder adds quotes where a password needs them.
    $builder = New-Object System.Data.Common.DbConnectionStringBuilder
    $builder.Add('Host', $pooledServer)
    $builder.Add('Database', [uri]::UnescapeDataString($service.Own))
    $builder.Add('Username', $service.Login)
    $builder.Add('Password', [uri]::UnescapeDataString($copied.Password))
    $builder.Add('SSL Mode', 'VerifyFull')
    $builder.Add('Channel Binding', 'Require')
    Set-Clipboard -Value $builder.ToString()
    $null = Read-Host "COPIED for Render. Paste it as ConnectionStrings__Default of the service for $($service.Login) and save, then press Enter here"
    Write-Host 'DONE.' -ForegroundColor Green
    exit 0 # Without this, the code would be that of the last sign-in, which had to be refused.
}
finally {
    # Also after an error, and when the script is stopped with Ctrl+C.
    Set-Clipboard -Value ' '
    Write-Host 'The clipboard was cleared. If you use clipboard history (Windows key + V), clear it there too: it keeps its own copy.'
}
