FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY src/DotnetRestApi/DotnetRestApi.csproj src/DotnetRestApi/
COPY src/DotnetRestApi.Business/DotnetRestApi.Business.csproj src/DotnetRestApi.Business/
COPY src/DotnetRestApi.Data/DotnetRestApi.Data.csproj src/DotnetRestApi.Data/
COPY src/DotnetRestApi.External/DotnetRestApi.External.csproj src/DotnetRestApi.External/
RUN dotnet restore src/DotnetRestApi/DotnetRestApi.csproj

COPY src/ src/
RUN dotnet publish src/DotnetRestApi/DotnetRestApi.csproj --configuration Release --no-restore --output /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish ./
USER $APP_UID
ENTRYPOINT ["dotnet", "DotnetRestApi.dll"]