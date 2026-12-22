# API image. Build from the repository root: docker build -t birthday-api .
# Config (connection string, Jwt key, Google client id, ...) comes from environment variables at runtime;
# no secret is ever copied into the image (.dockerignore excludes .env).

# Stage 1: compile with the full SDK. This stage is thrown away; only its output is copied below.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# The project file first, so the package download is cached until the packages change.
COPY src/BirthdayApp/BirthdayApp.csproj src/BirthdayApp/
RUN dotnet restore src/BirthdayApp/BirthdayApp.csproj

COPY src/BirthdayApp/ src/BirthdayApp/
RUN dotnet publish src/BirthdayApp/BirthdayApp.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# Stage 2: the image that runs. Only the ASP.NET Core runtime, no SDK, no source code.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final

# curl, only for the health check below (the runtime image has no HTTP client).
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish .

# The .NET 10 images listen on http port 8080 and ship a non-root user "app".
USER $APP_UID
EXPOSE 8080

# Docker marks the container healthy/unhealthy from GET /health (B-Health: checks PostgreSQL too).
HEALTHCHECK --interval=10s --timeout=3s --start-period=20s --retries=3 \
    CMD curl -fsS http://localhost:8080/health || exit 1

# Extra arguments are passed to the app, e.g. "seed": docker compose --profile api run --rm api seed
ENTRYPOINT ["dotnet", "BirthdayApp.dll"]
