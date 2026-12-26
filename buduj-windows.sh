#!/bin/bash
# Buduje pliki sztabu CCTVG dla Windows. Działa na Linuksie. Użycie: ./buduj-windows.sh              – same pliki programu
#                                                                    ./buduj-windows.sh instalator   – także instalator (tylko gdy Konrad da znak)
# APK w instalatorze: env APK=plik.apk (musi mieć ORYGINALNY podpis), inaczej ostatni wydany z cctvg/wydane.
set -e; cd "$(dirname "$0")"; W=cctvg/windows; P=wynik/windows/pliki
WERSJA=$(sed -n 's/.*Nr = "\([0-9.]*\)".*/\1/p' $W/serwer/Sokol/Wersja.cs)
APK=${APK:-$(ls cctvg/wydane/sokol-*.apk | sort -V | tail -1)}
mkdir -p $P; find $P -type f -delete; find $P -mindepth 1 -type d -empty -delete
dotnet build $W/serwer -c Release -p:UseAppHost=false -p:DebugType=none -o wynik/windows/serwer 2>&1 | grep -E ' error |rror\(s\)' | sort -u
dotnet build $W/okno -c Release -o wynik/windows/okno 2>&1 | grep -E ' error |rror\(s\)' | sort -u
mkdir -p $P/server; cp wynik/windows/serwer/Sokol.Server.{dll,deps.json,runtimeconfig.json} $P/server/; cp "$APK" $P/server/sokol.apk
# port COM radia MeshCore: potrzebna jest odmiana dla Windows
cp wynik/windows/serwer/System.IO.Ports.dll $P/server/; mkdir -p $P/server/runtimes/win/lib/net10.0; cp wynik/windows/serwer/runtimes/win/lib/net10.0/System.IO.Ports.dll $P/server/runtimes/win/lib/net10.0/
SDK=${ANDROID_HOME:-/opt/android-sdk}; "$(ls -d $SDK/build-tools/* | tail -1)/aapt2" dump badging "$APK" | sed -n "s/.*versionName='\([^']*\)'.*/\1/p" | head -1 > $P/server/sokol-wersja.txt
cp wynik/windows/okno/Sokol.exe wynik/windows/okno/Sokol.exe.config $W/lib/* $P/; mkdir -p $P/web; cp -r $W/web/. $P/web/
dotnet build $W/aktualizator -c Release -o wynik/windows/aktualizator 2>&1 | grep -E ' error |rror\(s\)' | sort -u
NAZWA="SOKÓŁ CCTVG" narzedzia/podpisz.sh $P/Sokol.exe $P/server/Sokol.Server.dll
[ "$1" = instalator ] || { echo "Pliki programu: $P. Instalatora nie robię – uruchom: ./buduj-windows.sh instalator"; exit 0; }
(cd $W/instalator && makensis -V2 -DWERSJA=$WERSJA -DPLIKI="$OLDPWD/$P" -DAKTUALIZATOR="$OLDPWD/wynik/windows/aktualizator/CCTVG Programy.exe" -DWERSJA_PROGRAMOW=$(sed -n 's/.*AssemblyFileVersion("\([0-9.]*\)").*/\1/p' ../aktualizator/Program.cs) -DWYNIK="$OLDPWD/wynik/windows/SOKOL-CCTVG-Instalator-$WERSJA.exe" sokol.nsi)
# kontrola: w instalatorze ma być dokładnie to, co ma trafić na dysk, i komplet plików z ostatniej wydanej wersji
E="wynik/windows/SOKOL-CCTVG-Instalator-$WERSJA.exe"; NAZWA="Instalator SOKÓŁ CCTVG" narzedzia/podpisz.sh "$E"; T=$(mktemp -d); 7z x -y -o"$T" "$E" > /dev/null
narzedzia/podpisz.sh --sprawdz "$E" "$T/Sokol.exe" "$T/Odinstaluj.exe" "$T/server/Sokol.Server.dll"
R=$(diff -r "$T" $P | grep -v 'PLUGINSDIR\|Odinstaluj.exe\|LOCALAPPDATA' || true); [ -z "$R" ] || { echo "BŁĄD: instalator różni się od plików programu:"; echo "$R"; exit 1; }
for f in Sokol.exe web/index.html web/assets web/tel/index.html server/Sokol.Server.dll server/sokol.apk; do [ -e "$T/$f" ] || { echo "BŁĄD: w instalatorze brakuje $f"; exit 1; }; done
ls -la wynik/windows/*.exe; echo "APK w środku: $(cat $P/server/sokol-wersja.txt)"
