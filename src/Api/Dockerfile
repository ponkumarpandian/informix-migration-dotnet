# ---- Build Stage ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy solution and restore
COPY InformixMigration.sln .
COPY Core/InformixMigration.Core.csproj                     Core/
COPY Infrastructure/InformixMigration.Infrastructure.csproj Infrastructure/
COPY Application/InformixMigration.Application.csproj       Application/
COPY Api/InformixMigration.Api.csproj                       Api/
RUN dotnet restore Api/InformixMigration.Api.csproj

# Copy source and build
COPY . .
RUN dotnet publish Api/InformixMigration.Api.csproj -c Release -o /app/publish

# ---- Runtime Stage ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

# Install native dependencies required by IBM DB2 / Informix provider
RUN apt-get update \
    && apt-get install -y --no-install-recommends libxml2 \
    && rm -rf /var/lib/apt/lists/*

# Cloud Run listens on PORT env var (default 8080)
ENV ASPNETCORE_URLS=http://+:8080
ENV DB2_CLI_DRIVER_INSTALL_PATH=/app/clidriver
ENV LD_LIBRARY_PATH=/app/clidriver/lib
EXPOSE 8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "InformixMigration.Api.dll"]
