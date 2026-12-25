@echo off
cd /d "%~dp0"
dotnet run --project "src\AsaServerControl\AsaServerControl.csproj"
if errorlevel 1 pause
