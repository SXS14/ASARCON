@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>&1
if errorlevel 1 (
    echo .NET 10 SDK not found. Install the Windows x64 SDK from https://dotnet.microsoft.com/download/dotnet/10.0
    echo Then open this script again.
    pause
    exit /b 1
)
echo Running source-level and mock RCON smoke tests...
dotnet run --project "tests\AsaServerControl.Tests\AsaServerControl.Tests.csproj" -c Release
if errorlevel 1 goto failed
echo.
echo Publishing ASARCON for Windows x64...
dotnet publish "src\AsaServerControl\AsaServerControl.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o "publish\win-x64"
if errorlevel 1 goto failed
echo.
echo Build complete: "%CD%\publish\win-x64\ASARCON.exe"
pause
exit /b 0
:failed
echo.
echo BUILD FAILED. Review the output for details.
pause
exit /b 1
