FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore ./CashDeskServer.Api/CashDeskServer.Api.csproj
RUN dotnet publish ./CashDeskServer.Api/CashDeskServer.Api.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "CashDeskServer.Api.dll"]
