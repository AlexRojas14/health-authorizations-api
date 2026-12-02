# Arquitectura

Diagramas en Mermaid; GitHub los muestra como imágenes. Las razones detrás de cada decisión están en los [ADR](adr/README.md).

## Contexto

Quién usa la API y con qué sistemas se relaciona.

```mermaid
flowchart LR
    operador([Operador / Supervisor<br/>de la ARS]) -->|HTTPS + JWT| api
    sistemas([Portal de prestadores,<br/>otros sistemas]) -->|HTTPS + JWT| api

    subgraph limite[Health Authorizations]
        api[API REST<br/>.NET 10]
        db[(SQL Server<br/>autorizaciones, catálogos,<br/>outbox)]
        api --> db
    end

    api -->|eventos *.v1| mq{{RabbitMQ<br/>exchange topic}}
    mq --> auditoria[Auditoría]
    mq --> notificaciones[Notificaciones]
    mq --> facturacion[Facturación]
    api -.->|OTLP: logs, trazas, métricas| otel[(Plataforma de<br/>observabilidad)]
    idp[Proveedor de identidad<br/>en producción] -.->|emite tokens| operador
```

## Capas

Las dependencias apuntan hacia el dominio. Las pruebas de arquitectura fallan si alguien rompe esa dirección ([ADR 0001](adr/0001-arquitectura-limpia-y-cqrs.md)).

```mermaid
flowchart TB
    subgraph Api[HealthAuthorizations.Api]
        controllers[Controladores MVC]
        middleware[Correlation id, rate limiting,<br/>timeouts, ProblemDetails]
        security[JWT y políticas por rol]
    end
    subgraph Application[HealthAuthorizations.Application]
        usecases[Casos de uso<br/>Create · Update · ChangeStatus · Get · List]
        behaviors[Comportamientos MediatR<br/>validación · logging]
        contracts[Interfaces<br/>IApplicationDbContext, ICurrentUser...]
    end
    subgraph Domain[HealthAuthorizations.Domain]
        aggregate[Authorization<br/>agregado y reglas]
        policy[CostSharingPolicy<br/>reparto ARS / afiliado]
        vo[Money · Percentage]
    end
    subgraph Infrastructure[HealthAuthorizations.Infrastructure]
        ef[EF Core + SQL Server<br/>interceptores de auditoría y outbox]
        outbox[OutboxProcessor<br/>publicador RabbitMQ]
        telemetry[Telemetría]
    end

    Api --> Application
    Api --> Infrastructure
    Application --> Domain
    Infrastructure --> Application
    Infrastructure --> Domain
```

## Registrar una autorización

Desde la solicitud hasta el consumidor del evento. La API responde sin esperar a RabbitMQ; el evento sale después, desde el outbox ([ADR 0009](adr/0009-outbox-transaccional-y-rabbitmq.md)).

```mermaid
sequenceDiagram
    autonumber
    actor C as Cliente
    participant A as API (controlador)
    participant H as CreateAuthorization<br/>(handler)
    participant D as Authorization<br/>(dominio)
    participant DB as SQL Server
    participant O as OutboxProcessor
    participant R as RabbitMQ
    participant K as Consumidor

    C->>A: POST /api/v1/authorizations<br/>Bearer + Idempotency-Key
    A->>H: CreateAuthorizationCommand
    Note over H: ValidationBehavior: formato y rangos
    H->>DB: ¿existe la Idempotency-Key?
    alt ya existe con los mismos datos
        H-->>A: autorización existente
        A-->>C: 200 OK (no duplica)
    else nueva
        H->>DB: afiliado + contratante + intermediario,<br/>prestador + servicios permitidos, políticas vigentes
        H->>DB: NEXT VALUE FOR AuthorizationIds
        H->>D: Create(id, datos, políticas)
        Note over D: reglas: afiliado y prestador activos,<br/>servicio permitido, montos > 0,<br/>reparto 70/30 sin perder centavos
        D-->>H: agregado + AuthorizationCreated
        H->>DB: una transacción:<br/>Authorizations + AuthorizationDetails + OutboxMessages
        H-->>A: autorización creada
        A-->>C: 201 Created + Location + ETag
    end

    loop cada 2 s
        O->>DB: reservar lote (UPDLOCK, READPAST)
        O->>R: publicar authorization.created.v1
        R-->>O: confirmación (publisher confirm)
        O->>DB: marcar como publicado
    end
    R->>K: entrega (al menos una vez)
    K->>K: descarta si el MessageId ya se procesó
    K-->>R: ack
```

## Modificar con concurrencia optimista

([ADR 0007](adr/0007-concurrencia-optimista-e-idempotencia.md))

```mermaid
sequenceDiagram
    actor U1 as Operador 1
    actor U2 as Operador 2
    participant A as API
    U1->>A: GET /authorizations/42
    A-->>U1: 200 + ETag "v1"
    U2->>A: GET /authorizations/42
    A-->>U2: 200 + ETag "v1"
    U1->>A: PUT /authorizations/42<br/>If-Match "v1"
    A-->>U1: 200 + ETag "v2"
    U2->>A: PUT /authorizations/42<br/>If-Match "v1"
    A-->>U2: 412 CONCURRENCY_CONFLICT
    Note over U2: relee la versión "v2"<br/>y decide qué conservar
```

## Modelo de datos

```mermaid
erDiagram
    Intermediaries ||--o{ Policyholders : "intermedia"
    Policyholders ||--o{ Affiliates : "contrata"
    ProviderTypes ||--o{ Providers : "clasifica"
    ProviderTypes }o--o{ ServiceTypes : "puede autorizar"
    Affiliates ||--o{ Authorizations : "recibe"
    Providers ||--o{ Authorizations : "presta"
    Policyholders ||--o{ Authorizations : "snapshot"
    Intermediaries |o--o{ Authorizations : "snapshot"
    Authorizations ||--|{ AuthorizationDetails : "contiene 1..50"
    ServiceTypes ||--o{ AuthorizationDetails : "tipo"
    ServiceTypes |o--o{ CostSharingPolicies : "política específica"

    Authorizations {
        bigint Id PK "secuencia AuthorizationIds"
        varchar Number UK "AUT-2026-00000001"
        int AffiliateId FK
        int ProviderId FK
        int PolicyholderId FK
        int IntermediaryId FK "nullable"
        date AuthorizationDate
        tinyint Status "1 Active, 2 Inactive"
        nvarchar DeactivationReason
        decimal TotalClaimedAmount
        decimal TotalInsurerAmount
        decimal TotalAffiliateAmount
        varchar IdempotencyKey UK "nullable"
        rowversion RowVersion "ETag"
    }
    AuthorizationDetails {
        bigint Id PK
        bigint AuthorizationId FK
        int ServiceTypeId FK
        nvarchar Description
        decimal ClaimedAmount
        decimal InsurerPercentage
        decimal InsurerAmount
        decimal AffiliateAmount
    }
    CostSharingPolicies {
        int Id PK
        int ServiceTypeId FK "null = general"
        decimal InsurerPercentage "70.00"
        date ValidFrom
        date ValidTo "nullable"
    }
    OutboxMessages {
        uniqueidentifier Id PK "MessageId"
        varchar RoutingKey "authorization.created.v1"
        nvarchar Payload "JSON"
        datetimeoffset OccurredAt
        datetimeoffset ProcessedAt
        int Attempts
        datetimeoffset LockedUntil "reserva"
        datetimeoffset NextAttemptAt
        varchar TraceParent
    }
```

`OutboxMessages` no tiene relaciones: se escribe en la misma transacción que la autorización y la lee solo el publicador.

## Despliegue

Repositorio [`health-authorizations-gitops`](https://github.com/AlexRojas14/health-authorizations-gitops) ([ADR 0013](adr/0013-gitops-con-argo-cd.md)).

```mermaid
flowchart LR
    dev([Desarrollador]) -->|pull request| repo[health-authorizations-api]
    repo --> pipeline

    subgraph pipeline[Azure DevOps]
        build[Build<br/>pruebas · cobertura · Sonar · NuGetAudit]
        images[Images<br/>build · Trivy · SBOM]
        deploy[Deploy<br/>commit de la etiqueta]
        build --> images --> deploy
    end

    images -->|push solo main| ghcr[(GHCR)]
    deploy -->|newTag: sha| gitops[health-authorizations-gitops<br/>overlays/dev]
    revisor([Revisor]) -->|PR de promoción| gitopsprod[overlays/prod]

    subgraph cluster[Kubernetes]
        argo[Argo CD]
        subgraph nsdev[health-authorizations-dev]
            mig1[Job migraciones<br/>hook Sync] --> api1[API ×1..2]
            cons1[Consumidor]
        end
        subgraph nsprod[health-authorizations-prod]
            mig2[Job migraciones] --> api2[API ×3..10]
            cons2[Consumidor]
        end
    end

    gitops -->|sync automático| argo
    gitopsprod -->|sync manual| argo
    argo --> nsdev
    argo --> nsprod
    ghcr -.->|pull| cluster
    kv[(Azure Key Vault)] -.->|External Secrets| nsprod
```
