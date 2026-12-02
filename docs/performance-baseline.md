# Línea base de rendimiento de consultas

Medición sobre SQL Server 2022 (Docker, límite de 2 GB de RAM) con **200 000 autorizaciones y 400 000 servicios**, cargados con `scripts/database/seed-bulk.ps1` en 31 s.

Las consultas usan **paginación keyset** ordenada por `(AuthorizationDate DESC, Id DESC)`, que es la que usará el endpoint de listado. Cada página trae 50 filas.

| # | Consulta | Lecturas lógicas | Tiempo |
|---|---|---|---|
| 1 | Primera página sin filtros | 3 | < 1 ms |
| 2 | Página intermedia (keyset a mitad de la tabla) | 8 | < 1 ms |
| 3 | Filtro por afiliado | 30 | 1 ms |
| 4 | Filtro por estado (inactivas) | 10 | < 1 ms |
| 5 | Búsqueda por número exacto | índice único | < 1 ms |

**Por qué el costo es constante**: los índices empiezan por el criterio de filtro y terminan en `(AuthorizationDate DESC, Id DESC)`, así que SQL Server lee directamente las 50 filas de la página sin ordenar ni recorrer la tabla. Con `OFFSET`, en cambio, el costo crece con el número de página.

## Cómo reproducirlo

```powershell
./scripts/database/seed-bulk.ps1 -Total 200000
```

Después ejecutar las consultas con `SET STATISTICS IO, TIME ON` en cualquier cliente SQL.
