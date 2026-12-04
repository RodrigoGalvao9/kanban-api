FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY Kanban.Api/Kanban.Api.csproj Kanban.Api/
RUN dotnet restore Kanban.Api/Kanban.Api.csproj

COPY Kanban.Api/ Kanban.Api/
WORKDIR /src/Kanban.Api
RUN dotnet publish Kanban.Api.csproj --configuration Release --output /app/publish --no-restore
RUN dotnet tool install --global dotnet-ef --version "10.*"
ENV PATH="${PATH}:/root/.dotnet/tools"
RUN dotnet ef migrations bundle --configuration Release --output /app/efbundle

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish ./
COPY --from=build /app/efbundle ./efbundle
COPY docker-entrypoint.sh ./docker-entrypoint.sh
RUN sed -i 's/\r$//' ./docker-entrypoint.sh \
	&& chmod +x ./efbundle ./docker-entrypoint.sh \
	&& mkdir -p /app/data \
	&& chown -R ${APP_UID}:${APP_UID} /app

USER ${APP_UID}
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["/app/docker-entrypoint.sh"]
