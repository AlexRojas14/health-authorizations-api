# Registro de decisiones de arquitectura (ADR)

Cada decisión importante queda escrita con su contexto, las alternativas que se descartaron y sus consecuencias. Así, quien llegue al proyecto entiende por qué el código es como es antes de cambiarlo.

| # | Decisión | Estado |
|---|---|---|
| [0001](0001-arquitectura-limpia-y-cqrs.md) | Arquitectura limpia por capas con casos de uso CQRS (MediatR) | Aceptada |
| [0002](0002-controladores-mvc.md) | Controladores MVC en lugar de Minimal APIs | Aceptada |
| [0003](0003-dominio-rico-y-politica-de-distribucion.md) | Agregado rico y política de distribución configurable | Aceptada |
| [0004](0004-snapshot-de-contratante-e-intermediario.md) | Contratante e intermediario derivados del afiliado y guardados como snapshot | Aceptada |
| [0005](0005-identificador-por-secuencia.md) | Identificador por secuencia de SQL Server y número legible | Aceptada |
| [0006](0006-inactivacion-logica.md) | Inactivación lógica con motivo, sin borrado | Aceptada |
| [0007](0007-concurrencia-optimista-e-idempotencia.md) | Concurrencia optimista (`ETag`/`If-Match`) e idempotencia (`Idempotency-Key`) | Aceptada |
| [0008](0008-paginacion-por-cursor.md) | Paginación por cursor (keyset) | Aceptada |
| [0009](0009-outbox-transaccional-y-rabbitmq.md) | Eventos con outbox transaccional y RabbitMQ | Aceptada |
| [0010](0010-observabilidad-con-opentelemetry.md) | Observabilidad con OpenTelemetry y OTLP | Aceptada |
| [0011](0011-autenticacion-jwt.md) | JWT emitido por la API para la prueba; proveedor de identidad en producción | Aceptada |
| [0012](0012-contenedores-y-pipeline.md) | Imágenes *chiseled*, Azure DevOps y GHCR | Aceptada |
| [0013](0013-gitops-con-argo-cd.md) | Despliegue GitOps con Argo CD en un repositorio separado | Aceptada |

## Plantilla

```markdown
# NNNN. Título en forma de decisión

- **Estado**: Propuesta | Aceptada | Reemplazada por NNNN
- **Fecha**: AAAA-MM-DD

## Contexto
Qué problema hay y qué restricciones importan.

## Decisión
Qué se hace, en una o dos frases, y cómo.

## Alternativas descartadas
Cada una con el motivo.

## Consecuencias
Lo que se gana, lo que se paga y lo que habría que revisar si cambia el contexto.
```

Una decisión aceptada no se edita: si cambia, se escribe un ADR nuevo que la reemplaza y el anterior pasa a estado *Reemplazada*.
