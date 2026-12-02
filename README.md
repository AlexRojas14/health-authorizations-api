# API de Autorizaciones de Salud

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

## Estructura

```
src/
  Autorizaciones.Domain          Entidades, reglas de negocio y eventos de dominio
  Autorizaciones.Application     Casos de uso (CQRS con MediatR), validaciones y DTOs
  Autorizaciones.Infrastructure  EF Core, mensajería, seguridad
  Autorizaciones.Api             Endpoints, middleware y documentación OpenAPI
tests/
  Autorizaciones.UnitTests
  Autorizaciones.IntegrationTests
  Autorizaciones.ArchitectureTests
```
