FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Catalogio.Api/Catalogio.Api.csproj ./
RUN dotnet restore Catalogio.Api.csproj
COPY src/Catalogio.Api/ ./
RUN dotnet publish Catalogio.Api.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish ./
ARG APP_VERSION=dev
ARG VCS_REF=unknown
ENV APP_VERSION=$APP_VERSION VCS_REF=$VCS_REF
EXPOSE 8080 8081
USER $APP_UID
ENTRYPOINT ["dotnet", "Catalogio.Api.dll"]
