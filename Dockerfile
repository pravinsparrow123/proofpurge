# Multi-stage production build for ProofPurge CLI & Web Cockpit
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG TARGETARCH
WORKDIR /src

# Copy project files and restore
COPY ["src/DataLifecycleEngine.Core/DataLifecycleEngine.Core.csproj", "src/DataLifecycleEngine.Core/"]
COPY ["src/DataLifecycleEngine.Catalog/DataLifecycleEngine.Catalog.csproj", "src/DataLifecycleEngine.Catalog/"]
COPY ["src/DataLifecycleEngine.Archiver/DataLifecycleEngine.Archiver.csproj", "src/DataLifecycleEngine.Archiver/"]
COPY ["src/DataLifecycleEngine.Purger/DataLifecycleEngine.Purger.csproj", "src/DataLifecycleEngine.Purger/"]
COPY ["src/DataLifecycleEngine.Audit/DataLifecycleEngine.Audit.csproj", "src/DataLifecycleEngine.Audit/"]
COPY ["src/DataLifecycleEngine.BlobStorage/DataLifecycleEngine.BlobStorage.csproj", "src/DataLifecycleEngine.BlobStorage/"]
COPY ["src/DataLifecycleEngine.Cli/DataLifecycleEngine.Cli.csproj", "src/DataLifecycleEngine.Cli/"]

RUN RID=$([ "$TARGETARCH" = "arm64" ] && echo "linux-arm64" || echo "linux-x64") && \
    dotnet restore "src/DataLifecycleEngine.Cli/DataLifecycleEngine.Cli.csproj" -r "$RID"

# Copy full source and publish single-file self-contained binary
COPY . .
WORKDIR /src/src/DataLifecycleEngine.Cli
RUN RID=$([ "$TARGETARCH" = "arm64" ] && echo "linux-arm64" || echo "linux-x64") && \
    dotnet publish "DataLifecycleEngine.Cli.csproj" \
      -c Release \
      -r "$RID" \
      --self-contained true \
      -p:PublishSingleFile=true \
      -p:IncludeNativeLibrariesForSelfExtract=true \
      -o /app/publish

# Minimal runtime stage
FROM mcr.microsoft.com/dotnet/runtime-deps:8.0 AS final
WORKDIR /app

RUN apt-get update && apt-get install -y --no-install-recommends \
    curl \
    fontconfig \
    libfreetype6 \
    ca-certificates \
    && rm -rf /var/lib/apt/lists/* \
    && groupadd --system proofpurge \
    && useradd --system --gid proofpurge --create-home proofpurge \
    && mkdir -p /data/config /data/archives /data/checkpoints /data/certificates \
    && chown -R proofpurge:proofpurge /app /data

COPY --from=build /app/publish/proofpurge /usr/local/bin/proofpurge
RUN chmod +x /usr/local/bin/proofpurge

USER proofpurge
WORKDIR /data
EXPOSE 5050

VOLUME ["/data/config", "/data/archives", "/data/checkpoints", "/data/certificates"]

HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
  CMD curl -fsS http://127.0.0.1:5050/api/health || exit 1

ENTRYPOINT ["proofpurge"]
CMD ["ui", "--host", "0.0.0.0", "--port", "5050", "-c", "/data/config/retention-policy.yaml"]
