<#
.SYNOPSIS
Copies Conference's accounts to identity, all or none, and checks that they arrived unchanged.

.DESCRIPTION
Automates quickstart step 7.2 of identity/specs/001-identity-api. Run it after identity's first release. Needs Docker. For now
it works on the testing copy only: both databases must be on the conference-hub branch in Neon.

It stops before changing anything unless both strings are direct, belong to the conference-hub compute, sign in and open the
right database. Then it shows the number of accounts on both sides and asks before it copies them. Conference is only read. An
account that identity already has is skipped, so running it again adds only what is missing. At the end it compares both sides.

This file holds no secrets. Strings are read from the clipboard, never printed or saved, and gone when the script ends. The
password hashes go from one database to the other inside one container, and never leave it.

The rules of the move are in identity/specs/001-identity-api/contracts/account-move.md.

.PARAMETER DockerNetwork
The Docker network psql runs in. Only for trying the script against local containers.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File identity/tools/Move-ConferenceAccounts.ps1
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

function Read-DirectUrl([string]$Question) {
    $url = [regex]::Match((Read-Copied $Question), 'postgres(ql)?://[^\s''"]+').Value
    if (-not (Get-UrlHost $url)) { Stop-Script 'No connection string was copied. Nothing was changed.' }
    if ($url -match '\*\*') { Stop-Script 'The password was copied as stars. Use the copy button in Neon. Nothing was changed.' }
    if ((Get-UrlHost $url) -match '-pooler') { Stop-Script 'Turn connection pooling OFF and copy again. Nothing was changed.' }
    return $url
}
function Get-UrlHost([string]$Url) { return [regex]::Match($Url, '@([^/\s]+)/').Groups[1].Value }

# The connection strings go in through standard input. Docker would keep an environment variable on disk, and other programs on
# this computer can see a command's arguments. The first line stays empty, because Windows PowerShell can put a marker (BOM) in
# front of piped text.
function Invoke-Sql([string]$Url, [string]$Sql) {
    $lines = "`n$Url`n$Sql" | docker run --rm -i --network $DockerNetwork postgres:18 sh -c 'read -r bom; read -r url; psql $url -X -At -v ON_ERROR_STOP=1 -f - 2>&1'
    $script:sqlExit = $LASTEXITCODE
    return $lines
}

# The exit code is that of the second psql, the one that writes. When the first one fails, the number of accounts is wrong, and
# the second one refuses.
function Invoke-Move([string]$From, [string]$To, [int]$Expected) {
    $command = 'read -r bom; read -r from; read -r to; ' +
        '{ psql $from -X -f /tools/export-conference-accounts.sql' +
        " | psql `$to -X -v expected=$Expected -f /tools/move-conference-accounts.sql; } 2>&1"
    $lines = "`n$From`n$To`n" | docker run --rm -i --network $DockerNetwork -v "${PSScriptRoot}:/tools:ro" postgres:18 sh -c $command
    $script:sqlExit = $LASTEXITCODE
    return $lines
}

function Assert-Table([string]$Url, [string]$Owner, [string[]]$Table) {
    $checks = ($Table | ForEach-Object { "to_regclass('$_') IS NOT NULL" }) -join ' AND '
    $answer = Invoke-Sql $Url "SELECT $checks;"
    if ($script:sqlExit -eq 2) { Stop-Script "Could not sign in with the string for $Owner. Copy it again. Nothing was changed." }
    if ($script:sqlExit -ne 0 -or "$answer" -ne 't') {
        Stop-Script "The string for $Owner opens a database where its account tables can't be found. Choose the right database in Neon's Connect window. Nothing was changed."
    }
}

# One line per account: its ID, and a checksum of everything that must be the same on both sides. The checksum is made in the
# database, so password hashes stay there.
$conferenceSql = @'
SELECT u."Id", encode(sha256(convert_to(json_build_array(
           u."FirstName", u."LastName", u."Email", u."Username", d."Password",
           CASE u."AccessId" WHEN 1 THEN 'Admin' WHEN 2 THEN 'Host' WHEN 3 THEN NULL WHEN 4 THEN 'CoHost' WHEN 5 THEN 'Speaker'
               ELSE 'unknown' END)::text, 'UTF8')), 'hex')
FROM users."User" AS u
LEFT JOIN users."UserDetails" AS d ON d."UserId" = u."Id";
'@
$identitySql = @'
SELECT u."Id", encode(sha256(convert_to(json_build_array(
           u."FirstName", u."LastName", u."Email", u."Username", d."Password",
           r."RoleName")::text, 'UTF8')), 'hex')
FROM identity."User" AS u
LEFT JOIN identity."UserDetails" AS d ON d."UserId" = u."Id"
LEFT JOIN identity."UserAppRole" AS r ON r."UserId" = u."Id" AND r."AppCode" = 'conference';
'@

# Returns the checksums by account ID, or nothing when the answer is anything else than a complete list.
function Get-Checksum([string]$Url, [string]$Sql) {
    $lines = Invoke-Sql $Url $Sql
    if ($script:sqlExit -ne 0) { return $null }
    $byId = @{}
    foreach ($line in $lines) {
        if ($line -notmatch '^([0-9a-f-]{36})\|([0-9a-f]{64})$') { return $null }
        $byId[$Matches[1]] = $Matches[2]
    }
    return $byId
}

docker version --format '{{.Server.Version}}' | Out-Null
if ($LASTEXITCODE -ne 0) { Stop-Script 'Docker is not running. Start Docker Desktop and run this again.' }

try {
    # ---- Read the strings -------------------------------------------------------------------------------------------
    $conferenceUrl = Read-DirectUrl "1) Neon > Connect: branch conference-hub, Conference's database, pooling OFF. Copy the string"
    $identityUrl = Read-DirectUrl '2) Neon > Connect: branch conference-hub, database identity, pooling OFF. Copy the string'
    $computeId = Read-Copied '3) Neon > Branches > conference-hub: copy the compute ID (ep-...)'
    if ($computeId -notmatch '^ep-[a-z0-9-]+$') { Stop-Script 'No compute ID was copied. It starts with ep-. Nothing was changed.' }

    # ---- Check them -------------------------------------------------------------------------------------------------
    foreach ($url in $conferenceUrl, $identityUrl) {
        $compute = ((Get-UrlHost $url) -split '[.:]')[0]
        if ($compute -ne $computeId) { Stop-Script "A string is for $compute, but conference-hub is $computeId. Nothing was changed." }
    }
    Write-Host 'OK: both strings are for the conference-hub branch.' -ForegroundColor Green

    Assert-Table $conferenceUrl 'Conference' 'users."User"', 'users."UserDetails"'
    Assert-Table $identityUrl 'identity' 'identity."User"', 'identity."UserDetails"', 'identity."UserAppRole"'
    Write-Host 'OK: both strings sign in and open the right database.' -ForegroundColor Green

    # ---- Ask --------------------------------------------------------------------------------------------------------
    $conference = Get-Checksum $conferenceUrl $conferenceSql
    $before = Get-Checksum $identityUrl $identitySql
    if ($null -eq $conference -or $null -eq $before) { Stop-Script 'Could not read the accounts. Nothing was changed.' }
    if ($conference.Count -eq 0) { Stop-Script 'Conference has no accounts. Nothing was changed.' }

    $known = @($conference.Keys | Where-Object { $before.ContainsKey($_) }).Count
    Write-Host "Accounts in Conference: $($conference.Count). Accounts in identity: $($before.Count)."
    Write-Host "This adds $($conference.Count - $known) to identity and skips $known that it already has. Conference doesn't change."
    if ((Read-Host 'Type MOVE to go ahead') -cne 'MOVE') { Stop-Script 'Cancelled. Nothing was changed.' }

    # ---- Move -------------------------------------------------------------------------------------------------------
    $report = Invoke-Move $conferenceUrl $identityUrl $conference.Count
    $report | ForEach-Object { Write-Host "  $_" }

    # 3 is psql's code for a statement that failed, which cancels the transaction. With any other code, the connection may have
    # been lost at the moment of saving.
    if ($script:sqlExit -eq 3) { Stop-Script 'The move was refused, for the reason above. Identity did not change.' }
    if ($script:sqlExit -ne 0) {
        Stop-Script "The connection was lost, so it isn't certain whether the accounts were added. Run this again: it adds only what is missing."
    }

    # ---- Compare ----------------------------------------------------------------------------------------------------
    $conference = Get-Checksum $conferenceUrl $conferenceSql
    $after = Get-Checksum $identityUrl $identitySql
    if ($null -eq $conference -or $null -eq $after) {
        Stop-Script 'The accounts were added, but comparing them failed. Run this again: it compares them without adding any twice.'
    }

    $different = @($conference.Keys | Where-Object { $after[$_] -ne $conference[$_] } | Sort-Object)
    Write-Host "Compared $($conference.Count) accounts: $($different.Count) differ in name, email, username, password or role."
    foreach ($id in $different) {
        $note = if ($before.ContainsKey($id)) { 'identity had it already, and it was skipped' } else { 'NOT the same as in Conference' }
        Write-Host "  Account ${id}: $note" -ForegroundColor Yellow
    }

    if (@($different | Where-Object { -not $before.ContainsKey($_) }).Count -gt 0) {
        Stop-Script 'Accounts that were missing in identity are not the same now. Find out why before anyone signs in there.'
    }
    if ($different.Count -gt 0) {
        Write-Host 'Someone changed the skipped accounts on one side after an earlier move. They keep what identity has.'
    }
    Write-Host 'DONE.' -ForegroundColor Green
}
finally {
    # Also after an error, and when the script is stopped with Ctrl+C.
    Set-Clipboard -Value ' '
    Write-Host 'The clipboard was cleared. If you use clipboard history (Windows key + V), clear it there too: it keeps its own copy.'
}
