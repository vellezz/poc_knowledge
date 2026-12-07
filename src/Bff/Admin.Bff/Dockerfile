# Build from the repository root:
#   docker build -f src/Bff/Admin.Bff/Dockerfile -t admin-bff .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/Bff/Admin.Bff/Admin.Bff.csproj -c Release -o /app /p:OpenApiGenerateDocuments=false

# Runtime: chiseled image (no shell, non-root user), "extra" variant with ICU and tzdata, the same as the services.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS runtime
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Admin.Bff.dll"]
