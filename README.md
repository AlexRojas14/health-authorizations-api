# Health Authorizations API

API REST en .NET 10 para registrar, consultar, modificar e inactivar autorizaciones de servicios de salud, con distribución de montos entre la ARS y el afiliado.

> 🚧 En construcción. Las instrucciones completas se agregarán al finalizar el proyecto.

## Requisitos

- .NET SDK 10 (fijado en `global.json`)
- Docker Desktop (backend WSL 2)

## Levantar dependencias

```bash
cp .env.example .env        # ajustar la contraseña de SQL Server
docker compose up -d --wait
```

| Servicio   | Puerto local |
|------------|--------------|
| SQL Server | 14333        |

## Ejecutar pruebas

```bash
dotnet test
```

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
