# syntax=docker/dockerfile:1
# Build from the repository root: docker compose build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY . .
RUN dotnet publish src/ProjectV.Core/ProjectV.Core.csproj -c Release -o /app/publish /p:UseAppHost=false
# Every module goes in. The core starts only those with "runsOn": "core".
RUN mkdir -p artifacts/modules \
 && for project in $(find modules -path '*/src/*.csproj' -not -path 'modules/_*'); do dotnet build "$project" -c Release || exit 1; done

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
COPY --from=build /src/artifacts/modules ./modules

# A new named volume takes over the owner of this folder.
RUN mkdir /data && chown $APP_UID /data
ENV PROJECTV_DATA=/data
VOLUME /data

USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "ProjectV.Core.dll"]
