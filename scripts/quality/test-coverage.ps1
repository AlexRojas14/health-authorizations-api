# Runs every test with code coverage, merges the results and fails when coverage is below
# the threshold. The same script runs locally and in the pipeline.
# Usage: ./scripts/quality/test-coverage.ps1 [-MinimumLine 80] [-MinimumBranch 80] [-Configuration Debug]
# Report: TestResults/coverage/report/index.html (Cobertura for Sonar/Azure DevOps: Cobertura.xml)

param(
    [int] $MinimumLine = 80,
    [int] $MinimumBranch = 80,
    [string] $Configuration = 'Debug'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$results = Join-Path $root 'TestResults/coverage'
$report = Join-Path $results 'report'
$settings = Join-Path $root 'codecoverage.settings.xml'

Push-Location $root
try {
    if (Test-Path $results) { Remove-Item $results -Recurse -Force }
    dotnet tool restore | Out-Null

    dotnet test --solution HealthAuthorizations.slnx --configuration $Configuration `
        --results-directory $results `
        --report-trx `
        --coverage --coverage-output-format cobertura --coverage-settings $settings
    if ($LASTEXITCODE -ne 0) { throw "Hay pruebas fallidas (código $LASTEXITCODE)." }

    dotnet reportgenerator "-reports:$results/**/*.cobertura.xml" "-targetdir:$report" `
        "-reporttypes:Html;Cobertura;TextSummary;MarkdownSummaryGithub" -verbosity:Warning
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo generar el reporte de cobertura.' }

    # Overall rates of the merged Cobertura file (0..1).
    [xml] $merged = Get-Content (Join-Path $report 'Cobertura.xml')
    $line = [math]::Round([double]::Parse($merged.coverage.'line-rate', [Globalization.CultureInfo]::InvariantCulture) * 100, 1)
    $branch = [math]::Round([double]::Parse($merged.coverage.'branch-rate', [Globalization.CultureInfo]::InvariantCulture) * 100, 1)

    Write-Host ''
    Write-Host "Cobertura de líneas:  $line % (mínimo $MinimumLine %)"
    Write-Host "Cobertura de ramas:   $branch % (mínimo $MinimumBranch %)"
    Write-Host "Reporte: $report/index.html"

    if ($line -lt $MinimumLine -or $branch -lt $MinimumBranch) {
        throw 'La cobertura está por debajo del mínimo.'
    }
}
finally {
    Pop-Location
}
