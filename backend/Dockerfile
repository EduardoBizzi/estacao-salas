FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY CentralDeReservas.Api.csproj ./
RUN dotnet restore
COPY . .
RUN dotnet publish --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
USER ${APP_UID}
EXPOSE 8080
ENTRYPOINT ["dotnet", "CentralDeReservas.Api.dll"]
