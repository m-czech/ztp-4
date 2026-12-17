# syntax=docker/dockerfile:1
#
# Wieloetapowy obraz:
#   eccodes-build   – SDK .NET + ecCodes skompilowane ze źródeł (eccodes/build-linux.sh)
#   eccodes-runtime – runtime ASP.NET + biblioteka ecCodes (bez kompilatorów)
#   build           – kompilacja i testy rozwiązania C# (testy integracyjne używają prawdziwego ecCodes)
#   api             – obraz docelowy usługi REST
#
#   docker build --target eccodes-build -t pogoda/eccodes .   # same narzędzia ecCodes (grib_ls, grib_dump...)
#   docker build --target api -t pogoda/api .

ARG DOTNET_VERSION=10.0
ARG ECCODES_VERSION=2.50.0

# ---------------------------------------------------------------- ecCodes
FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS eccodes-build
ARG ECCODES_VERSION
RUN apt-get update \
 && apt-get install -y --no-install-recommends cmake g++ make libopenjp2-7-dev \
 && rm -rf /var/lib/apt/lists/*
COPY eccodes/build-linux.sh /tmp/build-linux.sh
RUN ECCODES_VERSION=${ECCODES_VERSION} PREFIX=/opt/eccodes bash /tmp/build-linux.sh
ENV LD_LIBRARY_PATH=/opt/eccodes/lib \
    PATH=/opt/eccodes/bin:$PATH

FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS eccodes-runtime
RUN apt-get update \
 && apt-get install -y --no-install-recommends libopenjp2-7 \
 && rm -rf /var/lib/apt/lists/*
COPY --from=eccodes-build /opt/eccodes /opt/eccodes
ENV LD_LIBRARY_PATH=/opt/eccodes/lib \
    PATH=/opt/eccodes/bin:$PATH

# ---------------------------------------------------------------- .NET build + testy
FROM eccodes-build AS build
WORKDIR /src
COPY Pogoda.slnx Directory.Build.props global.json ./
COPY src/Weather.Eccodes/Weather.Eccodes.csproj     src/Weather.Eccodes/
COPY src/Weather.Domain/Weather.Domain.csproj       src/Weather.Domain/
COPY src/Weather.Rendering/Weather.Rendering.csproj src/Weather.Rendering/
COPY src/Weather.Data/Weather.Data.csproj           src/Weather.Data/
COPY src/Weather.Api/Weather.Api.csproj             src/Weather.Api/
COPY tests/Weather.Tests/Weather.Tests.csproj       tests/Weather.Tests/
RUN dotnet restore Pogoda.slnx
COPY src/ src/
COPY tests/ tests/
RUN dotnet test Pogoda.slnx -c Release --no-restore \
 && dotnet publish src/Weather.Api/Weather.Api.csproj -c Release --no-restore -o /app

# ---------------------------------------------------------------- API
FROM eccodes-runtime AS api
WORKDIR /app
COPY --from=build /app .
RUN mkdir -p /data && chown app:app /data
ENV ASPNETCORE_HTTP_PORTS=8080 \
    Weather__CacheDirectory=/data
VOLUME /data
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "Weather.Api.dll"]
