# syntax=docker/dockerfile:1
# Build context is the solution root (DMS/), not this folder — the build needs
# every project the API references.

# ---------------------------------------------------------------------------
# Build
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Project files first, on their own layer. Restore is the slow step, and it only
# needs to rerun when a dependency changes — not on every source edit.
COPY ["Core/Core.csproj", "Core/"]
COPY ["Application/Application.csproj", "Application/"]
COPY ["Infrastructure/Infrastructure.csproj", "Infrastructure/"]
COPY ["API/API.csproj", "API/"]
RUN dotnet restore "API/API.csproj"

COPY Core/ Core/
COPY Application/ Application/
COPY Infrastructure/ Infrastructure/
COPY API/ API/

RUN dotnet publish "API/API.csproj" \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

# ---------------------------------------------------------------------------
# Runtime
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# Non-root. The aspnet image ships an "app" user for exactly this.
USER app

COPY --from=build --chown=app:app /app/publish .

# Serilog writes here; without the directory the file sink fails silently.
RUN mkdir -p /app/logs

EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_RUNNING_IN_CONTAINER=true

ENTRYPOINT ["dotnet", "API.dll"]
