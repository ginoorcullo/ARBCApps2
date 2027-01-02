<#
.SYNOPSIS
Makes the first hub admin in a hosted identity database, because only a hub admin can create accounts and give roles.

.DESCRIPTION
Automates quickstart step 7.4 of identity/specs/001-identity-api. It runs identity's own command, first-hub-admin, from this
computer, because the free host has no way to run one. Needs the .NET SDK.

Give it the username of an existing account, such as your moved Conference account: that account gets the role and keeps its
password. For a username that nobody has, it asks for the details of a new account. When there already is a hub admin, it
changes nothing.

This file holds no secrets. The connection string is read from the clipboard and the password is hidden while you type. Both are
passed on in environment variables that exist only while the command runs.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File identity/tools/Add-FirstHubAdmin.ps1
#>

function Stop-Script([string]$Why) { Write-Host "STOP: $Why" -ForegroundColor Red; exit 1 }

$project = Join-Path (Split-Path $PSScriptRoot) 'Identity.Api'

# Other programs can see a command's arguments, so everything goes in environment variables.
function Invoke-FirstHubAdmin([string]$ConnectionString, [hashtable]$Account) {
    $settings = @{
        # Never Development. That also reads this computer's user-secrets, and would take details that are missing from there.
        ASPNETCORE_ENVIRONMENT     = 'Production'
        DOTNET_ENVIRONMENT         = 'Production'
        Logging__LogLevel__Default = 'None'
        ConnectionStrings__Default = $ConnectionString
    }
    foreach ($name in 'Username', 'FirstName', 'LastName', 'Email', 'Password') {
        # Empty when it wasn't asked for, so a value that was already set in this window isn't used.
        $settings["BootstrapAdmin__$name"] = "$($Account[$name])"
    }

    try {
        foreach ($name in $settings.Keys) { Set-Item "env:$name" $settings[$name] }
        $lines = dotnet run --project $project --no-build --no-launch-profile -- first-hub-admin 2>&1
        $script:commandExit = $LASTEXITCODE
        return @($lines | ForEach-Object { "$_" })
    }
    finally {
        foreach ($name in $settings.Keys) { Remove-Item "env:$name" -ErrorAction SilentlyContinue }
    }
}

function Read-Hidden([string]$Question) {
    $typed = Read-Host $Question -AsSecureString
    return (New-Object System.Management.Automation.PSCredential 'unused', $typed).GetNetworkCredential().Password
}

# ---- Build ----------------------------------------------------------------------------------------------------------
# Before anything secret is read, because the compiler keeps running in the background with the variables it was started with.
Write-Host 'Building identity...'
$build = dotnet build $project -v q -nologo
if ($LASTEXITCODE -ne 0) { $build | Write-Host; Stop-Script 'Identity does not build.' }

try {
    # ---- Read the string --------------------------------------------------------------------------------------------
    $null = Read-Host "Neon > Connect: the branch and database of identity, with the branch's own role. Copy the string, then press Enter here"
    $copied = "$(Get-Clipboard -Raw)"
    Set-Clipboard -Value ' '
    $parts = [regex]::Match($copied, 'postgres(?:ql)?://([^:/@\s]+):([^@/\s]+)@([^:/@\s]+)(?::(\d+))?/([^?/\s''"]+)').Groups
    if (-not $parts[0].Success) { Stop-Script 'No connection string was copied. Nothing was changed.' }
    if ($parts[2].Value -match '\*\*') { Stop-Script 'The password was copied as stars. Use the copy button in Neon. Nothing was changed.' }
    $server = $parts[3].Value
    $database = [uri]::UnescapeDataString($parts[5].Value)

    # .NET needs another format than the one Neon gives. The builder adds quotes where a password needs them.
    $builder = New-Object System.Data.Common.DbConnectionStringBuilder
    $builder.Add('Host', $server)
    if ($parts[4].Success) { $builder.Add('Port', $parts[4].Value) }
    $builder.Add('Database', $database)
    $builder.Add('Username', [uri]::UnescapeDataString($parts[1].Value))
    $builder.Add('Password', [uri]::UnescapeDataString($parts[2].Value))
    # VerifyFull also checks that the server is really Neon. A local container has no certificate that can be checked.
    $builder.Add('SSL Mode', $(if ($server -in '127.0.0.1', 'localhost') { 'Require' } else { 'VerifyFull' }))
    $builder.Add('Channel Binding', 'Require')
    $connectionString = $builder.ToString()
    Write-Host "Using database '$database' on $server."

    # ---- Give the role ----------------------------------------------------------------------------------------------
    $account = @{ Username = Read-Host 'Username of the first hub admin' }
    if (-not $account.Username.Trim()) { Stop-Script 'No username was typed. Nothing was changed.' }
    Write-Host 'Looking for this account. This can take a minute when the database is asleep...'
    $answer = @(Invoke-FirstHubAdmin $connectionString $account)

    # The command names the details it misses, and it only needs them when no account has this username.
    if ($script:commandExit -ne 0 -and $answer -match 'BootstrapAdmin:FirstName' -and -not ($answer -match 'BootstrapAdmin:Username')) {
        Write-Host "No account has the username '$($account.Username.Trim())'. Fill in the rest to create it, or press Ctrl+C to stop." -ForegroundColor Yellow
        $account.FirstName = Read-Host 'First name'
        $account.LastName = Read-Host 'Last name'
        $account.Email = Read-Host 'Email'
        $account.Password = Read-Hidden 'Password (8 to 128 characters, not shown)'
        # A typing mistake would lock the only hub admin out, and this script doesn't make a second one.
        if ((Read-Hidden 'The same password again') -cne $account.Password) { Stop-Script 'The passwords are not the same. Nothing was changed.' }
        $answer = @(Invoke-FirstHubAdmin $connectionString $account)
    }

    # ---- Report -----------------------------------------------------------------------------------------------------
    if ($script:commandExit -eq 0) {
        Write-Host ($answer -join "`n") -ForegroundColor Green
    }
    elseif ($answer -match '^Could not make the first hub admin') {
        $answer | Write-Host
        if ($answer -match 'Auth\.EmailInUse') {
            Stop-Script 'Another account already has this email. To give that account the role, run this again and type its username. Nothing was changed.'
        }
        Stop-Script 'Nothing was changed.'
    }
    elseif ($answer -match '28P01') {
        Stop-Script 'The database refused the sign-in. Copy the string again. Nothing was changed.'
    }
    elseif ($answer -match '42P01|42501') {
        Stop-Script "This database has no identity tables, or this role can't use them. Choose the right database in Neon's Connect window. Nothing was changed."
    }
    else {
        # Only the messages. The rest is a long list of code lines.
        $answer -match '^Unhandled exception|^ ---> ' | Write-Host
        Stop-Script 'The command failed. Run this again: it changes nothing when the role was already given.'
    }
}
finally {
    # Also after an error, and when the script is stopped with Ctrl+C.
    Set-Clipboard -Value ' '
    Write-Host 'The clipboard was cleared. If you use clipboard history (Windows key + V), clear it there too: it keeps its own copy.'
}
