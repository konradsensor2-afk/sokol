#!/bin/bash
# Buduje sztab G-Force dla Windows, w całości 32-bitowy. Działa na Linuksie. ./buduj-gforce.sh – pliki, ./buduj-gforce.sh instalator – także instalator (gdy Konrad da znak)
# APK w środku: env APK=plik.apk (musi mieć ORYGINALNY podpis), inaczej ostatni wydany z gforce/wydane.
set -e; cd "$(dirname "$0")"; W=gforce/windows; B=wynik/gforce; P=$B/pliki
WERSJA=$(sed -n 's/.*AssemblyInformationalVersion("\([0-9.]*\)").*/\1/p' $W/pulpit/Properties/AssemblyInfo.cs)
[ "$WERSJA" = "$(sed -n 's/.*AssemblyInformationalVersion("\([0-9.]*\)").*/\1/p' $W/usluga/Properties/AssemblyInfo.cs)" ] || { echo "BŁĄD: różne wersje pulpitu i usługi"; exit 1; }
APK=${APK:-$(ls gforce/wydane/*.apk | sort -V | tail -1)}
for k in pliki pulpit usluga; do mkdir -p $B/$k; find $B/$k -mindepth 1 -delete; done
for k in pulpit usluga; do dotnet publish $W/$k -c Release -o $B/$k > $B/$k.txt 2>&1 || { grep -E 'error' $B/$k.txt | sort -u; exit 1; } & done; wait %1; wait %2
dotnet build cctvg/windows/aktualizator -c Release -o wynik/windows/aktualizator 2>&1 | grep -E ' error ' | sort -u || true
# pliki wspólne biorą się z pulpitu: tam WindowsBase.dll jest pełny, w usłudze tylko odsyłacz
cp -r $B/usluga/. $P/; cp -r $B/pulpit/. $P/; rm -f $P/web.config $P/*.pdb
cp $W/lib/* $W/LICENCJE.txt $P/; cp "$APK" $P/SOKOL-G-FORCE.apk; cp "${APK%.apk}.json" $P/SOKOL-G-FORCE.json # opis: po nim telefony poznają nowszą wersję
cp -r $W/materialy $P/ # film, zdjęcia, certyfikat
mkdir -p $P/aktualizator; cp "wynik/windows/aktualizator/CCTVG Programy.exe" cctvg/windows/aktualizator/zespol.json $P/aktualizator/
python3 -I narzedzia/pe32.py $P SokolGForce.exe SokolGForce.Usluga.exe
# podpis dopiero po pe32.py, bo ono zmienia nagłówek programów
NAZWA="SOKÓŁ G-Force" narzedzia/podpisz.sh $P/SokolGForce.exe $P/SokolGForce.dll $P/SokolGForce.Usluga.exe $P/SokolGForce.Usluga.dll
[ "$1" = instalator ] || { echo "Pliki: $P, wersja $WERSJA"; exit 0; }
E="$PWD/$B/SOKOL-GForce-Instalator-$WERSJA.exe"
(cd $W/instalator && makensis -V2 -DWERSJA=$WERSJA -DPLIKI="$OLDPWD/$P" -DWYNIK="$E" gforce.nsi)
NAZWA="Instalator SOKÓŁ G-Force" narzedzia/podpisz.sh "$E"
T=$(mktemp -d); 7z x -y -o"$T" "$E" > /dev/null; narzedzia/podpisz.sh --sprawdz "$E" "$T/\$PLUGINSDIR/pakiet/"SokolGForce{,.Usluga}.{exe,dll}; diff -r "$T/\$PLUGINSDIR/pakiet" $P || { echo "BŁĄD: instalator różni się od plików programu"; exit 1; }; rm -r "$T"
ls -la "$E"
