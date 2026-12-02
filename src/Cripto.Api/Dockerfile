# Build context: repository root (see docker-compose.yml).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Cripto.Api/Cripto.Api.csproj src/Cripto.Api/
RUN dotnet restore src/Cripto.Api/Cripto.Api.csproj
COPY src/Cripto.Api/ src/Cripto.Api/
RUN dotnet publish src/Cripto.Api/Cripto.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Cripto.Api.dll"]
