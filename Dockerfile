# Eingeraucht – single image for Docker and Podman (standard Dockerfile syntax only).

# --- Frontend -------------------------------------------------------------
FROM docker.io/library/node:22-alpine AS web
WORKDIR /src/web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npx tsc -b && npx vite build --outDir /out/wwwroot --emptyOutDir

# --- Backend + CLI ---------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Eingeraucht.Core/Eingeraucht.Core.csproj src/Eingeraucht.Core/
COPY src/Eingeraucht.Api/Eingeraucht.Api.csproj src/Eingeraucht.Api/
COPY src/Eingeraucht.Cli/Eingeraucht.Cli.csproj src/Eingeraucht.Cli/
RUN dotnet restore src/Eingeraucht.Api/Eingeraucht.Api.csproj \
 && dotnet restore src/Eingeraucht.Cli/Eingeraucht.Cli.csproj
COPY src/ src/
RUN dotnet publish src/Eingeraucht.Api -c Release -o /out/app --no-restore \
 && dotnet publish src/Eingeraucht.Cli -c Release -o /out/cli --no-restore

# --- Location seeds --------------------------------------------------------
# Uses the seeds from data/ in the build context if present. Otherwise they are
# generated: Germany from data/DE_VG250.gpkg or a VG250 download (BKG),
# Europe from a GeoNames download.
FROM build AS seed
ARG VG250_URL=https://daten.gdz.bkg.bund.de/produkte/vg/vg250_ebenen_0101/aktuell/vg250_01-01.utm32s.gpkg.ebenen.zip
ARG GEONAMES_URL=https://download.geonames.org/export/dump
COPY data/ /seed-in/
RUN set -e; \
    if [ ! -f /seed-in/de-gemeinden.seed.json.gz ] || [ ! -f /seed-in/europe-orte.seed.json.gz ]; then \
      apt-get update && apt-get install -y --no-install-recommends unzip && rm -rf /var/lib/apt/lists/*; \
    fi; \
    if [ ! -f /seed-in/de-gemeinden.seed.json.gz ]; then \
      if [ ! -f /seed-in/DE_VG250.gpkg ]; then \
        curl -fsSL "$VG250_URL" -o /tmp/vg250.zip; \
        unzip -j /tmp/vg250.zip "*/DE_VG250.gpkg" -d /seed-in/; \
      fi; \
      dotnet /out/cli/Eingeraucht.Cli.dll germany export-seed /seed-in/DE_VG250.gpkg /seed-in/de-gemeinden.seed.json.gz; \
    fi; \
    if [ ! -f /seed-in/europe-orte.seed.json.gz ]; then \
      curl -fsSL "$GEONAMES_URL/cities500.zip" -o /tmp/cities500.zip; \
      curl -fsSL "$GEONAMES_URL/admin1CodesASCII.txt" -o /tmp/admin1CodesASCII.txt; \
      dotnet /out/cli/Eingeraucht.Cli.dll europe export-seed /tmp/cities500.zip /tmp/admin1CodesASCII.txt /seed-in/europe-orte.seed.json.gz; \
    fi; \
    mkdir -p /out/seeds && cp /seed-in/de-gemeinden.seed.json.gz /seed-in/europe-orte.seed.json.gz /out/seeds/

# --- Runtime ---------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out/app ./
COPY --from=build /out/cli ./cli/
COPY --from=web /out/wwwroot ./wwwroot/
COPY --from=seed /out/seeds/ ./seeds/

RUN printf '#!/bin/sh\nexec dotnet /app/cli/Eingeraucht.Cli.dll "$@"\n' > /usr/local/bin/eingeraucht \
 && chmod +x /usr/local/bin/eingeraucht \
 && mkdir -p /data && chown app:app /data

ENV ASPNETCORE_URLS=http://+:8080 \
    ConnectionStrings__Default="Data Source=/data/eingeraucht.db" \
    Eingeraucht__GermanySeedPath=/app/seeds/de-gemeinden.seed.json.gz \
    Eingeraucht__EuropeSeedPath=/app/seeds/europe-orte.seed.json.gz \
    Eingeraucht__DataProtectionKeysPath=/data/keys

VOLUME /data
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "Eingeraucht.Api.dll"]
