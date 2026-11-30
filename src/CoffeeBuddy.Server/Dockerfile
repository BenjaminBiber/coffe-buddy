# Build-Kontext ist das Repo-Root (Server referenziert CoffeeBuddy.Shared).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Zuerst nur Projektdateien kopieren, damit der Restore-Layer gecacht wird.
COPY Directory.Build.props Directory.Packages.props ./
COPY src/CoffeeBuddy.Shared/CoffeeBuddy.Shared.csproj src/CoffeeBuddy.Shared/
COPY src/CoffeeBuddy.Server/CoffeeBuddy.Server.csproj src/CoffeeBuddy.Server/
RUN dotnet restore src/CoffeeBuddy.Server

COPY src/CoffeeBuddy.Shared/ src/CoffeeBuddy.Shared/
COPY src/CoffeeBuddy.Server/ src/CoffeeBuddy.Server/
RUN dotnet publish src/CoffeeBuddy.Server -c Release -o /app --no-restore

# Nicht chiseled: curl wird für den HEALTHCHECK gebraucht.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /data \
    && chown app:app /data

WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
VOLUME /data
USER app

HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
    CMD curl -fsS http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "CoffeeBuddy.Server.dll"]
