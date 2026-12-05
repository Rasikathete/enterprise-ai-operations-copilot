FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY backend-dotnet/EnterpriseAI.Api/EnterpriseAI.Api.csproj EnterpriseAI.Api/
RUN dotnet restore EnterpriseAI.Api/EnterpriseAI.Api.csproj
COPY backend-dotnet/EnterpriseAI.Api/ EnterpriseAI.Api/
RUN dotnet publish EnterpriseAI.Api/EnterpriseAI.Api.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "EnterpriseAI.Api.dll"]
