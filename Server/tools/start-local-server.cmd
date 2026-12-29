@echo off
rem Starts the local Nature Paradise server on http://localhost:5080 in its own window.
rem It restarts by itself after a crash and keeps running until this window is closed
rem or the computer shuts down.
title Nature Paradise Server - localhost:5080
cd /d "%~dp0..\.."

netstat -ano | findstr /r /c:":5080 .*LISTENING" >nul
if not errorlevel 1 (
    echo Server sudah berjalan di http://localhost:5080. Jendela ini boleh ditutup.
    pause >nul
    exit /b
)

:run
dotnet run --project Server\src\NatureParadise.Api
echo.
echo [%date% %time%] Server berhenti. Menyala lagi dalam 5 detik. Tutup jendela ini untuk mematikan.
timeout /t 5 >nul
goto run
