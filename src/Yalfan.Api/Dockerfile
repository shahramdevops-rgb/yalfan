# The API's image, for the development stack (docker-compose.yml) and for production, where
# scripts/build-images.ps1 builds it as yalfan/api and deploy/compose.yml runs it twice: once as
# the migrate step, then as the API (ADR 0008). Build context is the repository root:
#   docker build -f src/Yalfan.Api/Dockerfile .
# A new project under src/ must be added to the restore step below; the stack check
# (scripts/stack-check.ps1) fails until it is.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

# Project files first, so the restore layer is reused until a dependency changes.
# .editorconfig carries the analyzer exceptions (ADR 0015); without it the build fails here.
COPY global.json Directory.Build.props Directory.Packages.props BannedSymbols.txt .editorconfig ./
COPY src/Yalfan.Domain/Yalfan.Domain.csproj src/Yalfan.Domain/
COPY src/Yalfan.Application/Yalfan.Application.csproj src/Yalfan.Application/
COPY src/Yalfan.Infrastructure/Yalfan.Infrastructure.csproj src/Yalfan.Infrastructure/
COPY src/Yalfan.Api/Yalfan.Api.csproj src/Yalfan.Api/
RUN dotnet restore src/Yalfan.Api/Yalfan.Api.csproj

COPY src/ src/
RUN dotnet publish src/Yalfan.Api/Yalfan.Api.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .

# The bags' photos (ADR 0067): a volume mounted here takes its owner from this folder, so the API,
# which is not root, may write it.
RUN mkdir /photos && chown $APP_UID /photos

# The base image provides a non-root user and listens on 8080.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Yalfan.Api.dll"]
