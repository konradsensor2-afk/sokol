#!/bin/bash
# Buduje instalator sztabu CCTVG dla Windows. Działa na Linuksie. Użycie: ./buduj-windows.sh
# APK w instalatorze: env APK=plik.apk (musi mieć ORYGINALNY podpis), inaczej ostatni wydany z cctvg/wydane.
set -e; cd "$(dirname "$0")"; W=cctvg/windows; P=wynik/windows/pliki
WERSJA=$(sed -n 's/.*Nr = "\([0-9.]*\)".*/\1/p' $W/serwer/Sokol/Wersja.cs)
APK=${APK:-$(ls cctvg/wydane/sokol-*.apk | sort -V | tail -1)}
mkdir -p $P; find $P -type f -delete
dotnet build $W/serwer -c Release -p:UseAppHost=false -p:DebugType=none -o wynik/windows/serwer 2>&1 | grep -E ' error |rror\(s\)' | sort -u
dotnet build $W/okno -c Release -o wynik/windows/okno 2>&1 | grep -E ' error |rror\(s\)' | sort -u
mkdir -p $P/server; cp wynik/windows/serwer/Sokol.Server.{dll,deps.json,runtimeconfig.json} $P/server/; cp "$APK" $P/server/sokol.apk
SDK=${ANDROID_HOME:-/opt/android-sdk}; "$(ls -d $SDK/build-tools/* | tail -1)/aapt2" dump badging "$APK" | sed -n "s/.*versionName='\([^']*\)'.*/\1/p" | head -1 > $P/server/sokol-wersja.txt
cp wynik/windows/okno/Sokol.exe wynik/windows/okno/Sokol.exe.config $W/lib/* $P/; cp -r $W/web $P/web
(cd $W/instalator && makensis -V2 -DWERSJA=$WERSJA -DPLIKI="$OLDPWD/$P" -DWYNIK="$OLDPWD/wynik/windows/SOKOL-CCTVG-Instalator-$WERSJA.exe" sokol.nsi)
ls -la wynik/windows/*.exe; echo "APK w środku: $(cat $P/server/sokol-wersja.txt)"
