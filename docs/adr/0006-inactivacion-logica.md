# 0006. Inactivación lógica con motivo, sin borrado

- **Estado**: Aceptada
- **Fecha**: 2026-12-01

## Contexto

El enunciado pide poder "inactivar" una autorización. En salud, una autorización emitida respalda pagos a prestadores y puede ser auditada años después, así que no puede desaparecer.

## Decisión

- `PATCH /api/v1/authorizations/{id}/status` con el estado nuevo y un **motivo obligatorio**. Solo el rol `Supervisor` puede hacerlo.
- El agregado define las transiciones permitidas (`Active → Inactive`) en una tabla. Una transición no permitida responde `409` (`INVALID_STATUS_TRANSITION`).
- Se guardan el motivo, la fecha y el usuario. Una autorización inactiva no se puede modificar (`409`, `INACTIVE_AUTHORIZATION`).
- No hay `DELETE`.

## Alternativas descartadas

- **`DELETE` con borrado lógico**: semánticamente engañoso, porque un `DELETE` exitoso promete que el recurso ya no existe, y no tiene dónde llevar el motivo.
- **`PUT` con el campo `status`**: mezcla un cambio de estado, que tiene su propia regla, su propio permiso y su propio evento, con la edición de datos.

## Consecuencias

- La historia completa queda en la base y en el evento `authorization.status-changed.v1`.
- Agregar estados (por ejemplo `Approved` o `Rejected`) es agregar entradas a la tabla de transiciones, sin otro endpoint.
- Los listados filtran por estado. El índice incluye `Status` para que ese filtro no recorra la tabla.
