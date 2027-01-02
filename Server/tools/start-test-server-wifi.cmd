@echo off
rem Local server that phones and other computers on the same Wi-Fi can reach too. For testing only.
title Nature Paradise Server TES - Wi-Fi
cd /d "%~dp0..\.."
netstat -ano | findstr /r /c:":5080 .*LISTENING" >nul
if not errorlevel 1 (
    echo Port 5080 sedang dipakai. Tutup dulu jendela server yang lama, lalu buka file ini lagi.
    pause >nul
    exit /b
)
echo Ketik alamat ini di kolom server pada layar masuk game (HP dan komputer harus satu Wi-Fi):
for /f "tokens=2 delims=:" %%a in ('ipconfig ^| findstr /c:"IPv4"') do for %%b in (%%a) do echo     http://%%b:5080
echo Di komputer ini sendiri: http://localhost:5080
echo Kalau Windows bertanya soal firewall, izinkan hanya untuk jaringan Private.
echo.
:run
dotnet run --project Server\src\NatureParadise.Api -- --urls http://0.0.0.0:5080
echo.
echo [%date% %time%] Server berhenti. Menyala lagi dalam 5 detik. Tutup jendela ini untuk mematikan.
timeout /t 5 >nul
goto run
