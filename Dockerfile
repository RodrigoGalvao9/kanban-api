FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY Kanban.Api/Kanban.Api.csproj Kanban.Api/
RUN dotnet restore Kanban.Api/Kanban.Api.csproj
COPY Kanban.Api/ Kanban.Api/
RUN dotnet publish Kanban.Api/Kanban.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish ./
RUN mkdir -p /app/data && chown -R ${APP_UID}:${APP_UID} /app
USER ${APP_UID}
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "/app/Kanban.Api.dll"]