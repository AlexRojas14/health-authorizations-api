# syntax=docker/dockerfile:1
# Images of the solution, one target each:
#   docker build --target api        -t health-authorizations-api .
#   docker build --target migrations -t health-authorizations-migrations .
#   docker build --target consumer   -t health-authorizations-events-consumer .
#
# Runtime images are Ubuntu "chiseled": no shell, no package manager and a non-root user
# (uid 1654), which leaves very little to exploit. "extra" adds ICU and time zones, needed
# by SqlClient and by the Spanish validation messages.

ARG SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0.404-noble
ARG ASPNET_IMAGE=mcr.microsoft.com/dotnet/aspnet:10.0.15-noble-chiseled-extra
ARG RUNTIME_IMAGE=mcr.microsoft.com/dotnet/runtime:10.0.15-noble-chiseled

# ---------- build ----------
FROM ${SDK_IMAGE} AS build
WORKDIR /source

# Restore first, copying only the project files: this layer is reused while dependencies don't change.
COPY global.json Directory.Build.props Directory.Packages.props dotnet-tools.json ./
COPY src/HealthAuthorizations.Domain/HealthAuthorizations.Domain.csproj src/HealthAuthorizations.Domain/
COPY src/HealthAuthorizations.Application/HealthAuthorizations.Application.csproj src/HealthAuthorizations.Application/
COPY src/HealthAuthorizations.Infrastructure/HealthAuthorizations.Infrastructure.csproj src/HealthAuthorizations.Infrastructure/
COPY src/HealthAuthorizations.Api/HealthAuthorizations.Api.csproj src/HealthAuthorizations.Api/
COPY samples/HealthAuthorizations.EventsConsumer/HealthAuthorizations.EventsConsumer.csproj samples/HealthAuthorizations.EventsConsumer/
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet restore src/HealthAuthorizations.Api/HealthAuthorizations.Api.csproj -r linux-x64 \
    && dotnet restore samples/HealthAuthorizations.EventsConsumer/HealthAuthorizations.EventsConsumer.csproj -r linux-x64 \
    && dotnet tool restore

COPY src/ src/
COPY samples/ samples/

FROM build AS publish-api
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet publish src/HealthAuthorizations.Api/HealthAuthorizations.Api.csproj \
        -c Release -r linux-x64 --self-contained false --no-restore -o /app

# EF Core migrations bundle: a single executable that applies pending migrations.
# It runs as a one-off job before the API (docker compose, Kubernetes Job).
FROM build AS publish-migrations
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet ef migrations bundle \
        --project src/HealthAuthorizations.Infrastructure \
        --startup-project src/HealthAuthorizations.Api \
        --configuration Release --target-runtime linux-x64 \
        --output /app/efbundle --force

FROM build AS publish-consumer
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet publish samples/HealthAuthorizations.EventsConsumer/HealthAuthorizations.EventsConsumer.csproj \
        -c Release -r linux-x64 --self-contained false --no-restore -o /app

# ---------- runtime ----------
FROM ${ASPNET_IMAGE} AS migrations
WORKDIR /app
COPY --from=publish-migrations /app/efbundle .
# The bundle is a single-file app that unpacks itself; /tmp keeps the container read-only otherwise.
ENV DOTNET_BUNDLE_EXTRACT_BASE_DIR=/tmp
USER app
# The connection string comes from ConnectionStrings__Default, read by the API startup code.
ENTRYPOINT ["./efbundle"]

FROM ${RUNTIME_IMAGE} AS consumer
WORKDIR /app
COPY --from=publish-consumer /app .
USER app
ENTRYPOINT ["dotnet", "HealthAuthorizations.EventsConsumer.dll"]

# Last stage, so a plain "docker build ." produces the API.
FROM ${ASPNET_IMAGE} AS api
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_gcServer=1
EXPOSE 8080
COPY --from=publish-api /app .
# Explicit non-root user (uid 1654, defined by the base image).
USER app
ENTRYPOINT ["dotnet", "HealthAuthorizations.Api.dll"]
