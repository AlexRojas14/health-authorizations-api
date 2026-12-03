# Guided tour of the API for the demo: runs the main scenarios in order, prints what each one
# shows and checks the expected HTTP status. It doubles as an end-to-end smoke test: it ends
# with exit code 1 if any step does not answer as expected.
#
# Usage (with the API running):
#   ./scripts/demo.ps1                                   docker compose --profile app (port 8080)
#   ./scripts/demo.ps1 -BaseUrl http://localhost:5080     dotnet run
#   ./scripts/demo.ps1 -Pause                            waits for Enter between sections
#   ./scripts/demo.ps1 -ShowEvents                       also shows the events published from the outbox
# It requests 4 tokens; the API allows 5 per minute per IP, so wait a minute between runs.

param(
    [string]$BaseUrl = 'http://localhost:8080',
    [switch]$Pause,
    [switch]$ShowEvents
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
$client = New-Object System.Net.Http.HttpClient
$client.Timeout = [TimeSpan]::FromSeconds(30)
$api = "$BaseUrl/api/v1"
$failures = 0
$correlationId = "demo-$([Guid]::NewGuid().ToString('N').Substring(0, 8))"

function Write-Section([string]$title) {
    if ($Pause) { Read-Host "`n[Enter] para continuar" | Out-Null }
    Write-Host "`n=== $title ===" -ForegroundColor Cyan
}

# Sends a request and returns status, headers and parsed body. Never throws on 4xx/5xx.
function Invoke-Api {
    param(
        [string]$Method,
        [string]$Path,
        [string]$Token,
        $Body,
        [hashtable]$Headers = @{}
    )
    $request = New-Object System.Net.Http.HttpRequestMessage ([System.Net.Http.HttpMethod]::new($Method)), "$api$Path"
    $request.Headers.TryAddWithoutValidation('X-Correlation-Id', $correlationId) | Out-Null
    if ($Token) { $request.Headers.TryAddWithoutValidation('Authorization', "Bearer $Token") | Out-Null }
    foreach ($header in $Headers.GetEnumerator()) {
        $request.Headers.TryAddWithoutValidation($header.Key, [string]$header.Value) | Out-Null
    }
    if ($null -ne $Body) {
        $json = $Body | ConvertTo-Json -Depth 10
        $request.Content = New-Object System.Net.Http.StringContent $json, ([System.Text.Encoding]::UTF8), 'application/json'
    }
    $response = $client.SendAsync($request).GetAwaiter().GetResult()
    $text = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    $parsed = $null
    if ($text) { try { $parsed = $text | ConvertFrom-Json } catch { $parsed = $text } }
    $etag = $null
    if ($response.Headers.ETag) { $etag = $response.Headers.ETag.ToString() }
    return [pscustomobject]@{
        Status   = [int]$response.StatusCode
        ETag     = $etag
        Location = $response.Headers.Location
        Body     = $parsed
    }
}

function Assert-Status($response, [int]$expected, [string]$description) {
    if ($response.Status -eq $expected) {
        Write-Host ("  [OK]    {0} -> {1}" -f $description, $response.Status) -ForegroundColor Green
    }
    else {
        $script:failures++
        Write-Host ("  [FALLA] {0} -> {1} (se esperaba {2})" -f $description, $response.Status, $expected) -ForegroundColor Red
        if ($response.Body) { Write-Host ("          {0}" -f ($response.Body | ConvertTo-Json -Depth 5 -Compress)) }
    }
}

function Write-Problem($response) {
    if ($response.Body.code) {
        Write-Host ("          code: {0} | {1}" -f $response.Body.code, $response.Body.detail) -ForegroundColor DarkGray
    }
}

function Get-Token([string]$user, [string]$password) {
    $response = Invoke-Api POST '/auth/token' -Body @{ userName = $user; password = $password }
    Assert-Status $response 200 "Token de '$user' (roles: $($response.Body.roles -join ', '))"
    return $response.Body.accessToken
}

$today = (Get-Date).ToString('yyyy-MM-dd')
$newAuthorization = @{
    affiliateId       = 1
    providerId        = 5
    authorizationDate = $today
    diagnosis         = 'Dolor abdominal'
    services          = @(
        @{ serviceTypeId = 1; description = 'Consulta de gastroenterología'; claimedAmount = 2500.00 },
        @{ serviceTypeId = 5; description = 'Sonografía abdominal'; claimedAmount = 1800.50 }
    )
}

Write-Host "API: $BaseUrl   correlation id de esta demo: $correlationId"

# ---------------------------------------------------------------------------------------------
Write-Section '1. Salud y seguridad'
$ready = $client.GetAsync("$BaseUrl/health/ready").GetAwaiter().GetResult()
Assert-Status ([pscustomobject]@{ Status = [int]$ready.StatusCode }) 200 'GET /health/ready (SQL Server responde)'
Assert-Status (Invoke-Api GET '/authorizations') 401 'Listar sin token'
Assert-Status (Invoke-Api POST '/auth/token' -Body @{ userName = 'supervisor'; password = 'incorrecta' }) 401 'Token con contraseña incorrecta'
$reader = Get-Token 'reader' 'Reader#2026'
$operator = Get-Token 'operator' 'Operator#2026'
$supervisor = Get-Token 'supervisor' 'Supervisor#2026'
$forbidden = Invoke-Api POST '/authorizations' -Token $reader -Body $newAuthorization
Assert-Status $forbidden 403 'Registrar con el rol Reader'

# ---------------------------------------------------------------------------------------------
Write-Section '2. Registrar: reparto 70/30 e idempotencia'
$key = "demo-$([Guid]::NewGuid())"
$created = Invoke-Api POST '/authorizations' -Token $operator -Body $newAuthorization -Headers @{ 'Idempotency-Key' = $key }
Assert-Status $created 201 'Registrar con Idempotency-Key'
$authorization = $created.Body
$id = $authorization.id
Write-Host ("          {0} | afiliado: {1} | contratante: {2} | intermediario: {3}" -f `
        $authorization.number, $authorization.affiliate.name, $authorization.policyholder.name, $authorization.intermediary.name)
foreach ($service in $authorization.services) {
    Write-Host ("          {0,-32} reclamado {1,10:N2} = ARS {2,10:N2} ({3}%) + afiliado {4,10:N2}" -f `
            $service.description, $service.claimedAmount, $service.insurerAmount, $service.insurerPercentage, $service.affiliateAmount)
}
Write-Host ("          Totales: reclamado {0:N2} = ARS {1:N2} + afiliado {2:N2}" -f `
        $authorization.totalClaimedAmount, $authorization.totalInsurerAmount, $authorization.totalAffiliateAmount)
Write-Host "          Location: $($created.Location)"

$retry = Invoke-Api POST '/authorizations' -Token $operator -Body $newAuthorization -Headers @{ 'Idempotency-Key' = $key }
Assert-Status $retry 200 'Reintentar con la misma clave (devuelve la misma, no duplica)'
if ($retry.Body.id -ne $id) { $failures++; Write-Host '  [FALLA] El reintento creó otra autorización' -ForegroundColor Red }

$changedBody = $newAuthorization.Clone(); $changedBody.diagnosis = 'Otro diagnóstico'
$reused = Invoke-Api POST '/authorizations' -Token $operator -Body $changedBody -Headers @{ 'Idempotency-Key' = $key }
Assert-Status $reused 422 'Misma clave con datos distintos'
Write-Problem $reused

# ---------------------------------------------------------------------------------------------
Write-Section '3. Reglas de negocio y validación'
$invalid = Invoke-Api POST '/authorizations' -Token $operator -Body @{
    affiliateId = 1; providerId = 5; authorizationDate = $today
    services    = @(@{ serviceTypeId = 1; description = ''; claimedAmount = -10 })
}
Assert-Status $invalid 400 'Monto negativo y descripción vacía'
if ($invalid.Body.errors) {
    $invalid.Body.errors.PSObject.Properties | ForEach-Object { Write-Host ("          {0}: {1}" -f $_.Name, ($_.Value -join ' ')) -ForegroundColor DarkGray }
}
$inactiveAffiliate = $newAuthorization.Clone(); $inactiveAffiliate.affiliateId = 20
$rule = Invoke-Api POST '/authorizations' -Token $operator -Body $inactiveAffiliate
Assert-Status $rule 422 'Afiliado inactivo'
Write-Problem $rule
$future = $newAuthorization.Clone(); $future.authorizationDate = (Get-Date).AddDays(3).ToString('yyyy-MM-dd')
$futureResponse = Invoke-Api POST '/authorizations' -Token $operator -Body $future
Assert-Status $futureResponse 422 'Fecha de autorización futura'
Write-Problem $futureResponse

# ---------------------------------------------------------------------------------------------
Write-Section '4. Consultar: ETag y caché condicional'
$detail = Invoke-Api GET "/authorizations/$id" -Token $reader
Assert-Status $detail 200 "Detalle de $($authorization.number) (ETag $($detail.ETag))"
Assert-Status (Invoke-Api GET "/authorizations/$id" -Token $reader -Headers @{ 'If-None-Match' = $detail.ETag }) 304 'Mismo ETag en If-None-Match (sin cambios, sin cuerpo)'
Assert-Status (Invoke-Api GET '/authorizations/999999999' -Token $reader) 404 'Autorización inexistente'

# ---------------------------------------------------------------------------------------------
Write-Section '5. Modificar: concurrencia optimista'
$update = $newAuthorization.Clone()
$update.diagnosis = 'Gastritis'
$update.services = @(@{ serviceTypeId = 1; description = 'Consulta de gastroenterología'; claimedAmount = 2500.00 })
Assert-Status (Invoke-Api PUT "/authorizations/$id" -Token $operator -Body $update) 428 'Modificar sin If-Match'
$updated = Invoke-Api PUT "/authorizations/$id" -Token $operator -Body $update -Headers @{ 'If-Match' = $detail.ETag }
Assert-Status $updated 200 "Modificar con el ETag vigente (nuevo ETag $($updated.ETag))"
$stale = Invoke-Api PUT "/authorizations/$id" -Token $operator -Body $update -Headers @{ 'If-Match' = $detail.ETag }
Assert-Status $stale 412 'Modificar con el ETag anterior (otro usuario ya cambió la autorización)'
Write-Problem $stale

# ---------------------------------------------------------------------------------------------
Write-Section '6. Inactivar: solo Supervisor, con motivo y sin borrar'
$deactivate = @{ status = 'Inactive'; reason = 'Registrada por error en la demo' }
Assert-Status (Invoke-Api PATCH "/authorizations/$id/status" -Token $operator -Body $deactivate -Headers @{ 'If-Match' = $updated.ETag }) 403 'Inactivar con el rol Operator'
$inactive = Invoke-Api PATCH "/authorizations/$id/status" -Token $supervisor -Body $deactivate -Headers @{ 'If-Match' = $updated.ETag }
Assert-Status $inactive 200 "Inactivar con el rol Supervisor (estado: $($inactive.Body.status))"
$afterInactive = Invoke-Api PUT "/authorizations/$id" -Token $operator -Body $update -Headers @{ 'If-Match' = $inactive.ETag }
Assert-Status $afterInactive 409 'Modificar una autorización inactiva'
Write-Problem $afterInactive

# ---------------------------------------------------------------------------------------------
Write-Section '7. Listar: filtros y paginación por cursor'
$page1 = Invoke-Api GET '/authorizations?affiliateId=1&pageSize=2' -Token $reader
Assert-Status $page1 200 "Página 1 del afiliado 1 ($($page1.Body.items.Count) filas)"
$page1.Body.items | ForEach-Object { Write-Host ("          {0}  {1}  {2,-8} {3,10:N2}" -f $_.number, $_.authorizationDate, $_.status, $_.totalClaimedAmount) }
if ($page1.Body.nextCursor) {
    $page2 = Invoke-Api GET "/authorizations?affiliateId=1&pageSize=2&cursor=$($page1.Body.nextCursor)" -Token $reader
    Assert-Status $page2 200 "Página 2 con nextCursor ($($page2.Body.items.Count) filas)"
    $page2.Body.items | ForEach-Object { Write-Host ("          {0}  {1}  {2,-8} {3,10:N2}" -f $_.number, $_.authorizationDate, $_.status, $_.totalClaimedAmount) }
}
Assert-Status (Invoke-Api GET '/authorizations?cursor=no-es-un-cursor' -Token $reader) 400 'Cursor manipulado'

# ---------------------------------------------------------------------------------------------
if ($ShowEvents) {
    Write-Section '8. Eventos publicados (outbox -> RabbitMQ)'
    # The publisher polls every 2 s; give it time to confirm the last event with RabbitMQ.
    Start-Sleep -Seconds 5
    $query = "SET NOCOUNT ON; SELECT RoutingKey, CONVERT(varchar(19), OccurredAt, 120), " +
        "ISNULL(CONVERT(varchar(19), ProcessedAt, 120), 'pendiente'), Attempts " +
        "FROM OutboxMessages WHERE CorrelationId = '$correlationId' ORDER BY OccurredAt"
    # Reads the outbox inside the SQL Server container, with the password the container already has.
    $previous = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    $saPassword = docker exec health-authorizations-sqlserver printenv MSSQL_SA_PASSWORD
    $rows = docker exec health-authorizations-sqlserver /opt/mssql-tools18/bin/sqlcmd `
        -S localhost -U sa -P $saPassword -C -d HealthAuthorizations -h -1 -W -s '|' -Q $query 2>&1
    $saPassword = $null
    $ErrorActionPreference = $previous
    Write-Host '          evento | registrado | publicado | intentos'
    $rows | Where-Object { "$_".Trim() } | ForEach-Object { Write-Host "          $_" }
    $published = @($rows | Where-Object { "$_" -match '^authorization\..*\|\d{4}-' -and "$_" -notmatch 'pendiente' }).Count
    if ($published -ge 3) {
        Write-Host "  [OK]    $published eventos registrados y confirmados por RabbitMQ" -ForegroundColor Green
    }
    else {
        $script:failures++
        Write-Host "  [FALLA] Se esperaban al menos 3 eventos publicados y hay $published" -ForegroundColor Red
    }
    Write-Host "  La traza completa está en el Aspire Dashboard (http://localhost:18888), filtrando por $correlationId."
}

Write-Host ''
if ($failures -eq 0) {
    Write-Host 'Demo completa: todos los pasos respondieron lo esperado.' -ForegroundColor Green
}
else {
    Write-Host "Demo con $failures paso(s) inesperado(s)." -ForegroundColor Red
    exit 1
}
