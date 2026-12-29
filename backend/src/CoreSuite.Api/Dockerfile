# Build context: backend/   (docker build -f backend/src/CoreSuite.Api/Dockerfile backend)
# The SDK version comes from this image tag: global.json is in the repo root, outside the build context.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so the package layer stays cached until a project file changes.
COPY Directory.Build.props Directory.Packages.props ./
# Each project with its packages.lock.json: the image restores exactly the locked package graph.
COPY src/CoreSuite.Api/CoreSuite.Api.csproj src/CoreSuite.Api/packages.lock.json src/CoreSuite.Api/
COPY src/CoreSuite.SharedKernel/CoreSuite.SharedKernel.csproj src/CoreSuite.SharedKernel/packages.lock.json src/CoreSuite.SharedKernel/
COPY src/Modules/CoreSuite.Modules.Identity/CoreSuite.Modules.Identity.csproj src/Modules/CoreSuite.Modules.Identity/packages.lock.json src/Modules/CoreSuite.Modules.Identity/
COPY src/Modules/CoreSuite.Modules.Hr/CoreSuite.Modules.Hr.csproj src/Modules/CoreSuite.Modules.Hr/packages.lock.json src/Modules/CoreSuite.Modules.Hr/
RUN dotnet restore src/CoreSuite.Api/CoreSuite.Api.csproj --locked-mode

# The analyzer settings (.editorconfig) apply to the compile, not the restore, so they join the sources.
COPY .editorconfig ./
COPY src/ src/
# openapi.json is a committed artifact of the normal dev/CI build; do not regenerate it inside the image.
RUN dotnet publish src/CoreSuite.Api/CoreSuite.Api.csproj -c Release -o /app/publish --no-restore \
    -p:OpenApiGenerateDocuments=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

# Uploaded files, signing/data-protection keys and the list of deleted companies (Slice 60) live on mounted volumes; the non-root app user must own them.
RUN mkdir -p /app/storage /app/keys /app/deletions && chown -R $APP_UID:$APP_UID /app/storage /app/keys /app/deletions

COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "CoreSuite.Api.dll"]
