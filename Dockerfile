# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/ProjectV/ProjectV.csproj src/ProjectV/
RUN dotnet restore src/ProjectV/ProjectV.csproj

COPY . .
RUN dotnet publish src/ProjectV/ProjectV.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "ProjectV.dll"]
