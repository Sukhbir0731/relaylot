ARG RUNTIME_IMAGE=mcr.microsoft.com/dotnet/aspnet:10.0

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

ARG PROJECT

WORKDIR /source

COPY . .

RUN dotnet publish "src/${PROJECT}/${PROJECT}.csproj" \
    --configuration Release \
    --output /out \
    --no-self-contained

FROM ${RUNTIME_IMAGE} AS final

USER root

WORKDIR /app

COPY .relaylot-demo-ca.crt \
    /usr/local/share/ca-certificates/relaylot-demo.crt

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && update-ca-certificates \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /out/ ./

USER app

ENTRYPOINT ["dotnet"]