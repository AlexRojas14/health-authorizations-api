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

## API

- **Documentación interactiva (Scalar)**: <http://localhost:5080/scalar/v1> (la raíz `/` redirige ahí).
- **OpenAPI**: <http://localhost:5080/openapi/v1.json>.
- **Ejemplos listos para ejecutar**: [`HealthAuthorizations.Api.http`](src/HealthAuthorizations.Api/HealthAuthorizations.Api.http) (Visual Studio / VS Code REST Client).
- Versionado en la URL (`/api/v1/...`); la respuesta indica las versiones soportadas en `api-supported-versions`.

| Método | Ruta | Descripción |
|---|---|---|
| `GET` | `/api/v1/authorizations` | Listado con filtros y paginación por cursor (`nextCursor`) |
| `GET` | `/api/v1/authorizations/{id}` | Detalle; devuelve `ETag` (admite `If-None-Match` → `304`) |
| `POST` | `/api/v1/authorizations` | Registro; `201` + `Location`. Con `Idempotency-Key` los reintentos no duplican |
| `PUT` | `/api/v1/authorizations/{id}` | Modificación; requiere `If-Match` |
| `PATCH` | `/api/v1/authorizations/{id}/status` | Desactivación con motivo; requiere `If-Match` |
| `GET` | `/api/v1/service-types`, `/provider-types`, `/intermediaries`, `/policyholders` | Catálogos (`?onlyActive=true`) |
| `GET` | `/api/v1/providers`, `/api/v1/affiliates` | Prestadores por tipo; búsqueda paginada de afiliados |
| `GET` | `/api/v1/cost-sharing-policies` | Políticas de distribución vigentes e históricas |

**Errores**: siempre `application/problem+json` (RFC 9457) con un `code` estable y el `traceId`.

| Código HTTP | Cuándo | `code` de ejemplo |
|---|---|---|
| 400 | Datos inválidos (detalle por campo en `errors`) o JSON mal formado | `VALIDATION_FAILED`, `BAD_REQUEST` |
| 404 | La autorización no existe | `NOT_FOUND` |
| 409 | Operación no permitida por el estado actual | `INACTIVE_AUTHORIZATION`, `INVALID_STATUS_TRANSITION` |
| 412 | La versión enviada en `If-Match` está desactualizada | `CONCURRENCY_CONFLICT` |
| 422 | Regla de negocio o referencia inexistente | `INACTIVE_AFFILIATE`, `SERVICE_NOT_ALLOWED`, `AFFILIATE_NOT_FOUND`, `IDEMPOTENCY_KEY_REUSED` |
| 428 | Falta `If-Match` al modificar | `PRECONDITION_REQUIRED` |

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
