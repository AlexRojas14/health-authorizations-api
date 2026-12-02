# 0012. Imágenes *chiseled*, Azure DevOps y GHCR

- **Estado**: Aceptada
- **Fecha**: 2026-12-02

## Contexto

La API debe correr en contenedores en Kubernetes. Cada imagen que llega a producción tiene que estar probada, analizada y sin vulnerabilidades conocidas corregibles, y debe poder rastrearse hasta su commit. La empresa usa Azure DevOps.

## Decisión

**Imágenes**:

- Un `Dockerfile` multi-etapa con tres destinos: `api`, `migrations` (bundle de EF Core) y `consumer`.
- Base Ubuntu *chiseled*: sin shell ni gestor de paquetes, con usuario sin privilegios (uid 1654). Versiones fijadas.

**Pipeline** (`azure-pipelines.yml`), que llama a los mismos scripts que se usan en local:

- **Build**:
  - Compilación con analizadores y advertencias tratadas como errores.
  - NuGetAudit.
  - Pruebas con cobertura mínima de 80 % de líneas y ramas.
  - SonarCloud (opcional).
  - Trivy sobre la configuración.
- **Images**: las tres imágenes en paralelo. Cada una se escanea con Trivy (falla en HIGH/CRITICAL corregibles), genera su SBOM CycloneDX y lleva etiquetas OCI.
- **Publicación**: solo desde `main`, en **GHCR** con etiquetas inmutables (commit y número de build).
- **Deploy**: un commit de la etiqueta nueva en el repositorio GitOps ([0013](0013-gitops-con-argo-cd.md)).

## Alternativas descartadas

- **Imagen `aspnet` estándar (Debian)**: trae shell y cientos de paquetes que no se usan, con más superficie de ataque y más CVE que atender.
- **Native AOT**: EF Core, AutoMapper y MediatR usan reflexión y no son totalmente compatibles.
- **Azure Container Registry**: es lo natural en Azure, pero requiere una suscripción. GHCR es gratuito para repositorios públicos y el cambio es un parámetro (`imageRegistry`).
- **Desplegar desde el pipeline con `kubectl`**: el pipeline necesitaría credenciales del clúster, y el estado real se aleja de Git con cada cambio manual.

## Consecuencias

- Cualquier falla del pipeline se reproduce en local con el mismo script.
- Las imágenes no tienen herramientas de depuración. Para diagnosticar se usa `kubectl debug` con un contenedor efímero.
- Los paquetes de GHCR nacen privados. Hay que hacerlos públicos o configurar un *pull secret*, y ambas opciones están previstas en los manifiestos.
