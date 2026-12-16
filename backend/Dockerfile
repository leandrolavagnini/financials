FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Financials.Domain/Financials.Domain.csproj src/Financials.Domain/
COPY src/Financials.Application/Financials.Application.csproj src/Financials.Application/
COPY src/Financials.Infrastructure/Financials.Infrastructure.csproj src/Financials.Infrastructure/
COPY src/Financials.Api/Financials.Api.csproj src/Financials.Api/
RUN dotnet restore src/Financials.Api/Financials.Api.csproj
COPY src/ src/
RUN dotnet publish src/Financials.Api/Financials.Api.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
RUN mkdir -p /app/logs /app/keys && chown $APP_UID /app/logs /app/keys
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Financials.Api.dll"]
