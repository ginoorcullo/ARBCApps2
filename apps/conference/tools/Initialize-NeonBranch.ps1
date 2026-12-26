<#
.SYNOPSIS
Checks and cleans a fresh conference-hub branch in Neon, then copies the connection strings Render and GitHub need.

.DESCRIPTION
Automates quickstart steps 6.1 and 6.2 of specs/001-move-to-hub. Run it after creating the branch or using "Reset from
parent", once the role's password has been reset ON THE BRANCH and while the Render service is suspended. Needs Docker.

It stops before changing anything unless the first string belongs to the conference-hub compute, its password fails on
production, and exactly one database has Conference's tables. Then it shows the counts and asks before it deletes guests'
names and churches, sessions and reset codes on the branch.

This file holds no secrets. Strings are read from the clipboard, never printed, and gone when the script ends.

.PARAMETER DockerNetwork
The Docker network psql runs in. Only for trying the script against local containers.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File apps/conference/tools/Initialize-NeonBranch.ps1
#>
param([string]$DockerNetwork = 'bridge')

function Clear-Secret { $env:DBURL = $null; Set-Clipboard -Value ' ' }
function Write-Stop([string]$Why) { Write-Host "STOP: $Why" -ForegroundColor Red; Clear-Secret }
function Invoke-Sql([string]$Url, [string]$Sql) {
    $env:DBURL = $Url
    $out = $Sql | docker run --rm -i --network $DockerNetwork -e DBURL postgres:18 sh -c 'psql $DBURL -X -At -v ON_ERROR_STOP=1 -1 -f - 2>&1'
    $script:sqlExit = $LASTEXITCODE
    return (@($out) -join "`n")
}
function Get-UrlHost([string]$Text) { return [regex]::Match($Text, '@([^/\s]+)/').Groups[1].Value }

$countSql = @'
SELECT (SELECT count(*) FROM public."__EFMigrationsHistory"), (SELECT count(*) FROM question."QuestionPool"),
       (SELECT count(*) FROM users."RefreshToken"), (SELECT count(*) FROM users."PasswordResetCode"),
       (SELECT count(*) FROM question."QuestionPool" WHERE "AskedBy" IS NOT NULL OR "OtherDetails" ? 'Church');
'@
$cleanSql = @'
UPDATE question."QuestionPool"
SET "AskedBy" = NULL, "OtherDetails" = "OtherDetails" - 'Church'
WHERE "AskedBy" IS NOT NULL OR "OtherDetails" ? 'Church';
DELETE FROM users."RefreshToken";
DELETE FROM users."PasswordResetCode";
'@
function Get-Count([string]$Url) {
    $v = (Invoke-Sql $Url $countSql) -split '\|'
    if ($script:sqlExit -ne 0 -or $v.Count -ne 5) { return $null }
    return [pscustomobject]@{ migrations = [int]$v[0]; questions = [int]$v[1]; sessions = [int]$v[2]; codes = [int]$v[3]; named_guests = [int]$v[4] }
}
function Show-Count($c) { Write-Host "  migrations=$($c.migrations)  questions=$($c.questions)  sessions=$($c.sessions)  codes=$($c.codes)  named_guests=$($c.named_guests)" }

docker version --format '{{.Server.Version}}' | Out-Null
if ($LASTEXITCODE -ne 0) { Write-Stop 'Docker is not running. Start Docker Desktop and run this again.'; return }

# ---- Read the strings -----------------------------------------------------------------------------------------------
$null = Read-Host '1) Neon > Connect: branch conference-hub, pooling OFF. Copy the string, then press Enter here'
$url = [regex]::Match("$(Get-Clipboard -Raw)", 'postgres(ql)?://[^\s''"]+').Value
$null = Read-Host '2) Neon > Connect: branch production, pooling OFF. Copy the string, then press Enter here'
$prodHost = Get-UrlHost "$(Get-Clipboard -Raw)"
$null = Read-Host '3) Neon > Branches > conference-hub: copy the compute ID (ep-...), then press Enter here'
$computeId = [regex]::Match("$(Get-Clipboard -Raw)", 'ep-[a-z0-9-]+').Value
Set-Clipboard -Value ' '
$branchHost = Get-UrlHost $url

if (-not $branchHost) { Write-Stop 'No conference-hub string was copied.'; return }
if (-not $prodHost) { Write-Stop 'No production string was copied.'; return }
if (-not $computeId) { Write-Stop 'No compute ID was copied. It starts with ep-.'; return }
if ($url -match '\*\*') { Write-Stop 'The password was copied as stars. Use the copy button in Neon.'; return }
if ("$branchHost $prodHost" -match '-pooler') { Write-Stop 'Turn connection pooling OFF and copy again.'; return }
if ($branchHost -eq $prodHost) { Write-Stop 'Both strings are for the same branch.'; return }
Write-Host "Branch host:     $branchHost"
Write-Host "Production host: $prodHost"
if (($branchHost -split '\.')[0] -ne $computeId) { Write-Stop "The first string is not for conference-hub (its compute is $computeId). Nothing was changed."; return }

# ---- Check the passwords --------------------------------------------------------------------------------------------
$null = Invoke-Sql $url 'SELECT 1;'
if ($script:sqlExit -ne 0) { Write-Stop 'Could not sign in to the branch. Copy its string again.'; return }
$answer = Invoke-Sql ($url -replace '@[^/]+/', "@$prodHost/") 'SELECT 1;'
if ($script:sqlExit -eq 0) { Write-Stop 'The branch password also opens PRODUCTION. Reset the password on conference-hub. Nothing was changed.'; return }
if ($answer -notmatch 'password authentication failed') { Write-Stop 'Production gave an unexpected answer, so the password check proves nothing. Nothing was changed.'; return }
Write-Host 'OK: the branch password works on the branch and fails on production.' -ForegroundColor Green

# ---- Find Conference's database --------------------------------------------------------------------------------------
$found = @()
foreach ($db in ((Invoke-Sql $url 'SELECT datname FROM pg_database WHERE NOT datistemplate ORDER BY 1;') -split "`n")) {
    $try = $url -replace '(@[^/]+/)[^?]*', ('${1}' + $db)
    if ((Invoke-Sql $try 'SELECT to_regclass(''question."QuestionPool"'') IS NOT NULL;') -eq 't') { $found += $db }
}
if ($found.Count -ne 1) { Write-Stop "Found $($found.Count) databases with Conference's tables; expected 1. Is this the old Neon project?"; return }
$url = $url -replace '(@[^/]+/)[^?]*', ('${1}' + $found[0])
Write-Host "OK: using database '$($found[0])'." -ForegroundColor Green

# ---- Clean ----------------------------------------------------------------------------------------------------------
$before = Get-Count $url
if (-not $before) { Write-Stop 'Could not read the counts. Nothing was changed.'; return }
Write-Host 'Before:'; Show-Count $before
if ($before.migrations -lt 1) { Write-Stop 'This database has no recorded migrations. Nothing was changed.'; return }
Write-Host "This permanently removes guest names, churches, sessions and reset codes from $branchHost."
if ((Read-Host 'Type CLEAN to go ahead') -ne 'CLEAN') { Write-Stop 'Cancelled. Nothing was changed.'; return }
$null = Invoke-Sql $url $cleanSql
if ($script:sqlExit -ne 0) { Write-Stop 'The clean-up failed, so all of it was undone.'; return }
$after = Get-Count $url
Write-Host 'After:'; Show-Count $after
if ($after.sessions + $after.codes + $after.named_guests -ne 0 -or $after.questions -ne $before.questions -or $after.migrations -ne $before.migrations) { Write-Stop 'The counts are not what we expect.'; return }
Write-Host 'OK: the branch is clean.' -ForegroundColor Green

# ---- Strings for Render and GitHub ----------------------------------------------------------------------------------
$pooledHost = $branchHost -replace '^([^.]+)', '$1-pooler'
$null = Invoke-Sql ($url -replace '@[^/]+/', "@$pooledHost/") 'SELECT 1;'
if ($script:sqlExit -ne 0) { Write-Stop 'The branch is clean, but its pooled address did not answer.'; return }
$login = [regex]::Match($url, '//([^:]+):([^@]+)@')
$user = [uri]::UnescapeDataString($login.Groups[1].Value)
$pass = [uri]::UnescapeDataString($login.Groups[2].Value)
Set-Clipboard -Value "Host=$pooledHost;Database=$($found[0]);Username=$user;Password=$pass;SSL Mode=VerifyFull;Channel Binding=Require"
$null = Read-Host 'COPIED for Render. Paste it as ConnectionStrings__Default and save, then press Enter here'
Set-Clipboard -Value $url
$null = Read-Host 'COPIED for GitHub. Paste it as the secret NEON_DIRECT_DATABASE_URL and save, then press Enter here'
Clear-Secret
Write-Host 'DONE. The clipboard was cleared.' -ForegroundColor Green
