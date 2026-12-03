# 0010. Observabilidad con OpenTelemetry y OTLP

- **Estado**: Aceptada
- **Fecha**: 2026-12-02

## Contexto

Ante un reclamo ("mi autorización no llegó a facturación") hay que seguir el caso desde la solicitud HTTP hasta el consumidor del evento, pasando por SQL Server y el outbox. La plataforma de monitoreo de cada empresa es distinta: Azure Monitor, Grafana, Datadog.

## Decisión

- **OpenTelemetry** para trazas y métricas, exportadas por **OTLP**: el estándar que aceptan todas esas plataformas.
- **Serilog** para logs estructurados, en JSON fuera de `Development`. Cada línea lleva `TraceId`, `SpanId` y `CorrelationId`.
- **Una sola traza de punta a punta**: el outbox guarda el `traceparent` W3C de la solicitud, el publicador lo pone en los headers del mensaje y cualquier consumidor puede continuar la traza.
- **Métricas de negocio** en el medidor `HealthAuthorizations`: eventos registrados, publicados, fallidos y la demora del outbox.
- **Privacidad**: no se registran la query string (puede tener datos de afiliados) ni los parámetros SQL.
- **Ruido**: se excluyen de las trazas las sondas `/health` y la consulta periódica del outbox.
- **Local**: Aspire Dashboard en compose (un contenedor, sin login, solo en `127.0.0.1`).

## Alternativas descartadas

- **Application Insights SDK**: ata el código a Azure. Con OTLP, Azure Monitor se usa a través de su exportador o de un colector.
- **Prometheus + Grafana + Loki + Tempo en local**: cuatro contenedores más para una máquina con 8 GB de RAM. Aspire Dashboard muestra los tres tipos de señal en uno.

## Consecuencias

- Cambiar de plataforma es cambiar `OTEL_EXPORTER_OTLP_ENDPOINT`, sin tocar código. En Kubernetes prod apunta a un OpenTelemetry Collector.
- Sin endpoint configurado no se exporta nada, así que las pruebas y los entornos mínimos no dependen de un colector.
- Las métricas se exportan cada 60 s, el valor por defecto. En el dashboard tardan hasta un minuto en aparecer.
