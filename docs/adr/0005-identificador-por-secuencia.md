# 0005. Identificador por secuencia de SQL Server y número legible

- **Estado**: Aceptada
- **Fecha**: 2026-12-01

## Contexto

Las autorizaciones necesitan un número que un afiliado o un prestador puedan dictar por teléfono. Además, el evento `authorization.created.v1` y el `Location` de la respuesta deben llevar el id definitivo, y ese evento se guarda en el outbox en la **misma** transacción que la autorización.

## Decisión

- El id (`bigint`) sale de la secuencia `dbo.AuthorizationIds` (`NEXT VALUE FOR`) **antes** de guardar.
- Con ese id, el dominio arma el número `AUT-{año}-{id:D8}`, por ejemplo `AUT-2026-00000001`. El número tiene un índice único.

## Alternativas descartadas

- **`IDENTITY`**: el id se conoce recién al insertar. Habría que guardar dos veces, en dos transacciones o con un truco, para incluirlo en el número y en el evento.
- **GUID**: único sin consultar a la base, pero no se puede dictar. Como clave del índice agrupado fragmenta la tabla, salvo con GUID secuenciales.
- **Número correlativo por año reiniciado en 1**: obliga a bloquear un contador por año y no aporta nada al negocio.

## Consecuencias

- Una sola transacción guarda la autorización, sus servicios y su evento con el id final.
- Pueden quedar huecos en la numeración si una transacción falla después de pedir el id. Es normal en secuencias y no afecta a nadie.
- El login de la aplicación necesita permiso `UPDATE` sobre la secuencia o su esquema, además de leer y escribir datos. Está documentado en el repositorio GitOps.
