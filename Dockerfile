# Build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/PrintHistory.Contracts/PrintHistory.Contracts.csproj src/PrintHistory.Contracts/
COPY src/PrintHistory.Api/PrintHistory.Api.csproj src/PrintHistory.Api/
RUN dotnet restore src/PrintHistory.Api
COPY src/PrintHistory.Contracts src/PrintHistory.Contracts
COPY src/PrintHistory.Api src/PrintHistory.Api
RUN dotnet publish src/PrintHistory.Api -c Release --no-restore -o /app

# Run
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "PrintHistory.Api.dll"]
