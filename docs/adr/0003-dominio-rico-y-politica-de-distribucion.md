# 0003. Agregado rico y política de distribución configurable

- **Estado**: Aceptada
- **Fecha**: 2026-12-01

## Contexto

Cada servicio autorizado se reparte entre la ARS (70 %) y el afiliado (30 %). Ese porcentaje puede cambiar con el tiempo o ser distinto para algún tipo de servicio, y una autorización vieja no debe recalcularse con la regla nueva. Además, el reparto debe cuadrar al centavo.

## Decisión

- `Authorization` es la raíz del agregado y la única forma de crear o cambiar una autorización y sus servicios (`Create`, `Update`, `ChangeStatus`). Valida todo antes de modificar cualquier dato, así que un error nunca deja el agregado a medias.
- El porcentaje vive en la tabla `CostSharingPolicies`, con vigencia (`ValidFrom`, `ValidTo`) y, opcionalmente, un tipo de servicio. `CostSharingPolicyResolver` elige para cada servicio la política vigente en la **fecha de la autorización**. Una política de un tipo de servicio gana sobre la general y, entre iguales, gana la de inicio más reciente.
- Redondeo: la ARS cubre el porcentaje redondeado a dos decimales (`AwayFromZero`) y el afiliado paga **el resto**. Así `ARS + afiliado = reclamado` siempre, sin centavos perdidos. Ejemplo: 100.01 → 70.01 y 30.00.
- `Money` no admite negativos ni más de dos decimales, y su máximo cabe en `decimal(18,2)`. Las restricciones `CHECK` de la base repiten estas reglas como última defensa.

## Alternativas descartadas

- **Porcentaje fijo en el código o en `appsettings`**: cambiarlo exige desplegar y no guarda la historia de qué regla aplicaba en cada fecha.
- **Redondear las dos partes por separado**: 70 % y 30 % de 0.05 dan 0.04 y 0.02, que suman 0.06.
- **Modelo anémico con la lógica en servicios**: las reglas quedarían repartidas y cualquier código podría dejar una autorización inconsistente.

## Consecuencias

- Cambiar el porcentaje es insertar una política con su fecha de inicio, sin desplegar. Las autorizaciones existentes conservan los montos calculados.
- Si no hay política vigente para una fecha, la API responde `422` (`NO_COST_SHARING_POLICY`) en lugar de inventar un valor.
- Los totales se guardan en la cabecera para listar sin sumar detalles. Solo los cambia el agregado, así que no se desincronizan.
