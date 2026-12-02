# Health Authorizations API

API REST en .NET 10 para registrar, consultar, modificar e inactivar autorizaciones de servicios de salud, con distribución de montos entre la ARS (70 %) y el afiliado (30 %).

**Lo principal:**

- **Dominio**: reglas en un agregado probado sin base de datos. Política de distribución configurable con vigencia, sin centavos perdidos.
- **Consistencia**: concurrencia optimista (`ETag`/`If-Match`), idempotencia en el registro y una sola transacción por operación.
- **Eventos**: RabbitMQ con outbox transaccional. Ningún evento se pierde, aunque el broker esté caído.
- **Seguridad**: JWT con tres roles y límites de solicitudes.
- **Observabilidad**: OpenTelemetry con una sola traza de la solicitud al consumidor.
- **Entrega**: 96 % de cobertura con SQL Server y RabbitMQ reales (Testcontainers). Pipeline en Azure DevOps con escaneo de vulnerabilidades y SBOM. Despliegue GitOps con Argo CD.

## Inicio rápido

Con Docker y el SDK de .NET. Sin el SDK, omita `set-dev-secrets.ps1` y escriba en `.env` un `JWT_SIGNING_KEY` de 32 caracteres o más:

```powershell
Copy-Item .env.example .env                           # ajustar contraseñas
./scripts/set-dev-secrets.ps1                         # genera la clave JWT en .env
docker compose --profile app up -d --build --wait
./scripts/demo.ps1                                    # recorre los escenarios principales y verifica cada respuesta
```

Después se puede probar en http://localhost:8080/scalar con el usuario `supervisor` y la contraseña `Supervisor#2026`.

## Documentación

| Documento | Contenido |
|---|---|
| [Arquitectura](docs/arquitectura.md) | Diagramas de contexto, capas, secuencia, modelo de datos y despliegue |
| [Decisiones (ADR)](docs/adr/README.md) | 13 decisiones con sus alternativas y consecuencias |
| [Guion de la demostración](docs/guion-demo.md) | Recorrido, dónde tocar ante cambios típicos y preguntas probables |
| [Línea base de rendimiento](docs/performance-baseline.md) | Consultas con 200 000 autorizaciones |
| [Repositorio GitOps](https://github.com/AlexRojas14/health-authorizations-gitops) | Manifiestos de Kubernetes y aplicaciones de Argo CD |

## Requisitos

- .NET SDK 10 (fijado en `global.json`)
- Docker Desktop (backend WSL 2)

## Desarrollo local

```powershell
Copy-Item .env.example .env              # ajustar las contraseñas de SQL Server y RabbitMQ
docker compose up -d --wait              # SQL Server, RabbitMQ y Aspire Dashboard
dotnet tool restore                      # instala dotnet-ef (manifiesto local)
./scripts/set-dev-secrets.ps1            # guarda conexión, clave JWT y credenciales de RabbitMQ en user-secrets
dotnet run --project src/HealthAuthorizations.Api
```

En `Development` la API aplica las migraciones al arrancar (`Database:ApplyMigrationsOnStartup`), incluidos los catálogos iniciales.

| Servicio   | Puerto local |
|------------|--------------|
| API        | 5080         |
| SQL Server | 14333        |
| RabbitMQ   | 5672 (consola: 15672) |
| Aspire Dashboard | 18888 (OTLP: 4317) |

**Licencia de MediatR y AutoMapper** (edición Community, gratuita): sin clave ambas funcionan y solo registran una advertencia. Para configurarla:

```powershell
dotnet user-secrets set "LuckyPennySoftware:LicenseKey" "<clave>" --project src/HealthAuthorizations.Api
```

o con la variable de entorno `LUCKYPENNY_LICENSE_KEY`.

## Ejecutar todo con Docker

Levanta la API, las migraciones, el consumidor de eventos y sus dependencias. No hace falta tener .NET instalado.

```powershell
Copy-Item .env.example .env              # ajustar contraseñas
./scripts/set-dev-secrets.ps1            # genera JWT_SIGNING_KEY en .env (o escríbala a mano: 32+ caracteres)
docker compose --profile app up -d --build --wait
```

| Servicio | URL |
|---|---|
| API y documentación (Scalar) | http://localhost:8080/scalar |
| Aspire Dashboard | http://localhost:18888 |
| Consola de RabbitMQ | http://localhost:15672 |

Orden de arranque: SQL Server sano → `migrations` aplica las migraciones y termina → arranca la API. Si las migraciones fallan, la API no arranca con un esquema desactualizado. Los usuarios de demostración son los mismos de la sección [Seguridad](#seguridad).

**Imágenes** (un solo `Dockerfile` con tres destinos: `api`, `migrations`, `consumer`):

- Compilación en varias etapas: la imagen final no lleva SDK, código fuente ni herramientas. La restauración de paquetes va en su propia capa y solo se repite si cambia un `.csproj`.
- Base Ubuntu *chiseled*: sin shell, sin gestor de paquetes y con un usuario sin privilegios (uid 1654). La variante `extra` incluye ICU, necesario para SqlClient y los mensajes en español.
- Versiones fijadas (`sdk:10.0.404`, `aspnet:10.0.15`), para que una compilación de hoy y una de dentro de un mes produzcan lo mismo.
- Las migraciones son un *bundle* de EF Core: un ejecutable que las aplica sin SDK. Pensado para un Job de Kubernetes antes del despliegue.
- En compose cada contenedor es de solo lectura, sin capacidades de Linux (`cap_drop: ALL`), sin escalada de privilegios y con límites de memoria.

**Configuración y secretos**: el entorno `Docker` (`appsettings.Docker.json`) solo apunta a los servicios de la red de compose y define los usuarios de demostración. Las contraseñas y la clave JWT salen del `.env`, que no se versiona, y llegan como variables de entorno; no quedan dentro de ninguna imagen. En local la API usa `sa` para simplificar; en Kubernetes usa un login propio con permisos mínimos ([repositorio GitOps](https://github.com/AlexRojas14/health-authorizations-gitops)).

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

### Seguridad

Todos los endpoints requieren un JWT, salvo la documentación y `POST /api/v1/auth/token`. Para obtenerlo:

```http
POST /api/v1/auth/token
{ "userName": "supervisor", "password": "Supervisor#2026" }
```

Se envía como `Authorization: Bearer <token>`. En Scalar, pegue el token en **Authentication**.

| Usuario demo | Contraseña | Rol | Puede |
|---|---|---|---|
| `reader` | `Reader#2026` | Consulta (`Reader`) | Consultar autorizaciones y catálogos |
| `operator` | `Operator#2026` | Operador (`Operator`) | Además registrar y modificar |
| `supervisor` | `Supervisor#2026` | Supervisor (`Supervisor`) | Además desactivar |

- Los usuarios demo existen solo en `Development` y `Docker` (`appsettings.Development.json`, `appsettings.Docker.json`) y sus contraseñas se guardan como hash PBKDF2 (ASP.NET Core Identity). En producción los usuarios vendrían de un proveedor de identidad (Entra ID, Keycloak) y la API solo validaría sus tokens.
- La clave de firma (`Jwt:SigningKey`) es un secreto: la genera `./scripts/set-dev-secrets.ps1` en user-secrets y nunca está en el repositorio. Sin ella la API no arranca.
- **Límite de solicitudes**: 5 solicitudes de token por minuto por IP, para frenar intentos de adivinar contraseñas, y 300 por minuto por usuario para el resto de la API. Al superarlo responde `429` con `Retry-After`. Los valores se cambian en la sección `RateLimiting` de la configuración.
- La auditoría (`createdBy`, `modifiedBy`) registra el usuario del token.

**Errores**: siempre `application/problem+json` (RFC 9457) con un `code` estable y el `traceId`.

| Código HTTP | Cuándo | `code` de ejemplo |
|---|---|---|
| 400 | Datos inválidos (detalle por campo en `errors`) o JSON mal formado | `VALIDATION_FAILED`, `BAD_REQUEST` |
| 404 | La autorización no existe | `NOT_FOUND` |
| 409 | Operación no permitida por el estado actual | `INACTIVE_AUTHORIZATION`, `INVALID_STATUS_TRANSITION` |
| 412 | La versión enviada en `If-Match` está desactualizada | `CONCURRENCY_CONFLICT` |
| 422 | Regla de negocio o referencia inexistente | `INACTIVE_AFFILIATE`, `SERVICE_NOT_ALLOWED`, `AFFILIATE_NOT_FOUND`, `IDEMPOTENCY_KEY_REUSED` |
| 428 | Falta `If-Match` al modificar | `PRECONDITION_REQUIRED` |
| 401 | Sin token, token inválido o credenciales incorrectas | `UNAUTHORIZED`, `INVALID_CREDENTIALS` |
| 403 | El rol no permite la operación | `FORBIDDEN` |
| 429 | Se superó el límite de solicitudes | `TOO_MANY_REQUESTS` |

### Confiabilidad y consistencia

| Riesgo | Cómo se resuelve |
|---|---|
| Datos inconsistentes ante errores | Cada operación se guarda con un único `SaveChanges` (transacción atómica); el agregado valida todo antes de modificarse; restricciones `CHECK` y claves foráneas en la base como última defensa |
| Dos usuarios modifican lo mismo | Concurrencia optimista con `rowversion`: `ETag` / `If-Match` → `412` al que llega tarde |
| Duplicados por reintentos o doble clic | `Idempotency-Key` con índice único en la base: aunque dos solicitudes iguales lleguen a la vez, solo una crea |
| Fallas transitorias de SQL Server | Reintentos automáticos de EF Core (`EnableRetryOnFailure`); la idempotencia evita duplicar si un reintento repite un guardado que sí llegó |
| Solicitudes colgadas | Tiempo máximo de 30 s por solicitud → `504` (`Reliability:RequestTimeoutSeconds`) |
| Reinicios y despliegues | Al recibir la señal de apagado, las solicitudes en curso tienen 30 s para terminar (`Reliability:ShutdownTimeoutSeconds`) |

**Health checks** (públicos y sin límite de solicitudes, pensados para Kubernetes):

- `GET /health/live`: el proceso responde. No consulta dependencias, para que una caída de SQL Server no provoque reinicios en cadena.
- `GET /health/ready`: SQL Server responde (`503` si no). Mientras falle, el balanceador deja de enviar tráfico a esa instancia.

**Correlation id**: cada respuesta incluye `X-Correlation-Id`. Si el cliente lo envía, se respeta (así varios servicios comparten el mismo id); si no, se genera. Aparece en los logs, en la traza y en los errores (`correlationId`), para seguir un caso de soporte de punta a punta.

### Eventos (RabbitMQ)

Cada cambio de una autorización publica un evento para que otros sistemas reaccionen (auditoría, notificaciones, facturación) sin acoplarse a esta API.

| Evento (routing key) | Cuándo |
|---|---|
| `authorization.created.v1` | Se registra una autorización |
| `authorization.updated.v1` | Se modifican sus datos o servicios |
| `authorization.status-changed.v1` | Se inactiva o reactiva |

Se publican en el exchange `health-authorizations.events` (tipo `topic`, durable), con mensajes persistentes en JSON. El sobre (`id`, `type`, `version`, `occurredAt`, `source`, `correlationId`, `data`) es estable. Un cambio incompatible publicaría una versión nueva (`.v2`) junto a la anterior, sin romper a quien ya consume la v1.

**Outbox transaccional.** El evento no se envía dentro de la solicitud. Se guarda en la tabla `OutboxMessages` en la misma transacción que el cambio, y un proceso en segundo plano lo publica:

- Si el cambio falla, tampoco queda el evento. Si RabbitMQ está caído, el evento espera en la tabla y se envía cuando vuelve. Nunca se pierde ni se publica algo que no ocurrió.
- El proceso confirma con RabbitMQ (*publisher confirms*) antes de marcar el mensaje como enviado. Ante un error reintenta con espera exponencial (2, 4, 8… hasta 300 s) y guarda el último error en la fila.
- Varias réplicas pueden publicar a la vez: cada una toma un lote con `UPDLOCK, READPAST` y una reserva de 1 minuto, así no envían el mismo mensaje dos veces. Si una réplica muere, su reserva vence y otra retoma esos mensajes.
- La entrega es **al menos una vez**: si el proceso se cae justo después de publicar, el mensaje se reenvía. Por eso cada mensaje lleva un `MessageId` único y los consumidores ignoran los repetidos.
- RabbitMQ no forma parte de `/health/ready`: mientras no está, la API sigue atendiendo y los eventos se acumulan en el outbox.

**Consumidor de ejemplo** (`samples/HealthAuthorizations.EventsConsumer`). Crea su propia cola `health-authorizations.audit` enlazada a `authorization.*.v1`. Confirma cada mensaje manualmente, descarta duplicados por `MessageId` y envía a la cola `health-authorizations.audit.dlq` los mensajes que no puede procesar.

```powershell
dotnet run --project samples/HealthAuthorizations.EventsConsumer
```

La publicación se activa con `Messaging:Enabled` (activa en `Development`). La consola de RabbitMQ está en http://localhost:15672, con el usuario y la contraseña del `.env`.

### Observabilidad

Logs, trazas y métricas con OpenTelemetry. Se exportan por OTLP, así que el mismo código funciona con el Aspire Dashboard en local y con Azure Monitor, Grafana o Jaeger en un clúster; solo cambia la configuración.

- **Logs estructurados (Serilog).** En consola salen en JSON fuera de `Development`, listos para cualquier recolector, y en texto legible en `Development`. Cada entrada lleva `CorrelationId`, `TraceId` y `SpanId`. Cada solicitud deja una sola línea de resumen: método, ruta, estado, duración, usuario y correlation id. La query string no se registra porque puede llevar datos personales (por ejemplo, búsquedas de afiliados). Los health checks solo se registran cuando fallan.
- **Trazas distribuidas.** Una sola traza une la solicitud HTTP, sus consultas SQL, la publicación desde el outbox, el envío a RabbitMQ y el procesamiento en el consumidor. El outbox guarda el contexto W3C (`traceparent`) de la solicitud y el mensaje lo lleva en sus headers. Las consultas SQL se registran sin los valores de sus parámetros. Se excluyen las sondas `/health` y la consulta periódica del outbox, que llenarían el panel de trazas vacías.
- **Métricas.** Incluye las de ASP.NET Core, Kestrel, EF Core, SqlClient, HttpClient y runtime, más las del negocio:

| Métrica | Qué mide |
|---|---|
| `health_authorizations.events.recorded` | Eventos registrados por tipo, contados solo si la transacción se confirmó |
| `health_authorizations.outbox.published` | Mensajes confirmados por RabbitMQ |
| `health_authorizations.outbox.publish_failures` | Intentos fallidos, que se reintentan |
| `health_authorizations.outbox.publish_lag` | Segundos desde el cambio hasta que el evento quedó publicado |

**Aspire Dashboard**: http://localhost:18888, con `docker compose up -d`. En `Development` la API y el consumidor ya envían a `http://localhost:4317` (`Observability:OtlpEndpoint`). En otro entorno basta la variable estándar `OTEL_EXPORTER_OTLP_ENDPOINT`. Sin endpoint configurado no se exporta nada. El dashboard local no pide login y solo escucha en `127.0.0.1`.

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

Las pruebas de integración levantan su propio SQL Server y RabbitMQ con Testcontainers (requiere Docker). Con poca RAM conviene detener antes el SQL Server de desarrollo: `docker compose stop`.

## Calidad y seguridad

Los mismos scripts corren en local y en el pipeline, así que un error se ve antes de subir el cambio.

| Control | Cómo | Falla si |
|---|---|---|
| Análisis estático | SonarAnalyzer.CSharp (mismas reglas que SonarCloud) y analizadores .NET en cada compilación, con `TreatWarningsAsErrors` | Hay cualquier advertencia |
| Arquitectura | NetArchTest: dependencias entre capas, implementaciones no públicas, sin setters públicos en el dominio | Se rompe una regla |
| Cobertura | `./scripts/quality/test-coverage.ps1`: todas las pruebas con cobertura y reporte HTML en `TestResults/coverage/report` | Líneas o ramas por debajo del 80 % |
| Paquetes vulnerables | NuGetAudit en cada restauración, incluidos los transitivos | Hay una vulnerabilidad moderada o mayor |
| Imágenes y Dockerfile | `./scripts/quality/scan-vulnerabilities.ps1`: Trivy sobre las 3 imágenes y la configuración de Docker | Hay un hallazgo HIGH o CRITICAL que tiene corrección |
| SonarCloud | `./scripts/quality/sonar.ps1`: panel, historial, duplicación, *security hotspots* y quality gate | No pasa el quality gate |
| Actualizaciones | Dependabot (`.github/dependabot.yml`): PR semanales de NuGet e imágenes, agrupados por familia | — |

**Cobertura actual: 96 % de líneas y 93 % de ramas** (223 pruebas). Se mide solo el código de producción: dominio, aplicación, infraestructura y API. Quedan fuera las migraciones generadas, el código de los generadores y el consumidor de ejemplo (configuración en `codecoverage.settings.xml`). Las pruebas que dependen del tiempo usan un reloj controlado (`TimeProvider`), así que no fallan por la velocidad de la máquina.

```powershell
./scripts/quality/test-coverage.ps1                   # pruebas + cobertura (mínimo 80 %)
./scripts/quality/scan-vulnerabilities.ps1            # NuGet + Trivy (requiere las imágenes: docker compose --profile app build)
$env:SONAR_TOKEN = '<token>'; ./scripts/quality/sonar.ps1 -Organization <org> -ProjectKey <clave>
```

## Pipeline (Azure DevOps)

[`azure-pipelines.yml`](azure-pipelines.yml) corre en cada pull request y en cada cambio a `main`. Cada paso llama a los mismos scripts que se usan en local, así que cualquier falla se puede reproducir en una máquina de desarrollo.

```
Build ──┬─ Test          compilación (analizadores + NuGetAudit), pruebas, cobertura ≥ 80 %
        ├─ Sonar         SonarCloud y quality gate (opcional)
        └─ Dependencies  paquetes NuGet vulnerables y configuración de Docker (Trivy)
Images ─── api │ migrations │ consumer  (en paralelo)
           construir → escanear con Trivy + SBOM → publicar en GHCR (solo main)
Deploy ─── commit de la nueva etiqueta en el repositorio GitOps, overlay dev (solo main, opcional)
```

- **Pull request**: se construyen y escanean las imágenes, pero no se publican. Una vulnerabilidad corregible HIGH/CRITICAL detiene el pipeline antes de publicar.
- **main**: las imágenes se publican en `ghcr.io/alexrojas14/<imagen>` con etiquetas inmutables (commit corto y número de build) y `latest`. El despliegue siempre usa una etiqueta inmutable, nunca `latest`.
- **Trazabilidad**: cada imagen lleva etiquetas OCI (repositorio, commit, versión, fecha) y su **SBOM** CycloneDX queda como artefacto del build. Ante una vulnerabilidad nueva se puede saber qué versiones la contienen sin volver a escanear.
- **Resultados**: pruebas, cobertura y reporte HTML se publican en la pestaña del build.

**Configuración (una sola vez):**

1. En Azure DevOps: *Pipelines → New pipeline → GitHub* → este repositorio → *Existing YAML file* → `/azure-pipelines.yml`.
2. *Project settings → Service connections → Docker Registry → Others*:
   - registro `https://ghcr.io`
   - usuario de GitHub
   - contraseña: un *Personal Access Token* (classic) con el permiso `write:packages`
   - nombre de la conexión: **`ghcr`**
3. Opcional, SonarCloud: variables del pipeline `SONAR_ENABLED=true`, `SONAR_ORGANIZATION`, `SONAR_PROJECT_KEY` y `SONAR_TOKEN`, esta última marcada como **secreta**. Sin `SONAR_ENABLED`, ese job no corre.
4. Opcional, despliegue continuo: variables `GITOPS_ENABLED=true` y `GITOPS_TOKEN` (**secreta**), que es un *fine-grained token* de GitHub con *Contents: read and write* solo sobre el repositorio GitOps.

Los paquetes de GHCR nacen privados. Kubernetes los descarga con un *pull secret*, o se pueden hacer públicos desde la configuración del paquete en GitHub.

## Despliegue (Kubernetes + GitOps)

Los manifiestos viven en un repositorio aparte, [`health-authorizations-gitops`](https://github.com/AlexRojas14/health-authorizations-gitops). Ese repositorio describe el estado deseado del clúster y **Argo CD** lo aplica: nadie ejecuta `kubectl apply` contra los ambientes, y el pipeline no tiene credenciales del clúster.

```
push a main ─► pipeline: pruebas → imágenes en GHCR → commit "newTag: <sha>" en overlays/dev
                                                              │
                                     Argo CD detecta el commit ┘─► sincroniza dev
promoción a prod: pull request revisado que copia las etiquetas a overlays/prod ─► Sync manual
```

- **Kustomize**: una base común y un overlay por ambiente. Dev usa SQL Server, RabbitMQ y Aspire Dashboard dentro del clúster; prod usa servicios administrados y TLS.
- **Orden del despliegue** (*sync waves* de Argo CD): namespace → ServiceAccount, NetworkPolicies y secretos → job de migraciones (*hook*) → API y consumidor. Si las migraciones fallan, la versión nueva de la API no se despliega.
- **Sin downtime**: *rolling update* con `maxUnavailable: 0`, *readiness probe* en `/health/ready`, `preStop` y apagado ordenado; HPA y PodDisruptionBudget.
- **Seguridad**: Pod Security `restricted`, contenedores sin root con sistema de archivos de solo lectura, NetworkPolicies con denegación por defecto, y un login SQL con permisos mínimos para la API (las migraciones usan otro). En prod, los secretos vienen de Azure Key Vault mediante External Secrets.

Los detalles, la validación sin clúster (`scripts/validate.ps1`) y cómo levantarlo en un clúster local están en el README de ese repositorio.

## Estructura

```
src/
  HealthAuthorizations.Domain          Entidades, reglas de negocio y eventos de dominio
  HealthAuthorizations.Application     Casos de uso (CQRS con MediatR), validaciones y DTOs
  HealthAuthorizations.Infrastructure  EF Core, mensajería y seguridad
  HealthAuthorizations.Api             Controladores, middleware y documentación OpenAPI
samples/
  HealthAuthorizations.EventsConsumer  Consumidor de ejemplo de los eventos
tests/
  HealthAuthorizations.UnitTests          Dominio y casos de uso, sin dependencias externas
  HealthAuthorizations.IntegrationTests   API, persistencia y mensajería con SQL Server y RabbitMQ reales
  HealthAuthorizations.ArchitectureTests  Reglas de dependencias entre capas
scripts/
  demo.ps1                             Recorrido de la API para la demostración (y prueba de humo)
  set-dev-secrets.ps1                  Secretos locales (user-secrets y .env)
  database/                            Script SQL idempotente y carga masiva
  quality/                             Cobertura, Sonar y escaneo de vulnerabilidades
docs/
  arquitectura.md, adr/, guion-demo.md, performance-baseline.md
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
