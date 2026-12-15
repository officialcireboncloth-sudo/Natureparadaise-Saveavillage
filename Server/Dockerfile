# Build context = repository root (see docker-compose.yml), so the balance CSVs can be copied in.
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY Server/src/NatureParadise.Api/NatureParadise.Api.csproj Server/src/NatureParadise.Api/
RUN dotnet restore Server/src/NatureParadise.Api/NatureParadise.Api.csproj
COPY Server/src/ Server/src/
RUN dotnet publish Server/src/NatureParadise.Api/NatureParadise.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
# Price catalog source (the Excel exports). Admins can re-import it from the web panel.
COPY ["Assets/Nature  Paradaise/Data/Balance", "/app/data/balance"]
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    Catalog__CsvDirectory=/app/data/balance
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "NatureParadise.Api.dll"]
