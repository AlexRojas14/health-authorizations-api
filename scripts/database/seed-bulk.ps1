# Runs seed-bulk-authorizations.sql inside the docker compose SQL Server container.
# Usage (from the repository root): ./scripts/database/seed-bulk.ps1 -Total 200000
param(
    [ValidateRange(1, 5000000)]
    [int] $Total = 200000,
    [string] $Container = 'health-authorizations-sqlserver'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$password = (Get-Content (Join-Path $root '.env') | Where-Object { $_ -like 'SQL_SA_PASSWORD=*' }) -replace '^SQL_SA_PASSWORD=', ''
$sql = (Get-Content (Join-Path $PSScriptRoot 'seed-bulk-authorizations.sql') -Raw -Encoding UTF8) -replace '__TOTAL__', $Total

# Copy the script into the container (UTF-8 without BOM) instead of piping it:
# Windows PowerShell prepends a BOM when piping text to native programs.
$tempFile = Join-Path ([IO.Path]::GetTempPath()) 'seed-bulk-authorizations.sql'
[IO.File]::WriteAllText($tempFile, $sql, (New-Object System.Text.UTF8Encoding $false))

try {
    docker cp $tempFile "${Container}:/tmp/seed-bulk-authorizations.sql" | Out-Null
    $elapsed = Measure-Command {
        docker exec $Container /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $password -C -d HealthAuthorizations -b -i /tmp/seed-bulk-authorizations.sql | Out-Host
    }
    if ($LASTEXITCODE -ne 0) { throw "La carga masiva falló (código $LASTEXITCODE)." }
    Write-Host ("Carga completada: {0:N0} autorizaciones en {1:N1} s." -f $Total, $elapsed.TotalSeconds)
}
finally {
    Remove-Item $tempFile -ErrorAction SilentlyContinue
}
