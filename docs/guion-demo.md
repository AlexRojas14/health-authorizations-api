# Guion de la demostración

Recorrido de unos 20 minutos, seguido de las preguntas y los cambios en vivo. Cada bloque dice qué mostrar y qué decisión explica ([ADR](adr/README.md)).

## Antes de empezar (5 minutos antes)

```powershell
docker compose --profile app up -d --build --wait     # API, migraciones, consumidor, SQL Server, RabbitMQ, dashboard
./scripts/demo.ps1                                    # verificación rápida: debe terminar en verde
```

Pestañas abiertas:

- Scalar: http://localhost:8080/scalar
- Aspire Dashboard: http://localhost:18888
- Consola de RabbitMQ: http://localhost:15672
- El repositorio en GitHub, con el README y la carpeta `docs/`
- El repositorio GitOps

## 1. El problema y la solución (2 min)

- **Problema**: registrar autorizaciones de servicios de salud y repartir cada monto entre la ARS (70 %) y el afiliado (30 %).
- **Diagramas**: mostrar en [arquitectura](arquitectura.md) el de contexto y el de capas.
- **Mensaje**: "Las reglas viven en el dominio y se prueban sin base de datos. Lo demás es infraestructura intercambiable." ([0001](adr/0001-arquitectura-limpia-y-cqrs.md))

## 2. Recorrido funcional (6 min)

```powershell
./scripts/demo.ps1 -Pause -ShowEvents
```

El script se detiene en cada sección. Comentar en cada una:

| Sección | Qué señalar | ADR |
|---|---|---|
| 1. Seguridad | 401 sin token, 403 por rol. Tres roles acumulativos | [0011](adr/0011-autenticacion-jwt.md) |
| 2. Registrar | El reparto: 1 800.50 → 1 260.35 + 540.15, sin centavos perdidos. Contratante e intermediario derivados del afiliado. El reintento con la misma `Idempotency-Key` no duplica | [0003](adr/0003-dominio-rico-y-politica-de-distribucion.md), [0004](adr/0004-snapshot-de-contratante-e-intermediario.md), [0007](adr/0007-concurrencia-optimista-e-idempotencia.md) |
| 3. Reglas | 400 con detalle por campo y 422 con `code` estable. Mensajes en español para el usuario; códigos en inglés para los sistemas | — |
| 4. Consultar | `ETag` y `304` | [0007](adr/0007-concurrencia-optimista-e-idempotencia.md) |
| 5. Modificar | `428` sin versión y `412` para el que llega tarde: ningún cambio se pierde en silencio | [0007](adr/0007-concurrencia-optimista-e-idempotencia.md) |
| 6. Inactivar | Solo Supervisor, motivo obligatorio, no hay `DELETE` | [0006](adr/0006-inactivacion-logica.md) |
| 7. Listar | Cursor opaco y costo constante con 200 000 filas ([línea base](performance-baseline.md)) | [0008](adr/0008-paginacion-por-cursor.md) |
| 8. Eventos | Los tres eventos llegan al consumidor con el mismo correlation id | [0009](adr/0009-outbox-transaccional-y-rabbitmq.md) |

Si prefieren verlo a mano, en Scalar se hace lo mismo: *Authentication* → token de `supervisor` → `POST /authorizations`.

## 3. Lo que no se ve (5 min)

- **Traza de punta a punta**: en el Aspire Dashboard, *Traces*, filtrar por el correlation id que imprimió el script. Una sola traza muestra HTTP → SQL → outbox → RabbitMQ → consumidor ([0010](adr/0010-observabilidad-con-opentelemetry.md)).
- **Resiliencia del outbox**: `docker compose stop rabbitmq`, registrar una autorización (la API responde `201`), `docker compose start rabbitmq` y el evento llega solo. En *Metrics*, `outbox.publish_lag` muestra la demora.
- **Logs estructurados**: en *Structured logs*, una línea por solicitud con usuario, duración y correlation id, sin la query string.

## 4. Calidad y entrega (5 min)

- **Pruebas**: `./scripts/quality/test-coverage.ps1` (tarda unos minutos: levanta SQL Server y RabbitMQ con Testcontainers). Abrir `TestResults/coverage/report/index.html`: 96 % de líneas y 93 % de ramas.
- **Pruebas de arquitectura**: `tests/HealthAuthorizations.ArchitectureTests` impide que el dominio dependa de EF Core o que la API use infraestructura interna.
- **Pipeline**: `azure-pipelines.yml`, etapas Build → Images → Deploy ([0012](adr/0012-contenedores-y-pipeline.md)).
- **GitOps**: en el repositorio GitOps, la base y los overlays, las *sync waves*, el login SQL con permisos mínimos y las NetworkPolicies. Correr `./scripts/validate.ps1` ([0013](adr/0013-gitops-con-argo-cd.md)).

## Cambios que pueden pedir en vivo

Dónde se toca cada uno. En todos: prueba primero, `dotnet test`, y el cambio queda en un solo lugar.

| Pedido | Dónde | Notas |
|---|---|---|
| Cambiar el 70/30, o usar otro porcentaje para un tipo de servicio | Insertar una fila en `CostSharingPolicies` con su `ValidFrom` (o agregarla en `Persistence/Seed/SeedData.cs` con una migración) | Sin tocar código. Las autorizaciones existentes conservan sus montos. Prueba: `UnitTests/Domain/CostSharingTests.cs` |
| Nueva regla de negocio (por ejemplo, monto máximo por servicio) | `Domain/Authorizations/Authorization.cs` (`Validate` o `CreateDetail`) + código en `Domain/Common/ErrorCodes.cs` | Responde `422` automáticamente vía `ProblemDetailsExceptionHandler` |
| Nueva validación de formato | `Application/Authorizations/Common/AuthorizationInputValidator.cs` | Responde `400` con detalle por campo |
| Campo nuevo en la autorización | Entidad + `AuthorizationData`/`AuthorizationInput` + DTO + configuración EF + `dotnet ef migrations add` | Comando en el README, sección Base de datos |
| Nuevo estado (por ejemplo `Approved`) | `AuthorizationStatus` + tabla `AllowedTransitions` en `Authorization.cs` + `CK_Authorizations_Status` | El endpoint `PATCH /status` ya lo admite |
| Reactivar una autorización | Agregar `Inactive → Active` en `AllowedTransitions` y limpiar el motivo en `ChangeStatus` | El evento `status-changed.v1` ya lleva estado anterior y nuevo |
| Nuevo filtro en el listado | `ListAuthorizationsQuery` + `Where` en el handler + índice `(filtro, AuthorizationDate DESC, Id DESC)` | Mantiene el costo constante de la paginación |
| Nuevo endpoint | Carpeta en `Application/Authorizations/<CasoDeUso>` (comando, validador, handler) + acción en el controlador | Validación y logging llegan solos por los *behaviors* |
| Nuevo evento | Evento de dominio en `AuthorizationEvents.cs` + mapeo en `IntegrationEvents.cs` | El outbox lo publica sin más cambios |
| Cambiar un permiso | Políticas en `Api/Security/SecuritySetup.cs` (nombres en `SecurityOptions.cs`, clase `Policies`) | Pruebas por rol en `IntegrationTests/Api/SecurityApiTests.cs` |
| Más réplicas o recursos | Repositorio GitOps: `overlays/<ambiente>/kustomization.yaml` | Un commit; Argo CD lo aplica |

## Preguntas probables

- **¿Por qué no MassTransit?** Licencia comercial desde v9, y para tres eventos el outbox propio es corto, explícito y está probado con RabbitMQ real ([0009](adr/0009-outbox-transaccional-y-rabbitmq.md)).
- **¿Qué pasa si se cae RabbitMQ? ¿Y SQL Server?**
  - Si cae RabbitMQ, la API sigue y los eventos esperan en el outbox.
  - Si cae SQL Server, `/health/ready` devuelve `503` y el balanceador deja de enviar tráfico.
  - `/health/live` no depende de SQL Server, para evitar reinicios en cadena.
- **¿Cómo escala?**
  - La API no guarda estado: HPA de 3 a 10 réplicas en prod.
  - El outbox reparte lotes entre réplicas con `READPAST`.
  - La paginación por cursor mantiene el costo constante.
  - El siguiente paso sería una réplica de lectura para los listados.
- **¿Por qué la secuencia y no `IDENTITY`?** Para tener el id antes de guardar y poner número y evento en la misma transacción ([0005](adr/0005-identificador-por-secuencia.md)).
- **¿Cómo se despliega sin downtime una migración que cambia una columna?** En dos versiones (*expand/contract*): primero se agrega la columna nueva y el código escribe en ambas, después se migra y se quita la vieja.
- **¿Qué falta para producción?**
  - Proveedor de identidad real.
  - Limpieza periódica del outbox.
  - Alertas sobre `outbox.publish_lag` y la tasa de errores 5xx.
  - Pruebas de carga.
  - Configurar SonarCloud con la organización del equipo.
