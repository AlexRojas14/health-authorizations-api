# 0008. Paginación por cursor (keyset)

- **Estado**: Aceptada
- **Fecha**: 2026-12-02

## Contexto

Las autorizaciones crecen sin límite: cientos de miles por año en una ARS mediana. El listado se usa con filtros (afiliado, prestador, estado, fechas) y casi siempre se mira lo más reciente.

## Decisión

- Orden fijo `(AuthorizationDate DESC, Id DESC)`. El `Id` desempata, así el orden es total y estable.
- La respuesta trae `nextCursor`: la última clave de la página en Base64URL, opaca para el cliente. La página siguiente pide `WHERE (fecha, id) < (cursor)` y lee directo desde el índice.
- Los índices empiezan por el filtro y terminan en el orden, por ejemplo `(AffiliateId, AuthorizationDate DESC, Id DESC)`.
- Tamaño de página entre 1 y 100 (20 por defecto). Se lee una fila de más para saber si hay página siguiente sin contar.

## Alternativas descartadas

- **`OFFSET`/`FETCH`**: la página 1 000 lee y descarta 50 000 filas. Además, si entra una autorización nueva mientras se pagina, se repiten o saltan filas.
- **Devolver el total de registros**: un `COUNT(*)` con filtros cuesta tanto como recorrer el resultado. Se puede agregar como endpoint aparte si el negocio lo necesita.

## Consecuencias

- El costo de cada página es constante. Con 200 000 autorizaciones y páginas de 50: 3 a 30 lecturas lógicas y 1 ms o menos ([línea base](../performance-baseline.md)).
- No se puede saltar a la "página 37"; solo avanzar. Para una pantalla de consulta operativa es lo que se usa.
- El cursor no se puede fabricar: uno mal formado responde `400`.
