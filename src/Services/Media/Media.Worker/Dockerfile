# Build from the repository root:
#   docker build -f src/Services/Media/Media.Worker/Dockerfile -t media-worker .

# Not chiseled: ffmpeg comes from the packages of the distribution. The tests of the conversion use this stage.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble AS ffmpeg
RUN apt-get update \
    && apt-get install -y --no-install-recommends ffmpeg \
    && rm -rf /var/lib/apt/lists/*

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/Services/Media/Media.Worker/Media.Worker.csproj -c Release -o /app /p:OpenApiGenerateDocuments=false

FROM ffmpeg AS runtime
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Media.Worker.dll"]
