FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Sloy.csproj packages.lock.json ./
RUN dotnet restore --locked-mode
COPY . .
RUN dotnet publish -c Release --no-restore -o /app/publish /p:UseAppHost=false
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
ENV SLOY_DATA_DIR=/data
RUN mkdir -p /data /app/wwwroot/uploads && chown -R app:app /data /app/wwwroot/uploads
USER app
EXPOSE 8080
VOLUME ["/data", "/app/wwwroot/uploads"]
ENTRYPOINT ["dotnet", "Sloy.dll"]
