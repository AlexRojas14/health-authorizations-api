# Static analysis, coverage and quality gate in SonarCloud (or a SonarQube server).
# Usage:
#   $env:SONAR_TOKEN = '<token>'   # never in the repository; a secret variable in the pipeline
#   ./scripts/quality/sonar.ps1 -Organization <org> -ProjectKey <key>
# The same build rules already run on every compile through SonarAnalyzer.CSharp; this adds
# the dashboard, history, duplication, security hotspots and the quality gate.

param(
    [Parameter(Mandatory)] [string] $Organization,
    [Parameter(Mandatory)] [string] $ProjectKey,
    [string] $HostUrl = 'https://sonarcloud.io',
    [string] $Branch,
    [string] $PullRequestKey,
    [string] $PullRequestBranch,
    [string] $PullRequestBase = 'main'
)

$ErrorActionPreference = 'Stop'
if (-not $env:SONAR_TOKEN) { throw 'Defina la variable de entorno SONAR_TOKEN.' }

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$results = Join-Path $root 'TestResults/sonar'

$arguments = @(
    "/k:$ProjectKey",
    "/o:$Organization",
    "/d:sonar.host.url=$HostUrl",
    "/d:sonar.token=$env:SONAR_TOKEN",
    # Sonar's C# plugin reads the Visual Studio XML coverage format and TRX test results.
    "/d:sonar.cs.vscoveragexml.reportsPaths=$results/**/*.xml",
    "/d:sonar.cs.vstest.reportsPaths=$results/**/*.trx",
    # Generated code and the sample consumer are not part of the product.
    '/d:sonar.exclusions=**/Persistence/Migrations/**,**/obj/**,**/bin/**',
    '/d:sonar.coverage.exclusions=samples/**,tests/**,**/Program.cs,**/DesignTimeDbContextFactory.cs',
    '/d:sonar.cpd.exclusions=tests/**',
    '/d:sonar.qualitygate.wait=true'
)
if ($PullRequestKey) {
    $arguments += "/d:sonar.pullrequest.key=$PullRequestKey", "/d:sonar.pullrequest.branch=$PullRequestBranch", "/d:sonar.pullrequest.base=$PullRequestBase"
}
elseif ($Branch) {
    $arguments += "/d:sonar.branch.name=$Branch"
}

Push-Location $root
try {
    if (Test-Path $results) { Remove-Item $results -Recurse -Force }
    dotnet tool restore | Out-Null

    dotnet sonarscanner begin @arguments
    if ($LASTEXITCODE -ne 0) { throw 'Falló sonarscanner begin.' }

    dotnet build HealthAuthorizations.slnx --no-incremental
    if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación.' }

    dotnet test --solution HealthAuthorizations.slnx --no-build --results-directory $results --report-trx `
        --coverage --coverage-output-format xml --coverage-settings (Join-Path $root 'codecoverage.settings.xml')
    if ($LASTEXITCODE -ne 0) { throw 'Hay pruebas fallidas.' }

    # Uploads the analysis and, with sonar.qualitygate.wait, fails if the quality gate fails.
    dotnet sonarscanner end "/d:sonar.token=$env:SONAR_TOKEN"
    if ($LASTEXITCODE -ne 0) { throw 'El análisis no pasó el quality gate.' }
}
finally {
    Pop-Location
}
