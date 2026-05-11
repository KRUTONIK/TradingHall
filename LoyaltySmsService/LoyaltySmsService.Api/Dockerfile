FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore "LoyaltySmsService.Api/LoyaltySmsService.Api.csproj"
RUN dotnet publish "LoyaltySmsService.Api/LoyaltySmsService.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "LoyaltySmsService.Api.dll"]
