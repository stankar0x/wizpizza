# Order service image. Built from the repository root: docker compose up --build
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/WizPizza.Api/WizPizza.Api.csproj -c Release -o /app/publish --no-self-contained

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
COPY seed/ /app/seed/

# The database lives on a volume so orders survive container restarts (ADR-0008).
RUN mkdir -p /data && chown app:app /data
USER app

ENV WIZPIZZA_DB_PATH=/data/wizpizza.db \
    WIZPIZZA_SEED_PATH=/app/seed/menu.json \
    ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "WizPizza.Api.dll"]
