# 0002. Controladores MVC en lugar de Minimal APIs

- **Estado**: Aceptada
- **Fecha**: 2026-12-01

## Contexto

La API tiene varios recursos (autorizaciones y seis catálogos), versionado, autorización por rol, ETags y respuestas de error uniformes. El equipo que la mantendría está acostumbrado a controladores.

## Decisión

Controladores MVC que heredan de `ApiControllerBase`. Esa clase concentra lo común: el envío a MediatR y el manejo de `ETag`, `If-Match` e `If-None-Match`. Los errores no se tratan en cada acción: un `IExceptionHandler` global traduce las excepciones del dominio y de la aplicación a `ProblemDetails` con un `code` estable. Cada acción declara sus códigos de respuesta con `[ProducesResponseType]`, de donde sale el documento OpenAPI.

## Alternativas descartadas

- **Minimal APIs**: algo más rápidas y con menos ceremonia. Pero filtros, convenciones, versionado con `Asp.Versioning.Mvc` y validación del modelo habría que armarlos a mano por grupo de rutas. La diferencia de rendimiento es despreciable frente al acceso a SQL Server.

## Consecuencias

- La estructura es la que cualquier desarrollador .NET reconoce, y los atributos documentan cada endpoint donde se define.
- Los controladores quedan delgados: reciben, envían a MediatR y traducen el resultado. Las reglas viven en Application y Domain ([0001](0001-arquitectura-limpia-y-cqrs.md)).
