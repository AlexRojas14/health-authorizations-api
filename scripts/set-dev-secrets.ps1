# Stores the local SQL Server connection string as a user secret of the API project,
# reading the password from the .env file used by docker compose. Secrets never go to the repository.
# Usage (from the repository root): ./scripts/set-dev-secrets.ps1

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$envFile = Join-Path $root '.env'

if (-not (Test-Path $envFile)) {
    throw "No se encontró .env. Copie .env.example a .env y vuelva a ejecutar el script."
}

$values = @{}
Get-Content $envFile | Where-Object { $_ -match '^\s*([A-Z_]+)\s*=\s*(.*)$' } | ForEach-Object {
    $values[$Matches[1]] = $Matches[2].Trim()
}

$port = if ($values['SQL_PORT']) { $values['SQL_PORT'] } else { '14333' }
$connectionString = "Server=localhost,$port;Database=HealthAuthorizations;User Id=sa;Password=$($values['SQL_SA_PASSWORD']);TrustServerCertificate=True;Encrypt=True"

dotnet user-secrets set 'ConnectionStrings:Default' $connectionString --project (Join-Path $root 'src/HealthAuthorizations.Api') | Out-Null
Write-Host "Cadena de conexión guardada en user-secrets (proyecto HealthAuthorizations.Api)."

# JWT signing key: random 256-bit value, generated only once so issued tokens stay valid across runs.
$apiProject = Join-Path $root 'src/HealthAuthorizations.Api'
$existing = dotnet user-secrets list --project $apiProject | Select-String '^Jwt:SigningKey\s*='
if (-not $existing) {
    $bytes = New-Object byte[] 48
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    dotnet user-secrets set 'Jwt:SigningKey' ([Convert]::ToBase64String($bytes)) --project $apiProject | Out-Null
    Write-Host "Clave de firma JWT generada en user-secrets."
}
else {
    Write-Host "La clave de firma JWT ya existe en user-secrets."
}
