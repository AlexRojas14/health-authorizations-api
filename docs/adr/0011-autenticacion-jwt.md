# 0011. JWT emitido por la API para la prueba; proveedor de identidad en producción

- **Estado**: Aceptada
- **Fecha**: 2026-12-01

## Contexto

La API maneja datos de salud y debe exigir autenticación y permisos por rol. Para la prueba no hay un proveedor de identidad disponible, y el evaluador debe poder probar los roles en minutos.

## Decisión

- La API valida **JWT Bearer** con firma HMAC-SHA256 y verifica emisor, audiencia y expiración.
- Para la prueba, `POST /api/v1/auth/token` emite tokens a tres **usuarios de demostración** (`reader`, `operator`, `supervisor`):
  - Las contraseñas se guardan como hash PBKDF2 (el `PasswordHasher` de ASP.NET Core Identity).
  - Los usuarios solo existen en la configuración de `Development` y `Docker`.
- Tres roles con políticas acumulativas:
  - `Reader`: consulta.
  - `Operator`: además registra y modifica.
  - `Supervisor`: además inactiva.
- La clave de firma es un secreto (user-secrets, `.env` o Key Vault) y sin ella la API no arranca.
- Límites de solicitudes:
  - 5 por minuto por IP al pedir un token, para frenar ataques de fuerza bruta.
  - 300 por minuto por usuario para el resto de la API.
- Los campos de auditoría (`createdBy`, `modifiedBy`) toman el usuario del token.

## Alternativas descartadas

- **Keycloak o Entra ID en compose**: es lo correcto en producción, pero agrega un contenedor pesado y configuración que el evaluador tendría que levantar para probar.
- **API keys**: no identifican a la persona, así que la auditoría quedaría a nivel de sistema cliente.
- **ASP.NET Core Identity completo con tablas de usuarios**: gestionar usuarios no es parte del problema, y en producción lo hace el proveedor de identidad.

## Consecuencias

- En producción se elimina el endpoint de tokens y se configura `Authority` y `Audience` del proveedor. Los controladores y las políticas no cambian, porque solo dependen de los roles del token.
- Los tokens no se revocan antes de expirar (60 minutos). Con un proveedor de identidad se usarían tokens cortos y *refresh tokens*.
