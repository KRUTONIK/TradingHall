FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore ./TradingHallERP.Api/TradingHallERP.Api.csproj
RUN dotnet publish ./TradingHallERP.Api/TradingHallERP.Api.csproj -c Release -o /app/publish --no-restore \
    && test -s /app/publish/TradingHallERP.Api.runtimeconfig.json

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "TradingHallERP.Api.dll"]
