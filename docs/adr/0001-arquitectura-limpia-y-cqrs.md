# 0001. Arquitectura limpia por capas con casos de uso CQRS (MediatR)

- **Estado**: Aceptada
- **Fecha**: 2026-12-01

## Contexto

Las reglas de negocio de las autorizaciones son lo que más va a cambiar: porcentajes, servicios permitidos por tipo de prestador, estados. Deben poder probarse sin base de datos ni HTTP, y un cambio pedido en vivo debe tocar un solo lugar fácil de encontrar.

## Decisión

Cuatro proyectos con dependencias en un solo sentido, hacia el dominio:

```
Api ──► Application ──► Domain
 │            ▲
 └──► Infrastructure
```

- **Domain**: entidades, value objects (`Money`, `Percentage`), reglas y eventos. No depende de ningún paquete.
- **Application**: un archivo por caso de uso (`Create`, `Update`, `ChangeStatus`, `Get`, `List`), con su comando o consulta, su validador (FluentValidation) y su *handler*. Los comportamientos de MediatR agregan validación y logging a todos los casos de uso sin repetir código.
- **Infrastructure**: EF Core, SQL Server, RabbitMQ y telemetría, detrás de interfaces definidas en Application.
- **Api**: controladores, seguridad, errores y OpenAPI. No contiene reglas.

Las pruebas de arquitectura (NetArchTest) hacen fallar el build si una capa depende de otra que no debe, si una implementación de infraestructura es pública o si una entidad expone un *setter* público.

## Alternativas descartadas

- **Un solo proyecto por carpetas**: más rápido al inicio, pero nada impide que un controlador use EF Core directamente, y las reglas terminan repartidas.
- **Repositorios genéricos sobre EF Core**: `DbContext` ya es una unidad de trabajo con repositorios. Application usa `IApplicationDbContext`, y las pruebas de integración corren contra SQL Server real con Testcontainers.
- **Separar lectura y escritura en bases distintas**: CQRS aquí solo separa los modelos (comandos que pasan por el agregado y consultas que proyectan DTOs con `AsNoTracking`). Una base de lectura aparte no se justifica con este volumen.

## Consecuencias

- Agregar un caso de uso es agregar una carpeta en Application y un método en el controlador.
- El dominio se prueba con pruebas unitarias puras y rápidas.
- Hay más archivos que en un diseño plano, y MediatR agrega una indirección: desde el controlador se navega al *handler* buscando el nombre del comando.
- MediatR y AutoMapper usan la licencia Community. La clave se pasa por configuración y sin ella solo registran una advertencia.
