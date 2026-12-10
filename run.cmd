@echo off
cd /d "%~dp0"
set ASPNETCORE_ENVIRONMENT=Development
set DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet run --project Sloy.csproj --urls http://localhost:5180
pause
