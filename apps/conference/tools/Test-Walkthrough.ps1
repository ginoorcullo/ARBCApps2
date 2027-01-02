<#
.SYNOPSIS
Plays every Conference role against the hosted TEST services and reports each check.

.DESCRIPTION
Accounts and sign-in come from identity, everything else from Conference: Guest, CoHost, Host, Speaker, Admin, someone
without a role, live updates, password change and sign-out. NEVER run it on services real users use: each run creates five
"Walkthrough" accounts and six test questions, and briefly switches the display.

It removes its presentation, puts the display switch back, and turns its accounts off, which also ends their sessions.
Their passwords are random and never shown. The questions stay, one done and the rest rejected.

This file holds no secrets. It asks for the sign-in of a hub admin who is also Admin in Conference, and never prints
passwords or tokens.

.PARAMETER Api
The address of the Conference test service, without a path.

.PARAMETER Identity
The address of the identity test service, without a path.

.PARAMETER OldMe
Optional: the old service's full .../api/auth/me address, to check that it refuses a sign-in from the new one.

.PARAMETER NoPause
Don't stop to let you look at the files in the bucket.

.PARAMETER CheckShutOut
Also turn an account off and wait until its token has run out, about 16 minutes. Then its token, its live connection and its
renewal must all be refused.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File apps/conference/tools/Test-Walkthrough.ps1 -Api https://<conference>.onrender.com -Identity https://<identity>.onrender.com
#>
param(
    [Parameter(Mandatory = $true)][string]$Api,
    [Parameter(Mandatory = $true)][string]$Identity,
    [string]$OldMe,
    [switch]$NoPause,
    [switch]$CheckShutOut)

$Api = $Api.TrimEnd('/')
$Identity = $Identity.TrimEnd('/')

Add-Type -AssemblyName System.Net.Http, System.Drawing
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$http = New-Object System.Net.Http.HttpClient
$http.Timeout = [TimeSpan]::FromSeconds(100)
$script:pass = 0; $script:fail = 0

function Send-Api([string]$Method, [string]$Path, [string]$Token, $Body, [string]$GuestId) {
    $uri = if ($Path -like 'http*') { $Path } else { "$Api$Path" }
    $request = New-Object System.Net.Http.HttpRequestMessage((New-Object System.Net.Http.HttpMethod($Method)), $uri)
    if ($Token) { $request.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue('Bearer', $Token) }
    if ($GuestId) { $request.Headers.Add('X-Guest-Id', $GuestId) }
    if ($Body -is [byte[]]) {
        $request.Content = New-Object System.Net.Http.ByteArrayContent(, $Body)
        $request.Content.Headers.ContentType = 'image/jpeg'
    } elseif ($null -ne $Body) {
        $request.Content = New-Object System.Net.Http.StringContent(($Body | ConvertTo-Json -Compress), [Text.Encoding]::UTF8, 'application/json')
    }
    try {
        $response = $http.SendAsync($request).GetAwaiter().GetResult()
        $bytes = $response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()
        $json = $null
        if ("$($response.Content.Headers.ContentType)" -like '*json*' -and $bytes.Length -gt 0) { $json = [Text.Encoding]::UTF8.GetString($bytes) | ConvertFrom-Json }
        return [pscustomobject]@{ Code = [int]$response.StatusCode; Json = $json; Bytes = $bytes; Date = $response.Headers.Date }
    } catch { return [pscustomobject]@{ Code = 0; Json = $null; Bytes = [byte[]]@(); Date = $null } }
}
function Test-That([string]$What, $Got, $Want) {
    if ("$Got" -eq "$Want") { $script:pass++; Write-Host ('  OK    {0} ({1})' -f $What, $Got) -ForegroundColor Green }
    else { $script:fail++; Write-Host ('  FAIL  {0}: got {1}, expected {2}' -f $What, $Got, $Want) -ForegroundColor Red }
}
function New-Password { $b = New-Object byte[] 18; $r = [Security.Cryptography.RandomNumberGenerator]::Create(); $r.GetBytes($b); $r.Dispose(); return [Convert]::ToBase64String($b) }
function Get-Session([string]$Login, [string]$Password) { return Send-Api POST "$Identity/api/identity/auth/login" '' @{ login = $Login; password = $Password } }
# The admin's access token lasts 15 minutes, and a pause or -CheckShutOut can take longer. Render's free plan puts identity to
# sleep after about as long, so the first try can fail. Only a 401 is a real refusal. Without a new token the clean-up fails.
function Update-Admin {
    foreach ($try in 1..6) {
        $new = Send-Api POST "$Identity/api/identity/auth/refresh-token" '' @{ refreshToken = $script:adminRefresh }
        if ($new.Code -eq 200) { $script:admin = $new.Json.accessToken; $script:adminRefresh = $new.Json.refreshToken; return }
        if ($new.Code -eq 401) { break }
        Start-Sleep -Seconds 10
    }
    Test-That "renews the hub admin's sign-in" $new.Code 200
}
function Disable-Account([string]$Id) { return Send-Api PUT "$Identity/api/identity/accounts/$Id/active" $script:admin @{ isActive = $false } }
function Send-Frame($Socket, [string]$Text) {
    $bytes = [Text.Encoding]::UTF8.GetBytes($Text + [char]0x1E)
    $null = $Socket.SendAsync((New-Object 'System.ArraySegment[byte]' -ArgumentList @(, $bytes)), 'Text', $true, [Threading.CancellationToken]::None).Wait(10000)
}
function Read-Frame($Socket, [int]$Seconds) {
    $buffer = New-Object byte[] 8192
    $segment = New-Object 'System.ArraySegment[byte]' -ArgumentList @(, $buffer)
    $task = $Socket.ReceiveAsync($segment, [Threading.CancellationToken]::None)
    if (-not $task.Wait($Seconds * 1000)) { return $null }
    return [Text.Encoding]::UTF8.GetString($buffer, 0, $task.Result.Count)
}
# Opens a live connection, or returns nothing when that fails.
function Open-Live([string]$Token) {
    $live = New-Object System.Net.WebSockets.ClientWebSocket
    $uri = ($Api -replace '^http', 'ws') + '/hubs/conference/questions?access_token=' + [uri]::EscapeDataString($Token)
    try {
        if ($live.ConnectAsync([uri]$uri, [Threading.CancellationToken]::None).Wait(30000)) {
            Send-Frame $live '{"protocol":"json","version":1}'
            $null = Read-Frame $live 10
            return $live
        }
    } catch { }
    $live.Dispose()
    return $null
}
# Waits until the service closes a live connection, and returns after how many seconds on the clock. Nothing: still open at
# the limit. It sends the same pings as a browser, because without them the service closes the connection after 30 seconds.
function Wait-LiveClosed($Socket, [Diagnostics.Stopwatch]$Clock, [double]$Limit) {
    $buffer = New-Object byte[] 8192
    $segment = New-Object 'System.ArraySegment[byte]' -ArgumentList @(, $buffer)
    try {
        $task = $Socket.ReceiveAsync($segment, [Threading.CancellationToken]::None)
        while ($Clock.Elapsed.TotalSeconds -lt $Limit) {
            Send-Frame $Socket '{"type":6}'
            if (-not $task.Wait(10000)) { continue }
            # Type 7 is SignalR's own goodbye, sent before the connection closes.
            if ($task.Result.MessageType -eq 'Close' -or [Text.Encoding]::UTF8.GetString($buffer, 0, $task.Result.Count) -match '"type":7') { return $Clock.Elapsed.TotalSeconds }
            $task = $Socket.ReceiveAsync($segment, [Threading.CancellationToken]::None)
        }
    } catch { return $Clock.Elapsed.TotalSeconds }
    return $null
}

Write-Host "Conference: $Api"
Write-Host "Identity:   $Identity"
Write-Host 'This creates test accounts and questions there. Press Ctrl+C now if real users use these services.' -ForegroundColor Yellow
$login = Read-Host 'Username or email of a hub admin who is also Admin in Conference'
$secure = Read-Host 'Password (type it, it stays hidden; or copy it and just press Enter)' -AsSecureString
$password = [System.Net.NetworkCredential]::new('', $secure).Password
if ($password.Trim([char]0x16, ' ') -eq '') { $password = "$(Get-Clipboard -Raw)".Trim(); Set-Clipboard -Value ' ' }

Write-Host 'Waking the services (up to a minute each)...'
Test-That 'Conference health' (Send-Api GET '/health').Code 200
Test-That 'identity health' (Send-Api GET "$Identity/health").Code 200
$adminSession = Get-Session $login $password
$password = $null
if ($adminSession.Code -ne 200) { Write-Host "STOP: could not sign in (HTTP $($adminSession.Code)). Nothing was created." -ForegroundColor Red; return }
$script:admin = $adminSession.Json.accessToken; $script:adminRefresh = $adminSession.Json.refreshToken
$me = (Send-Api GET "$Identity/api/identity/auth/me" $admin).Json
if ($me.roles.hub -ne 'Admin' -or $me.roles.conference -ne 'Admin') {
    Write-Host "STOP: that account must be Admin in both. It has hub: '$($me.roles.hub)', conference: '$($me.roles.conference)'. Nothing was created." -ForegroundColor Red
    $null = Send-Api POST "$Identity/api/identity/auth/logout" '' @{ refreshToken = $adminRefresh }
    return
}

$stamp = Get-Date -Format 'MMddHHmmss'
$created = @(); $ids = @(); $presentationId = $null; $wasLive = $null; $socket = $null; $watched = $null
try {
    Write-Host "`nHub admin"
    $token = @{}; $secret = @{}; $user = @{}
    foreach ($role in 'CoHost', 'Host', 'Speaker', 'Admin', 'NoRole') {
        $name = "walkthrough-$($role.ToLower())-$stamp"; $secret[$role] = New-Password
        $body = @{ firstName = 'Walkthrough'; lastName = $role; email = "$name@example.com"; username = $name; password = $secret[$role] }
        if ($role -ne 'NoRole') { $body.roles = @{ conference = $role } }
        $made = Send-Api POST "$Identity/api/identity/accounts" $admin $body
        Test-That "creates an account: $role" $made.Code 201
        if ($made.Code -eq 201) { $user[$role] = $made.Json; $created += $made.Json }
        $token[$role] = (Get-Session $name $secret[$role]).Json.accessToken
    }
    if (@($token.Values | Where-Object { $_ }).Count -lt 5) { Write-Host 'STOP: a test account could not sign in.' -ForegroundColor Red; return }

    Write-Host "`nAdmin in Conference only"
    Test-That 'sees the display' (Send-Api GET '/api/conference/display' $token.Admin).Code 200
    $speakers = Send-Api GET '/api/conference/presentations/speakers' $token.Admin
    Test-That 'lists speakers' $speakers.Code 200
    Test-That 'finds the new Speaker in that list' (@($speakers.Json | ForEach-Object { $_.id }) -contains $user.Speaker.id) 'True'
    Test-That "can't create accounts" (Send-Api POST "$Identity/api/identity/accounts" $token.Admin @{ firstName = 'x' }).Code 403

    Write-Host "`nNo role in Conference"
    Test-That "is signed in, but can't see the question list" (Send-Api GET '/api/conference/questions' $token.NoRole).Code 403
    Test-That "can't see the display" (Send-Api GET '/api/conference/display' $token.NoRole).Code 403

    Write-Host "`nGuest (no sign-in)"
    $guest = [guid]::NewGuid().ToString()
    foreach ($n in 1..5) {
        $sent = Send-Api POST '/api/conference/questions' '' @{ question = "Walkthrough test question $n" } $guest
        if ($sent.Code -eq 201) { $ids += $sent.Json.id }
    }
    Test-That 'sends 5 questions' $ids.Count 5
    Test-That '6th within a minute is refused' (Send-Api POST '/api/conference/questions' '' @{ question = 'Walkthrough test question 6' } $guest).Code 429
    Test-That "can't see the question list" (Send-Api GET '/api/conference/questions').Code 401
    if ($ids.Count -lt 5) { Write-Host 'STOP: the other roles need those questions.' -ForegroundColor Red; return }

    Write-Host "`nCoHost"
    Test-That 'lists questions' (Send-Api GET '/api/conference/questions' $token.CoHost).Code 200
    Test-That 'opens one question' (Send-Api GET "/api/conference/questions/$($ids[0])" $token.CoHost).Json.id $ids[0]
    Test-That 'queues a question' (Send-Api POST "/api/conference/questions/$($ids[0])/queue" $token.CoHost).Code 200
    Test-That 'queues a second question' (Send-Api POST "/api/conference/questions/$($ids[1])/queue" $token.CoHost).Code 200
    Test-That 'rejects a question' (Send-Api POST "/api/conference/questions/$($ids[2])/reject" $token.CoHost).Code 200
    Test-That "can't mark one done" (Send-Api POST "/api/conference/questions/$($ids[0])/done" $token.CoHost).Code 403
    Test-That "can't create accounts" (Send-Api POST "$Identity/api/identity/accounts" $token.CoHost @{ firstName = 'x' }).Code 403

    Write-Host "`nLive updates (WebSocket)"
    $socket = Open-Live $token.CoHost
    Test-That 'connects' ($null -ne $socket) 'True'
    if ($socket) {
        $live = Send-Api POST '/api/conference/questions' '' @{ question = 'Walkthrough live update question' } ([guid]::NewGuid().ToString())
        if ($live.Code -eq 201) { $ids += $live.Json.id }
        $heard = $false; $until = (Get-Date).AddSeconds(20)
        while (-not $heard -and (Get-Date) -lt $until) { $frame = Read-Frame $socket 20; if ($null -eq $frame) { break }; $heard = $frame -match 'QuestionsChanged' }
        Test-That 'hears about a new guest question' $heard 'True'
    }

    Write-Host "`nHost"
    $queue = (Send-Api GET '/api/conference/questions/queue' $token.Host).Json
    $order = @($queue.questions | ForEach-Object { $_.id })
    $wanted = @($order | Where-Object { $_ -ne $ids[0] -and $_ -ne $ids[1] }) + @($ids[1], $ids[0])
    $saved = Send-Api PUT '/api/conference/questions/queue/order' $token.Host @{ version = $queue.version; questionIds = $wanted }
    Test-That 'reorders the queue' (@($saved.Json.questions | ForEach-Object { $_.id }) -join ',') ($wanted -join ',')
    Test-That 'marks a question done' (Send-Api POST "/api/conference/questions/$($ids[0])/done" $token.Host).Code 200
    Test-That 'sends a question back' (Send-Api POST "/api/conference/questions/$($ids[1])/send-back" $token.Host).Code 200
    $wasLive = (Send-Api GET '/api/conference/display/switch' $token.Host).Json.isLive
    $switched = Send-Api PUT '/api/conference/display/switch' $token.Host @{ isLive = (-not $wasLive) }
    Test-That 'switches the display' $switched.Json.isLive (-not $wasLive)
    Test-That "can't use presentations" (Send-Api GET '/api/conference/presentations' $token.Host).Code 403

    Write-Host "`nSpeaker"
    $bitmap = New-Object System.Drawing.Bitmap(320, 180)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap); $graphics.Clear([System.Drawing.Color]::SteelBlue); $graphics.Dispose()
    $stream = New-Object IO.MemoryStream; $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Jpeg); $picture = $stream.ToArray(); $bitmap.Dispose()
    $upload = Send-Api POST '/api/conference/presentations/uploads' $token.Speaker @{ fileName = 'walkthrough.pdf'; pageCount = 1 }
    Test-That 'starts an upload' $upload.Code 201
    Test-That 'sends a page' (Send-Api PUT "/api/conference/presentations/uploads/$($upload.Json.uploadId)/pages/1" $token.Speaker $picture).Code 204
    $complete = Send-Api POST "/api/conference/presentations/uploads/$($upload.Json.uploadId)/complete" $token.Speaker
    Test-That 'completes the upload' $complete.Code 200
    $presentationId = $complete.Json.id
    $page = Send-Api GET "/api/conference/presentations/$presentationId/pages/1" $token.Speaker
    Test-That 'gets the same picture back from storage' ([Convert]::ToBase64String($page.Bytes) -eq [Convert]::ToBase64String($picture)) 'True'
    Test-That 'shows the page on screen' (Send-Api PUT '/api/conference/presentations/screen' $token.Speaker @{ presentationId = $presentationId; pageNumber = 1 }).Code 200
    Test-That "can't see the question list" (Send-Api GET '/api/conference/questions' $token.Speaker).Code 403
    if (-not $NoPause) {
        Write-Host "`n  LOOK NOW: in Cloudflare, bucket conference-hub > Objects should show manifests/ and presentations/." -ForegroundColor Yellow
        Write-Host "  The presentation ID is $presentationId. It must NOT be in any other bucket." -ForegroundColor Yellow
        $null = Read-Host '  Press Enter when you have looked'
    }
    Test-That 'stops presenting' (Send-Api DELETE '/api/conference/presentations/screen' $token.Speaker).Code 200
    $removed = Send-Api DELETE "/api/conference/presentations/$presentationId" $token.Speaker
    Test-That 'deletes the presentation' $removed.Code 204
    if ($removed.Code -eq 204) { $presentationId = $null }

    Write-Host "`nAny account"
    $newSecret = New-Password
    Test-That 'changes its password' (Send-Api POST "$Identity/api/identity/auth/change-password" $token.CoHost @{ currentPassword = $secret.CoHost; newPassword = $newSecret }).Code 204
    Test-That 'old password stops working' (Get-Session $user.CoHost.username $secret.CoHost).Code 401
    $again = Get-Session $user.CoHost.username $newSecret
    Test-That 'new password works' $again.Code 200
    $renewed = Send-Api POST "$Identity/api/identity/auth/refresh-token" '' @{ refreshToken = $again.Json.refreshToken }
    Test-That 'renews its tokens' $renewed.Code 200
    Test-That 'uses Conference with the renewed token' (Send-Api GET '/api/conference/questions' $renewed.Json.accessToken).Code 200
    Test-That 'signs out' (Send-Api POST "$Identity/api/identity/auth/logout" '' @{ refreshToken = $renewed.Json.refreshToken }).Code 204
    Test-That "can't renew after signing out" (Send-Api POST "$Identity/api/identity/auth/refresh-token" '' @{ refreshToken = $renewed.Json.refreshToken }).Code 401

    Write-Host "`nSeparate from the old service"
    if ($OldMe) { Test-That 'new sign-in is refused by the OLD service' (Send-Api GET $OldMe $token.Host).Code 401 }
    Test-That 'old address /api/questions is gone here' (Send-Api GET '/api/questions').Code 404
    Test-That "Conference's own sign-in is gone" (Send-Api POST '/api/conference/auth/login' '' @{ login = 'x'; password = 'x' }).Code 404

    if ($CheckShutOut) {
        Write-Host "`nSomeone whose account is turned off"
        Update-Admin
        $last = Get-Session $user.Host.username $secret.Host
        $clock = [Diagnostics.Stopwatch]::StartNew()
        # How long the token lasts by the service's own clock, because this computer's clock can be wrong.
        $life = ([DateTimeOffset]$last.Json.accessTokenExpiresAt - $last.Date).TotalSeconds
        $watched = Open-Live $last.Json.accessToken
        Test-That 'has a live connection' ($null -ne $watched) 'True'
        Test-That 'is turned off' (Disable-Account $user.Host.id).Json.isActive 'False'
        Test-That "can't renew, right away" (Send-Api POST "$Identity/api/identity/auth/refresh-token" '' @{ refreshToken = $last.Json.refreshToken }).Code 401
        Test-That "can't sign in again" (Get-Session $user.Host.username $secret.Host).Code 401
        Test-That 'its open token works until it runs out' (Send-Api GET '/api/conference/questions' $last.Json.accessToken).Code 200
        if ($watched) {
            Write-Host "  Waiting until the token runs out, at about $((Get-Date).AddSeconds($life).ToString('HH:mm')). Keep this computer awake." -ForegroundColor Yellow
            $closed = Wait-LiveClosed $watched $clock ($life + 30)
            Test-That 'its live connection stayed open until then' ($null -eq $closed -or $closed -ge $life - 5) 'True'
            Test-That 'its live connection is closed now' ($null -ne $closed) 'True'
        }
        # Conference accepts a token for 30 seconds longer, in case the clocks of the two services differ.
        $rest = $life + 35 - $clock.Elapsed.TotalSeconds
        if ($rest -gt 0) { Start-Sleep -Seconds ([Math]::Ceiling($rest)) }
        Test-That 'its token is refused now' (Send-Api GET '/api/conference/questions' $last.Json.accessToken).Code 401
    }
}
finally {
    Write-Host "`nTidying up"
    foreach ($s in $socket, $watched) { if ($s) { $s.Dispose() } }
    Update-Admin
    if ($presentationId) { $null = Send-Api DELETE '/api/conference/presentations/screen' $admin; $null = Send-Api DELETE "/api/conference/presentations/$presentationId" $admin }
    if ($null -ne $wasLive) { Test-That 'display switch put back' (Send-Api PUT '/api/conference/display/switch' $admin @{ isLive = $wasLive }).Json.isLive $wasLive }
    foreach ($id in $ids) { $null = Send-Api POST "/api/conference/questions/$id/reject" $admin }
    $left = @($created | Where-Object { (Disable-Account $_.id).Json.isActive -ne $false })
    Test-That 'test accounts that are still on' $left.Count 0
    if ($left) { Write-Host "  Turn these off by hand: $(@($left | ForEach-Object { $_.username }) -join ', ')" -ForegroundColor Yellow }
    Test-That 'hub admin signs out' (Send-Api POST "$Identity/api/identity/auth/logout" '' @{ refreshToken = $adminRefresh }).Code 204
    $http.Dispose()
    $color = if ($script:fail -eq 0) { 'Green' } else { 'Red' }
    Write-Host "`nRESULT: $($script:pass) OK, $($script:fail) failed" -ForegroundColor $color
}
