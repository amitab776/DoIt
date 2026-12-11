FROM mcr.microsoft.com/dotnet/sdk:8.0-alpine AS build
WORKDIR /src

COPY global.json ./
COPY Server/NuGet.config Server/
COPY Server/Directory.Build.props Server/
COPY Server/DoIt.sln Server/
COPY Server/src/DoIt.Domain/DoIt.Domain.csproj Server/src/DoIt.Domain/
COPY Server/src/DoIt.Application/DoIt.Application.csproj Server/src/DoIt.Application/
COPY Server/src/DoIt.Infrastructure/DoIt.Infrastructure.csproj Server/src/DoIt.Infrastructure/
COPY Server/src/DoIt.Api/DoIt.Api.csproj Server/src/DoIt.Api/

RUN dotnet restore Server/src/DoIt.Api/DoIt.Api.csproj

COPY Server/src/ Server/src/
RUN dotnet publish Server/src/DoIt.Api/DoIt.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0-alpine AS runtime
WORKDIR /app

# Install icu-libs so .NET 8 globalization and IANA TimeZoneInfo IDs work in Alpine
RUN apk add --no-cache icu-libs tzdata
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
ENV DOTNET_GCHeapHardLimit=0x16000000
ENV PORT=8080

COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} exec dotnet DoIt.Api.dll"]
