# Imagem do budgetplus.account.api. Build a partir da raiz deste repositorio.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props NuGet.config ./
COPY src/ src/

RUN dotnet restore src/budgetplus.account.api/budgetplus.account.api.csproj
RUN dotnet publish src/budgetplus.account.api/budgetplus.account.api.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production

# Roda sem root: usuario "app" (UID 1654) que a imagem aspnet ja traz; a porta 8080 nao exige privilegio.
USER $APP_UID

ENTRYPOINT ["dotnet", "budgetplus.account.api.dll"]
