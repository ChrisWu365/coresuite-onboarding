# Build context: backend/   (docker build -f backend/src/CoreSuite.Api/Dockerfile backend)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so the package layer stays cached until a project file changes.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/CoreSuite.Api/CoreSuite.Api.csproj src/CoreSuite.Api/
COPY src/CoreSuite.SharedKernel/CoreSuite.SharedKernel.csproj src/CoreSuite.SharedKernel/
COPY src/Modules/CoreSuite.Modules.Identity/CoreSuite.Modules.Identity.csproj src/Modules/CoreSuite.Modules.Identity/
COPY src/Modules/CoreSuite.Modules.Hr/CoreSuite.Modules.Hr.csproj src/Modules/CoreSuite.Modules.Hr/
RUN dotnet restore src/CoreSuite.Api/CoreSuite.Api.csproj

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

# Uploaded files and signing/data-protection keys live on mounted volumes; the non-root app user must own them.
RUN mkdir -p /app/storage /app/keys && chown -R $APP_UID:$APP_UID /app/storage /app/keys

COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "CoreSuite.Api.dll"]
