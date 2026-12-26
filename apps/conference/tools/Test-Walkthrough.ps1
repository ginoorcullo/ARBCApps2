<#
.SYNOPSIS
Plays every Conference role against a hosted TEST copy of the API and reports each check.

.DESCRIPTION
Covers quickstart step 8 of specs/001-move-to-hub: Guest, CoHost, Host, Speaker, Admin, live updates, password change
and sign-out. NEVER run it on the service real users use: each run creates three "Walkthrough" accounts and six test
questions, and briefly switches the display.

It removes its presentation, puts the display switch back and signs out its sessions. The accounts stay, with random
passwords that are never shown. The questions stay too, one done and the rest rejected.

This file holds no secrets. It asks for an Admin sign-in and never prints passwords or tokens.

.PARAMETER Api
The test service's address, without a path.

.PARAMETER OldMe
Optional: the old service's full .../api/auth/me address, to check that it refuses a sign-in from the new one.

.PARAMETER NoPause
Don't stop to let you look at the files in the bucket.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File apps/conference/tools/Test-Walkthrough.ps1 -Api https://<service>.onrender.com
#>
param(
    [Parameter(Mandatory = $true)][string]$Api,
    [string]$OldMe,
    [switch]$NoPause)

$Api = $Api.TrimEnd('/')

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
        return [pscustomobject]@{ Code = [int]$response.StatusCode; Json = $json; Bytes = $bytes }
    } catch { return [pscustomobject]@{ Code = 0; Json = $null; Bytes = [byte[]]@() } }
}
function Test-That([string]$What, $Got, $Want) {
    if ("$Got" -eq "$Want") { $script:pass++; Write-Host ('  OK    {0} ({1})' -f $What, $Got) -ForegroundColor Green }
    else { $script:fail++; Write-Host ('  FAIL  {0}: got {1}, expected {2}' -f $What, $Got, $Want) -ForegroundColor Red }
}
function New-Password { $b = New-Object byte[] 18; $r = [Security.Cryptography.RandomNumberGenerator]::Create(); $r.GetBytes($b); $r.Dispose(); return [Convert]::ToBase64String($b) }
function Get-Session([string]$Login, [string]$Password) { return Send-Api POST '/api/conference/auth/login' '' @{ login = $Login; password = $Password } }
function Read-Frame($Socket, [int]$Seconds) {
    $buffer = New-Object byte[] 8192
    $segment = New-Object 'System.ArraySegment[byte]' -ArgumentList @(, $buffer)
    $task = $Socket.ReceiveAsync($segment, [Threading.CancellationToken]::None)
    if (-not $task.Wait($Seconds * 1000)) { return $null }
    return [Text.Encoding]::UTF8.GetString($buffer, 0, $task.Result.Count)
}

Write-Host "Service: $Api"
Write-Host 'This creates test accounts and questions there. Press Ctrl+C now if real users use this service.' -ForegroundColor Yellow
$login = Read-Host 'Admin username or email'
$secure = Read-Host 'Admin password (type it, it stays hidden; or copy it and just press Enter)' -AsSecureString
$password = [System.Net.NetworkCredential]::new('', $secure).Password
if ($password.Trim([char]0x16, ' ') -eq '') { $password = "$(Get-Clipboard -Raw)".Trim(); Set-Clipboard -Value ' ' }

Write-Host 'Waking the service (up to a minute)...'
Test-That 'health' (Send-Api GET '/health').Code 200
$adminSession = Get-Session $login $password
$password = $null
if ($adminSession.Code -ne 200) { Write-Host "STOP: could not sign in as Admin (HTTP $($adminSession.Code)). Nothing was created." -ForegroundColor Red; return }
$admin = $adminSession.Json.accessToken
$me = Send-Api GET '/api/conference/auth/me' $admin
if ($me.Json.accessLevel -ne 'Admin') { Write-Host "STOP: that account is $($me.Json.accessLevel), not Admin. Nothing was created." -ForegroundColor Red; $null = Send-Api POST '/api/conference/auth/logout' '' @{ refreshToken = $adminSession.Json.refreshToken }; return }

$stamp = Get-Date -Format 'MMddHHmmss'
$refresh = @($adminSession.Json.refreshToken)
$ids = @(); $presentationId = $null; $wasLive = $null; $socket = $null
try {
    Write-Host "`nAdmin"
    Test-That 'signs in and is an Admin' $me.Json.accessLevel 'Admin'
    $token = @{}; $secret = @{}
    foreach ($role in 'CoHost', 'Host', 'Speaker') {
        $name = "walkthrough-$($role.ToLower())-$stamp"; $secret[$role] = New-Password
        $made = Send-Api POST '/api/conference/auth/signup' $admin @{ firstName = 'Walkthrough'; lastName = $role; email = "$name@example.com"; username = $name; password = $secret[$role]; accessLevel = $role }
        Test-That "creates a $role account" $made.Code 201
        $session = Get-Session $name $secret[$role]
        $token[$role] = $session.Json.accessToken; $refresh += $session.Json.refreshToken
        if ($role -eq 'CoHost') { $coHostName = $name; $coHostRefresh = $session.Json.refreshToken }
    }
    if (-not ($token.CoHost -and $token.Host -and $token.Speaker)) { Write-Host 'STOP: a test account could not sign in.' -ForegroundColor Red; return }
    Test-That 'sees the display' (Send-Api GET '/api/conference/display' $admin).Code 200
    Test-That 'lists speakers' (Send-Api GET '/api/conference/presentations/speakers' $admin).Code 200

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
    Test-That "can't create accounts" (Send-Api POST '/api/conference/auth/signup' $token.CoHost @{ firstName = 'x' }).Code 403

    Write-Host "`nLive updates (WebSocket)"
    $socket = New-Object System.Net.WebSockets.ClientWebSocket
    $wsUri = ($Api -replace '^http', 'ws') + '/hubs/conference/questions?access_token=' + [uri]::EscapeDataString($token.CoHost)
    $connected = $false
    try { $connected = $socket.ConnectAsync([uri]$wsUri, [Threading.CancellationToken]::None).Wait(30000) } catch { $connected = $false }
    Test-That 'connects' $connected 'True'
    if ($connected) {
        $hello = [Text.Encoding]::UTF8.GetBytes('{"protocol":"json","version":1}' + [char]0x1E)
        $null = $socket.SendAsync((New-Object 'System.ArraySegment[byte]' -ArgumentList @(, $hello)), 'Text', $true, [Threading.CancellationToken]::None).Wait(10000)
        $null = Read-Frame $socket 10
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
    Test-That 'changes its password' (Send-Api POST '/api/conference/auth/change-password' $token.CoHost @{ currentPassword = $secret.CoHost; newPassword = $newSecret }).Code 204
    Test-That 'old password stops working' (Get-Session $coHostName $secret.CoHost).Code 401
    $again = Get-Session $coHostName $newSecret
    Test-That 'new password works' $again.Code 200
    $renewed = Send-Api POST '/api/conference/auth/refresh-token' '' @{ refreshToken = $again.Json.refreshToken }
    Test-That 'renews its tokens' $renewed.Code 200
    Test-That 'signs out' (Send-Api POST '/api/conference/auth/logout' '' @{ refreshToken = $renewed.Json.refreshToken }).Code 204
    Test-That "can't renew after signing out" (Send-Api POST '/api/conference/auth/refresh-token' '' @{ refreshToken = $renewed.Json.refreshToken }).Code 401

    Write-Host "`nSeparate from the old service"
    if ($OldMe) { Test-That 'new sign-in is refused by the OLD service' (Send-Api GET $OldMe $token.Host).Code 401 }
    Test-That 'old address /api/questions is gone here' (Send-Api GET '/api/questions').Code 404
}
finally {
    Write-Host "`nTidying up"
    if ($socket) { $socket.Dispose() }
    if ($presentationId) { $null = Send-Api DELETE '/api/conference/presentations/screen' $admin; $null = Send-Api DELETE "/api/conference/presentations/$presentationId" $admin }
    if ($null -ne $wasLive) { Test-That 'display switch put back' (Send-Api PUT '/api/conference/display/switch' $admin @{ isLive = $wasLive }).Json.isLive $wasLive }
    foreach ($id in $ids) { $null = Send-Api POST "/api/conference/questions/$id/reject" $admin }
    foreach ($r in $refresh) { if ($r) { $null = Send-Api POST '/api/conference/auth/logout' '' @{ refreshToken = $r } } }
    $http.Dispose()
    $color = if ($script:fail -eq 0) { 'Green' } else { 'Red' }
    Write-Host "`nRESULT: $($script:pass) OK, $($script:fail) failed" -ForegroundColor $color
}
