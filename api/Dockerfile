# Build context: repository root (the API embeds /db/procs/*.sql and uses /global.json).
#   docker build -f api/Dockerfile .

# ---------- build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, using only project files, so this layer is cached until dependencies change.
COPY global.json ./
COPY api/src/CivicAssist.Api/CivicAssist.Api.csproj api/src/CivicAssist.Api/
RUN dotnet restore api/src/CivicAssist.Api/CivicAssist.Api.csproj

COPY db/procs/ db/procs/
COPY api/src/ api/src/
RUN dotnet publish api/src/CivicAssist.Api/CivicAssist.Api.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_RUNNING_IN_CONTAINER=true
EXPOSE 8080

# The official image ships a non-root 'app' user.
USER $APP_UID
ENTRYPOINT ["dotnet", "CivicAssist.Api.dll"]
