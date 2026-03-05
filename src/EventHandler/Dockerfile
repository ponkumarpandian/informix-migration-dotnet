# ---- Build Stage ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY InformixMigration.sln .
COPY Core/InformixMigration.Core.csproj                     Core/
COPY Infrastructure/InformixMigration.Infrastructure.csproj Infrastructure/
COPY Application/InformixMigration.Application.csproj       Application/
COPY EventHandler/InformixMigration.EventHandler.csproj     EventHandler/
RUN dotnet restore EventHandler/InformixMigration.EventHandler.csproj

COPY . .
RUN dotnet publish EventHandler/InformixMigration.EventHandler.csproj -c Release -o /app/publish

# ---- Runtime Stage ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "InformixMigration.EventHandler.dll"]
