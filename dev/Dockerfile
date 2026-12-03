FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY src/ src/
COPY samples/ samples/
RUN dotnet publish src/DatabaseFeeder.WebApp/DatabaseFeeder.WebApp.csproj -c Release -o /app
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "DatabaseFeeder.WebApp.dll"]

