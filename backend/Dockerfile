FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY backend/ backend/
COPY database/001-schema.sql database/
RUN dotnet publish backend/src/SmartRetailAI.API/SmartRetailAI.API.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out ./
ENTRYPOINT ["dotnet", "SmartRetailAI.API.dll"]
