# 0009. Eventos con outbox transaccional y RabbitMQ

- **Estado**: Aceptada
- **Fecha**: 2026-12-02

## Contexto

Otros sistemas (auditoría, notificaciones al afiliado, facturación a prestadores) necesitan enterarse de cada autorización creada, modificada o inactivada, sin que esta API los llame ni dependa de que estén disponibles. Guardar en SQL Server y publicar en un broker son dos sistemas distintos, sin una transacción común.

## Decisión

- El agregado levanta eventos de dominio. Un `SaveChangesInterceptor` los convierte en **eventos de integración versionados** (`authorization.created.v1`, etc.) y los inserta en la tabla `OutboxMessages` **en la misma transacción** que el cambio.
- Un `BackgroundService` publica lo pendiente en RabbitMQ:
  - Exchange `topic` durable, mensajes persistentes y *publisher confirms*. Marca el mensaje como enviado solo después de la confirmación.
  - Reintentos con espera exponencial (2, 4, 8… hasta 300 s).
  - Varias réplicas toman lotes distintos con `UPDLOCK, READPAST` y una reserva de un minuto.
- Entrega **al menos una vez**. Cada mensaje lleva un `MessageId` y los consumidores descartan duplicados. El README describe cómo debe consumir otro sistema (cola propia, *ack* manual, DLQ).
- El outbox guarda el `traceparent`, así un consumidor puede continuar la misma traza ([0010](0010-observabilidad-con-opentelemetry.md)).

## Alternativas descartadas

- **Publicar después de `SaveChanges`**: si el proceso se cae entre ambos pasos, el evento se pierde. Publicar antes puede anunciar algo que después falla al guardar.
- **Transacción distribuida (2PC)**: RabbitMQ no la soporta y acopla la disponibilidad de la API a la del broker.
- **MassTransit o NServiceBus**: traen su propio outbox, pero MassTransit pasó a licencia comercial en v9 y ambos agregan mucha superficie para tres eventos. El outbox propio, con su publicador, son unas 600 líneas probadas con SQL Server y RabbitMQ reales (Testcontainers).
- **CDC de SQL Server o Debezium**: no requiere código, pero publica filas, no eventos de negocio, y agrega infraestructura (Kafka Connect).

## Consecuencias

- Nunca se pierde un evento ni se publica uno de un cambio que no ocurrió.
- Si RabbitMQ cae, la API sigue atendiendo: los eventos esperan y salen cuando vuelve. `outbox.publish_lag` mide cuánto tardan.
- Los consumidores deben ser idempotentes, que es la regla general con cualquier broker.
- La tabla crece. Una mejora pendiente es un job que borre los mensajes publicados con más de N días.
- El orden se respeta por autorización mientras hay una sola réplica publicando; con varias, el consumidor usa `occurredAt` si el orden le importa.
