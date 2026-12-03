# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so the package layer is cached until a project file changes.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY JwtTokenWithIdentity/JwtTokenWithIdentity.csproj JwtTokenWithIdentity/
RUN dotnet restore JwtTokenWithIdentity/JwtTokenWithIdentity.csproj

COPY JwtTokenWithIdentity/ JwtTokenWithIdentity/
RUN dotnet publish JwtTokenWithIdentity/JwtTokenWithIdentity.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app

# Data protection keys (email confirmation / password reset codes) survive restarts in this volume.
RUN mkdir /keys && chown "$APP_UID" /keys
ENV DataProtection__KeysDirectory=/keys

COPY --from=build /app .

# The image ships a non-root user; never run the app as root.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "JwtTokenWithIdentity.dll"]
