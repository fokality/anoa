# syntax=docker/dockerfile:1

ARG NODE_IMAGE=node:22-alpine

# ---- dashboard ----
FROM ${NODE_IMAGE} AS web
WORKDIR /src/web
COPY web/package.json web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY web/ ./
# vite writes to ../src/Anoa.Server/wwwroot
RUN npm run build

# ---- server ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG VERSION=0.0.0-dev
WORKDIR /src
COPY Directory.Build.props Anoa.slnx ./
COPY src/ src/
RUN dotnet publish src/Anoa.Server/Anoa.Server.csproj -c Release -o /app --no-self-contained -p:Version=${VERSION}
COPY --from=web /src/src/Anoa.Server/wwwroot /app/wwwroot
# An empty /data owned by the runtime's non-root user (uid 1654), for the history database.
RUN mkdir -p /data-empty

# ---- runtime: Ubuntu chiseled (no shell), with ICU and time zone data ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra
ARG VERSION=0.0.0-dev
WORKDIR /app
COPY --from=build /app ./
COPY --from=build --chown=1654:1654 /data-empty /data
ENV ANOA_DATA_DIR=/data \
    ANOA_PORT=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=0
EXPOSE 8080
VOLUME ["/data"]
USER 1654
HEALTHCHECK --interval=30s --timeout=10s --start-period=20s --retries=3 CMD ["dotnet", "Anoa.Server.dll", "--healthcheck"]
ENTRYPOINT ["dotnet", "Anoa.Server.dll"]

LABEL org.opencontainers.image.title="Anoa" \
      org.opencontainers.image.description="History and dashboard for home routers" \
      org.opencontainers.image.source="https://github.com/fokality/anoa" \
      org.opencontainers.image.licenses="PolyForm-Noncommercial-1.0.0" \
      org.opencontainers.image.version="${VERSION}"
