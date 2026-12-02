# 0007. Concurrencia optimista (`ETag`/`If-Match`) e idempotencia (`Idempotency-Key`)

- **Estado**: Aceptada
- **Fecha**: 2026-12-01

## Contexto

Hay dos riesgos de datos incorrectos que no dependen de las reglas de negocio:

1. Dos operadores abren la misma autorización y ambos guardan. El segundo pisa al primero sin saberlo (*lost update*).
2. Un cliente reintenta un `POST` porque se cortó la conexión, o el usuario hace doble clic, y se crean dos autorizaciones iguales.

## Decisión

**Concurrencia optimista**:

- Cada autorización tiene una columna `rowversion`, que se expone como `ETag` en `GET`.
- `PUT` y `PATCH` exigen `If-Match`:
  - Sin el encabezado responden `428`.
  - Si la versión ya no es la actual, `412` (`CONCURRENCY_CONFLICT`), y el cliente debe releer.
- `GET` con `If-None-Match` responde `304` si nada cambió.

**Idempotencia del `POST`**:

- El cliente puede enviar `Idempotency-Key`, que se guarda con un **índice único**.
- Un reintento con la misma clave y los mismos datos devuelve la autorización ya creada (`200`, no `201`).
- Con datos distintos responde `422` (`IDEMPOTENCY_KEY_REUSED`).
- Si dos solicitudes iguales llegan a la vez, la base rechaza la segunda por el índice, y el *handler* responde con el resultado de la primera.
- Para decidir si los datos son los mismos se comparan solo los datos enviados por el cliente, no los montos calculados.

## Alternativas descartadas

- **Bloqueo pesimista** (marcar como "en edición"): requiere liberar bloqueos de sesiones abandonadas y no funciona bien entre réplicas ni en HTTP sin estado.
- **"El último gana"**: es el comportamiento por defecto y es justamente el *lost update*.
- **Idempotencia en memoria o en caché**: se pierde al reiniciar, no se comparte entre réplicas y tiene carreras. El índice único es atómico.

## Consecuencias

- Ningún cambio se pierde en silencio; el conflicto llega al usuario, que es quien puede resolverlo.
- Los reintentos automáticos (del cliente o de `EnableRetryOnFailure` de EF Core) son seguros.
- Los clientes deben leer el `ETag` antes de modificar. Los ejemplos del archivo `.http` y de Scalar lo muestran.
