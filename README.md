# Health Authorizations API

API REST en .NET 10 para registrar, consultar, modificar e inactivar autorizaciones de servicios de salud, con distribución de montos entre la ARS y el afiliado.

> 🚧 En construcción. Las instrucciones completas se agregarán al finalizar el proyecto.

## Requisitos

- .NET SDK 10 (fijado en `global.json`)
- Docker Desktop (backend WSL 2)

## Desarrollo local

```powershell
Copy-Item .env.example .env              # ajustar la contraseña de SQL Server
docker compose up -d --wait              # SQL Server en localhost:14333
dotnet tool restore                      # instala dotnet-ef (manifiesto local)
./scripts/set-dev-secrets.ps1            # guarda la cadena de conexión en user-secrets
dotnet run --project src/HealthAuthorizations.Api
```

En `Development` la API aplica las migraciones al arrancar (`Database:ApplyMigrationsOnStartup`), incluidos los catálogos iniciales.

| Servicio   | Puerto local |
|------------|--------------|
| API        | 5080         |
| SQL Server | 14333        |

**Licencia de MediatR y AutoMapper** (edición Community, gratuita): sin clave ambas funcionan y solo registran una advertencia. Para configurarla:

```powershell
dotnet user-secrets set "LuckyPennySoftware:LicenseKey" "<clave>" --project src/HealthAuthorizations.Api
```

o con la variable de entorno `LUCKYPENNY_LICENSE_KEY`.

## Base de datos

- **Migraciones EF Core**: `src/HealthAuthorizations.Infrastructure/Persistence/Migrations`.
- **Script SQL idempotente** (para aplicar sin .NET): [`scripts/database/migrations.sql`](scripts/database/migrations.sql).
- **Datos iniciales**: 6 tipos de servicio, 4 tipos de prestador con sus servicios permitidos, 10 prestadores, 3 intermediarios, 5 contratantes, 20 afiliados y la política 70/30. Incluye un prestador y un afiliado **inactivos** para probar esas reglas.
- **Carga masiva** para pruebas de rendimiento: `./scripts/database/seed-bulk.ps1 -Total 200000`. Ver [línea base de rendimiento](docs/performance-baseline.md).

Nueva migración:

```powershell
dotnet ef migrations add <Nombre> --project src/HealthAuthorizations.Infrastructure --startup-project src/HealthAuthorizations.Api --output-dir Persistence/Migrations
```

## Ejecutar pruebas

```powershell
dotnet test
```

Las pruebas de integración levantan su propio SQL Server con Testcontainers (requiere Docker). Con poca RAM conviene detener antes el SQL Server de desarrollo: `docker compose stop`.

## Estructura

```
src/
  HealthAuthorizations.Domain          Entidades, reglas de negocio y eventos de dominio
  HealthAuthorizations.Application     Casos de uso (CQRS con MediatR), validaciones y DTOs
  HealthAuthorizations.Infrastructure  EF Core, mensajería y seguridad
  HealthAuthorizations.Api             Endpoints, middleware y documentación OpenAPI
tests/
  HealthAuthorizations.UnitTests
  HealthAuthorizations.IntegrationTests
  HealthAuthorizations.ArchitectureTests
```

## Glosario (español → código)

| Negocio | Código |
|---|---|
| Autorización / Detalle | `Authorization` / `AuthorizationDetail` |
| Afiliado | `Affiliate` |
| Contratante (cliente) | `Policyholder` |
| Intermediario | `Intermediary` |
| Prestador / Tipo de prestador | `Provider` / `ProviderType` |
| Tipo de servicio | `ServiceType` |
| Política de distribución (70 % ARS / 30 % afiliado) | `CostSharingPolicy` |
| Monto reclamado / ARS / afiliado | `ClaimedAmount` / `InsurerAmount` / `AffiliateAmount` |
