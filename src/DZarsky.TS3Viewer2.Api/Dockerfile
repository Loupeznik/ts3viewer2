FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src
COPY ["nuget.config", "./"]
COPY ["DZarsky.TS3Viewer2.Api/DZarsky.TS3Viewer2.Api.csproj", "DZarsky.TS3Viewer2.Api/"]
COPY ["DZarsky.TS3Viewer2.Core/DZarsky.TS3Viewer2.Core.csproj", "DZarsky.TS3Viewer2.Core/"]
COPY ["DZarsky.TS3Viewer2.Data/DZarsky.TS3Viewer2.Data.csproj", "DZarsky.TS3Viewer2.Data/"]
COPY ["DZarsky.TS3Viewer2.Domain/DZarsky.TS3Viewer2.Domain.csproj", "DZarsky.TS3Viewer2.Domain/"]
RUN dotnet restore "DZarsky.TS3Viewer2.Api/DZarsky.TS3Viewer2.Api.csproj"
COPY . .
RUN dotnet publish "DZarsky.TS3Viewer2.Api/DZarsky.TS3Viewer2.Api.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final
RUN apk add --no-cache libmagic && ln -s /usr/lib/libmagic.so.1 /usr/lib/libmagic-1.so
WORKDIR /app
COPY --from=build /app/publish .
RUN mkdir -p /app/data /app/logs && chown -R $APP_UID /app/data /app/logs
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ConnectionStrings__db="Data Source=/app/data/ts3viewer2.db" \
    Files__BasePath=/app/data/files
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=3s --start-period=20s --retries=5 CMD wget -qO- http://127.0.0.1:8080/health || exit 1
ENTRYPOINT ["dotnet", "DZarsky.TS3Viewer2.Api.dll"]
