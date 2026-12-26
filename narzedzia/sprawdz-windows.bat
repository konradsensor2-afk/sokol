@echo off
rem Sprawdza na Twoim Windows, czy sztab G-Force sie kompiluje. Nie robi instalatora i niczego nie instaluje.
setlocal
cd /d "%~dp0.."
where dotnet >nul 2>nul || (echo Najpierw zainstaluj .NET SDK 10 ze strony https://dotnet.microsoft.com/download & pause & exit /b 1)
if not exist wynik mkdir wynik
echo Kompiluje serwer...
dotnet publish gforce\windows\usluga -c Release -o wynik\sprawdz\usluga > wynik\sprawdz.txt 2>&1
if errorlevel 1 goto blad
echo Kompiluje okna sztabu...
dotnet publish gforce\windows\pulpit -c Release -o wynik\sprawdz\pulpit >> wynik\sprawdz.txt 2>&1
if errorlevel 1 goto blad
echo GOTOWE: wszystko sie skompilowalo.
pause
exit /b 0
:blad
echo SA BLEDY. Wyslij Claude plik wynik\sprawdz.txt
findstr /c:": error" wynik\sprawdz.txt
pause
exit /b 1
