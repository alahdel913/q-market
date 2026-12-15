# Q Market API - صورة Docker
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/QMarket.Api/QMarket.Api.csproj src/QMarket.Api/
RUN dotnet restore src/QMarket.Api/QMarket.Api.csproj
COPY src/QMarket.Api/ src/QMarket.Api/
RUN dotnet publish src/QMarket.Api/QMarket.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "QMarket.Api.dll"]
