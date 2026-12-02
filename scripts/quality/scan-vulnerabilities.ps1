# Security scan of dependencies, container images and Docker configuration.
# Fails when a fixable HIGH or CRITICAL vulnerability is found. Same script locally and in the pipeline.
# Usage:
#   ./scripts/quality/scan-vulnerabilities.ps1                       # everything, local images (:local)
#   ./scripts/quality/scan-vulnerabilities.ps1 -SkipImages           # packages and Dockerfile only
#   ./scripts/quality/scan-vulnerabilities.ps1 -Images ghcr.io/o/api:1.0 -SkipPackages -SkipConfig -SbomDirectory out
# Requires Docker (Trivy runs in a container; nothing to install).

param(
    [string[]] $Images = ('health-authorizations-api:local', 'health-authorizations-migrations:local', 'health-authorizations-events-consumer:local'),
    [switch] $SkipImages,
    [switch] $SkipPackages,
    [switch] $SkipConfig,
    # When set, a CycloneDX SBOM (software bill of materials) of each image is written here.
    [string] $SbomDirectory,
    [string] $Severity = 'HIGH,CRITICAL'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$trivyImage = 'aquasec/trivy:0.76.2'
$failures = @()

Push-Location $root
try {
    # 1. NuGet packages, including transitive ones (the build also blocks them through NuGetAudit).
    if (-not $SkipPackages) {
        Write-Host '== Paquetes NuGet vulnerables =='
        $output = dotnet list HealthAuthorizations.slnx package --vulnerable --include-transitive 2>&1
        $output | Write-Host
        if ($output -match 'has the following vulnerable packages') { $failures += 'paquetes NuGet' }
    }

    # Trivy keeps its vulnerability database in a named volume, so it is downloaded once.
    $trivy = @('run', '--rm', '-v', 'trivy-cache:/root/.cache/', '-v', "${root}:/src:ro")

    # 2. Dockerfile and compose misconfigurations (root user, missing limits, secrets...).
    if (-not $SkipConfig) {
        Write-Host '== Configuración de Docker =='
        docker @trivy $trivyImage config --skip-version-check --severity $Severity --exit-code 1 /src
        if ($LASTEXITCODE -ne 0) { $failures += 'configuración de Docker' }
    }

    # 3. OS packages and .NET libraries inside each image. Only fixable findings fail the
    #    build: an unfixed one has no action available other than following the base image.
    if (-not $SkipImages) {
        $imageArgs = $trivy + @('-v', '//var/run/docker.sock:/var/run/docker.sock')
        if ($SbomDirectory) {
            New-Item -ItemType Directory -Force $SbomDirectory | Out-Null
            $imageArgs += @('-v', "$((Resolve-Path $SbomDirectory).Path):/out")
        }

        foreach ($image in $Images) {
            Write-Host "== Imagen $image =="
            docker @imageArgs $trivyImage image --skip-version-check `
                --scanners vuln --severity $Severity --ignore-unfixed --exit-code 1 $image
            if ($LASTEXITCODE -ne 0) { $failures += "imagen $image" }

            if ($SbomDirectory) {
                $name = ($image -split '/')[-1] -replace '[:@]', '_'
                docker @imageArgs $trivyImage image --skip-version-check --quiet `
                    --format cyclonedx --output "/out/$name.cdx.json" $image
                if ($LASTEXITCODE -ne 0) { $failures += "SBOM de $image" }
            }
        }
    }

    if ($failures.Count -gt 0) {
        throw "Vulnerabilidades encontradas en: $($failures -join ', ')"
    }

    Write-Host 'Sin vulnerabilidades HIGH/CRITICAL corregibles.'
}
finally {
    Pop-Location
}
