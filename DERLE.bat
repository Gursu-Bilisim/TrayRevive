@echo off
chcp 65001 >nul
title TrayRevive - Derleme
echo Derleniyor...
dotnet build -c Release
if errorlevel 1 (
    echo.
    echo Derleme basarisiz. .NET 10 SDK kurulu mu kontrol et: dotnet --version
    pause
    exit /b 1
)
echo.
echo Tamam. Cikti: bin\Release\net10.0-windows\TrayRevive.exe
pause
