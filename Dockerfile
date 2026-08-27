# syntax=docker/dockerfile:1

# ---------------------------------------------------------------- 1. the SPA
FROM node:22-alpine AS web
WORKDIR /web

COPY src/PitchDesk.Web/package.json src/PitchDesk.Web/package-lock.json ./
RUN npm ci

COPY src/PitchDesk.Web/ ./
RUN npm run build

# ---------------------------------------------------------------- 2. the API
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /src

COPY PitchDesk.sln ./
COPY src/PitchDesk.Api/PitchDesk.Api.csproj src/PitchDesk.Api/
RUN dotnet restore src/PitchDesk.Api/PitchDesk.Api.csproj

COPY src/PitchDesk.Api/ src/PitchDesk.Api/
RUN dotnet publish src/PitchDesk.Api/PitchDesk.Api.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------------------------------------------------------------- 3. runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=true

COPY --from=api /app/publish ./
COPY --from=web /web/dist ./wwwroot

# The aspnet images ship a non-root "app" user. Use it.
USER app
EXPOSE 8080

ENTRYPOINT ["dotnet", "PitchDesk.Api.dll"]
