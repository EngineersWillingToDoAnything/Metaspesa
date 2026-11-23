FROM mcr.microsoft.com/dotnet/sdk:11.0 AS builder

WORKDIR /service

COPY . .
COPY --from=scraper_contract /v1.json /scraper/openapi/v1.json

RUN dotnet restore src/MigrationService && dotnet publish src/MigrationService -o /app/publish -c Release

FROM mcr.microsoft.com/dotnet/aspnet:11.0

WORKDIR /app

COPY --from=builder /app/publish .

EXPOSE 8080

ENTRYPOINT ["dotnet", "MigrationService.dll"]