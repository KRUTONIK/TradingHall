FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore "CashDeskEmailService.Api/CashDeskEmailService.Api.csproj"
RUN dotnet publish "CashDeskEmailService.Api/CashDeskEmailService.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "CashDeskEmailService.Api.dll"]
