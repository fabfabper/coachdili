# syntax=docker/dockerfile:1
# Single deployable (ADR-0011): builds the SPA, copies it into the API's wwwroot and publishes the API.
# The image also contains the EF Core migration bundle at /app/efbundle (run it before starting a new version).

# ---- Frontend ----
FROM node:22-alpine AS frontend
WORKDIR /src/frontend
RUN npm install --global corepack@latest && corepack enable
COPY frontend/package.json frontend/pnpm-lock.yaml ./
RUN --mount=type=cache,id=pnpm,target=/root/.local/share/pnpm/store \
    pnpm install --frozen-lockfile
COPY frontend/ ./
RUN pnpm build

# ---- Backend ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS backend
ENV DOTNET_NOLOGO=true \
    DOTNET_CLI_TELEMETRY_OPTOUT=true \
    ContinuousIntegrationBuild=true
WORKDIR /src
COPY global.json .editorconfig ./
COPY backend/*.slnx backend/*.props backend/nuget.config backend/dotnet-tools.json backend/
COPY backend/src/CoachDili.Domain/*.csproj backend/src/CoachDili.Domain/packages.lock.json backend/src/CoachDili.Domain/
COPY backend/src/CoachDili.Application/*.csproj backend/src/CoachDili.Application/packages.lock.json backend/src/CoachDili.Application/
COPY backend/src/CoachDili.Infrastructure/*.csproj backend/src/CoachDili.Infrastructure/packages.lock.json backend/src/CoachDili.Infrastructure/
COPY backend/src/CoachDili.Api/*.csproj backend/src/CoachDili.Api/packages.lock.json backend/src/CoachDili.Api/
WORKDIR /src/backend
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet tool restore && dotnet restore src/CoachDili.Api
COPY backend/src/ src/
# No --no-restore: the cache mount is not part of the exported layer cache, so on a fresh CI builder the restore
# layer above can be a cache hit while the mount is empty. Restoring here is a no-op when the mount is warm.
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet publish src/CoachDili.Api --configuration Release --output /app
# The bundle rebuilds the graph with a runtime identifier that the RID-less lock files don't contain (NU1004),
# so locked mode is disabled for this step only. Packages were already restored in locked mode above.
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet tool restore && \
    ContinuousIntegrationBuild=false dotnet ef migrations bundle --configuration Release \
       --project src/CoachDili.Infrastructure --startup-project src/CoachDili.Api \
       --output /app/efbundle

# ---- Runtime ----
# chiseled = no shell/package manager, non-root by default; "extra" adds ICU and tzdata (de-CH formatting, Europe/Zurich).
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS runtime
WORKDIR /app
COPY --from=backend /app ./
COPY --from=frontend /src/frontend/dist ./wwwroot
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "CoachDili.Api.dll"]
