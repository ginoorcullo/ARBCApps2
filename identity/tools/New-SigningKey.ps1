<#
.SYNOPSIS
Makes a new key pair for the hub's access tokens, and hands it over without showing the private key.

.DESCRIPTION
Identity signs with the private key. Every API, identity included, checks tokens with the public key.

With -Local, it saves the pair in the user-secrets of identity, and the public key in those of Conference. Run it again to
replace them: anyone signed in locally renews by themselves or signs in again.

Without -Local, it puts first the private and then the public key on the clipboard, for Render, and clears the clipboard at
the end. Nothing is saved, so a lost private key can't be brought back. Make a new pair instead.

This file holds no secrets, and the private key is never printed.

.PARAMETER Local
Save the keys for this computer instead of copying them for Render.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File identity/tools/New-SigningKey.ps1 -Local

.EXAMPLE
powershell -ExecutionPolicy Bypass -File identity/tools/New-SigningKey.ps1
#>
param([switch]$Local)

function Write-Stop([string]$Why) { Write-Host "STOP: $Why" -ForegroundColor Red }

$privateSetting = 'Auth:SigningKey'
$publicSetting = 'HubToken:PublicKeys:0'
$root = Split-Path (Split-Path $PSScriptRoot)
$identity = Join-Path $root 'identity/Identity.Api'
$conference = Join-Path $root 'apps/conference/Conference.Api'

# Saves settings given as JSON. They go through standard input, because other programs can see a command's arguments.
function Save-UserSecret([string]$Project, [string]$Json) {
    # In a UTF-8 console, Windows PowerShell puts a marker (BOM) in front of piped text, which dotnet can't read as JSON.
    $before = [Console]::InputEncoding
    $OutputEncoding = New-Object System.Text.ASCIIEncoding
    try {
        [Console]::InputEncoding = $OutputEncoding
        $null = $Json | dotnet user-secrets set --project $Project
        return $LASTEXITCODE -eq 0
    }
    finally { [Console]::InputEncoding = $before }
}

# ---- Make the pair --------------------------------------------------------------------------------------------------
Write-Host 'Building identity...'
$build = dotnet build $identity -v q -nologo
if ($LASTEXITCODE -ne 0) { $build | Write-Host; Write-Stop 'Identity does not build.'; exit 1 }

$printed = dotnet run --project $identity --no-build --no-launch-profile -- new-signing-key
$json = @($printed) -like '{*' | Select-Object -First 1
$pair = if ($json) { $json | ConvertFrom-Json }
if ($LASTEXITCODE -ne 0 -or -not $pair.$privateSetting -or -not $pair.$publicSetting) {
    Write-Stop 'No key pair was made.'
    exit 1
}

# ---- This computer --------------------------------------------------------------------------------------------------
if ($Local) {
    if (-not (Save-UserSecret $identity $json)) { Write-Stop 'Saving the pair for identity failed. Nothing changed.'; exit 1 }

    $publicOnly = @{ $publicSetting = $pair.$publicSetting } | ConvertTo-Json -Compress
    if (-not (Save-UserSecret $conference $publicOnly)) { Write-Stop 'Conference has no matching public key yet. Run this again.'; exit 1 }

    Write-Host 'Saved. Identity has the new pair, and Conference has the public key. Restart them if they are running.' -ForegroundColor Green
    exit 0
}

# ---- Render ---------------------------------------------------------------------------------------------------------
try {
    Set-Clipboard -Value $pair.$privateSetting
    $null = Read-Host '1) The PRIVATE key is on the clipboard. Paste it in Render as Auth__SigningKey, for identity only. Then press Enter here'
    Set-Clipboard -Value $pair.$publicSetting
    $null = Read-Host '2) The public key is on the clipboard. Paste it in Render as HubToken__PublicKeys__0, for identity and every app. Then press Enter here'
}
finally {
    # Also when the script is stopped with Ctrl+C.
    Set-Clipboard -Value ' '
}

Write-Host 'Done. The clipboard is cleared.' -ForegroundColor Green
Write-Host 'If you use clipboard history (Windows key + V), clear it there too: it keeps its own copy.'
