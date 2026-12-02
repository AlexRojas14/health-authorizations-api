# 0013. Despliegue GitOps con Argo CD en un repositorio separado

- **Estado**: Aceptada
- **Fecha**: 2026-12-02

## Contexto

Hay dos ambientes: dev, que se actualiza con cada cambio, y prod, que solo cambia con aprobación. Se necesita saber en todo momento qué versión corre en cada uno, poder volver atrás rápido y evitar cambios manuales en el clúster que nadie registra.

## Decisión

- Los manifiestos viven en [`health-authorizations-gitops`](https://github.com/AlexRojas14/health-authorizations-gitops):
  - Una base de Kustomize y un overlay por ambiente.
  - Una `Application` de Argo CD por ambiente, creadas por una *app of apps*.
- **Dev**: sincronización automática con `prune` y `selfHeal`. El pipeline hace el commit de la etiqueta nueva.
- **Prod**: sincronización manual. La promoción es un pull request revisado que copia las etiquetas de dev.
- **Orden**: las migraciones corren como *hook* de Argo CD antes de actualizar la API. Si fallan, la versión anterior sigue atendiendo.
- **Seguridad**:
  - Pod Security `restricted` y NetworkPolicies con denegación por defecto.
  - Un login SQL con permisos mínimos para la API y otro, dueño del esquema, solo para las migraciones.
  - En prod, los secretos vienen de Azure Key Vault mediante External Secrets.

## Alternativas descartadas

- **Manifiestos en el repositorio de la API**: cada cambio de etiqueta dispararía el pipeline de la API, y los permisos para tocar producción serían los mismos que para tocar código.
- **Helm**: plantillas más potentes, pero para un servicio propio con dos ambientes Kustomize alcanza y los manifiestos se leen tal cual se aplican.
- **Flux**: equivalente en capacidades. Argo CD ofrece una interfaz que muestra el estado, las diferencias y el historial, útil para operación y para la demostración.
- **Secretos cifrados en Git (Sealed Secrets o SOPS)**: funciona, pero rotar exige un commit y la clave de descifrado queda en el clúster. Key Vault centraliza la rotación y la auditoría de acceso.

## Consecuencias

- El historial de Git es el historial de despliegues, y un *rollback* es un `git revert`.
- Un cambio manual en dev se revierte solo. En prod aparece como *OutOfSync*.
- Las migraciones deben ser compatibles hacia atrás (*expand/contract*), porque durante el *rolling update* conviven pods de la versión anterior y de la nueva.
- Requiere Argo CD en el clúster. Los manifiestos se validan sin clúster con `scripts/validate.ps1` (kubeconform + Trivy).
