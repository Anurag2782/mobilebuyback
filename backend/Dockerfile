# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/MobileBuyback.Api/MobileBuyback.Api.csproj src/MobileBuyback.Api/
RUN dotnet restore src/MobileBuyback.Api/MobileBuyback.Api.csproj
COPY src/ src/
RUN dotnet publish src/MobileBuyback.Api/MobileBuyback.Api.csproj -c Release -o /out --no-restore /p:UseAppHost=false

# ---- run ----
# ---- run ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

# Required native GSSAPI/Kerberos runtime library
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_EnableDiagnostics=0
COPY --from=build /out .
# Photos live here; compose mounts a persistent volume on this folder. "app" is the non-root user built into the image.
RUN mkdir -p /app/uploads && chown -R app:app /app/uploads
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "MobileBuyback.Api.dll"]
