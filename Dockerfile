FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["DamageLogsApi/DamageLogsApi.csproj", "DamageLogsApi/"]
RUN dotnet restore "DamageLogsApi/DamageLogsApi.csproj"

COPY . .
WORKDIR "/src/DamageLogsApi"
RUN dotnet publish "DamageLogsApi.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:${PORT:-8080}
EXPOSE 8080

ENTRYPOINT ["dotnet", "DamageLogsApi.dll"]
