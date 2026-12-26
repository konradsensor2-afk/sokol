@echo off
chcp 65001 >nul
cd /d "%~dp0"
title Sokol G-Force V12 - skladanie instalatora 32-bit
where dotnet >nul 2>nul
if errorlevel 1 goto brak
dotnet --list-sdks | findstr /b "10." >nul
if errorlevel 1 goto brak
if not exist "C:\Program Files (x86)\NSIS\makensis.exe" if not exist "C:\Program Files\NSIS\makensis.exe" goto brak
dotnet run narzedzia\zrob-instalator.cs
if not errorlevel 1 explorer wynik
pause
exit /b
:brak
echo Potrzebne sa dwa darmowe programy: .NET SDK 10 (Microsoft) i NSIS.
echo Zainstalowac je teraz? Windows moze poprosic o zgode.
choice /c TN /m "T - tak, N - nie"
if errorlevel 2 exit /b
winget install --id Microsoft.DotNet.SDK.10 -e
winget install --id NSIS.NSIS -e
echo.
echo Zamknij to okno i uruchom ZROB-INSTALATOR.bat jeszcze raz.
pause
