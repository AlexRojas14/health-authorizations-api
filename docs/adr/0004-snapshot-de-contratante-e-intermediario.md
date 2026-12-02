# 0004. Contratante e intermediario derivados del afiliado y guardados como snapshot

- **Estado**: Aceptada
- **Fecha**: 2026-12-01

## Contexto

El enunciado pide registrar el contratante (cliente) y el intermediario de cada autorización. Ambos ya están determinados por el afiliado: el afiliado pertenece a un contratante, y el contratante puede tener un intermediario. Pero un afiliado puede cambiar de contratante más adelante.

## Decisión

- La solicitud **no** recibe contratante ni intermediario. El agregado los toma de la cadena Afiliado → Contratante → Intermediario al registrar o modificar.
- Se guardan en la autorización (`PolicyholderId`, `IntermediaryId`) como una foto de ese momento.

## Alternativas descartadas

- **Recibirlos en la solicitud**: permite enviar un contratante que no corresponde al afiliado, y habría que validar justamente la relación que ya conocemos.
- **Calcularlos siempre por join**: si el afiliado cambia de contratante, las autorizaciones históricas cambiarían de cliente, y eso afecta facturación y reportes.

## Consecuencias

- El cliente de la API envía menos datos y no puede mandarlos mal.
- La autorización refleja quién era responsable cuando se emitió. Filtrar por contratante no necesita joins.
- Al modificar una autorización activa, el snapshot se toma de nuevo con la relación vigente.
