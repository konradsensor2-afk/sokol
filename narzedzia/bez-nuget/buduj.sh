#!/bin/bash
# Gotowy instalator na Linuksie BEZ NuGet: pliki .NET bierze z wydanego instalatora, a bity (32 albo 64) są takie jak w nim.
# 32 bity (tak wydajemy): wydania/SOKOL-GForce-Instalator-1.1.1.exe z historii gita (git rev-list --objects --all | grep 1.1.1.exe, potem git cat-file blob).
# Użycie: narzedzia/bez-nuget/buduj.sh STARY-INSTALATOR.exe. Potrzebne: dotnet 10, nsis, p7zip, mono-devel (biblioteki .NET Framework 4.7.2 dla CCTVG Programy).
# Port szeregowy radia jest tu własny (SerialPort.cs), bo System.IO.Ports jest tylko w NuGet.
set -e; STARY=$(readlink -f "$1"); cd "$(dirname "$0")/../.."; R=$PWD; W=gforce/windows; B=$R/wynik/bez-nuget; P=$B/pliki; rm -rf "$B"; mkdir -p "$B/stare" "$B/ref" "$P"
WERSJA=$(sed -n 's/.*AssemblyInformationalVersion("\([0-9.]*\)").*/\1/p' $W/pulpit/Properties/AssemblyInfo.cs)
7z x -y -o"$B/stare" "$STARY" > /dev/null; BAZA=$(dirname "$(find "$B/stare" -name coreclr.dll)"); [ -f "$BAZA/PresentationFramework.dll" ]
BITY=64; file -b "$BAZA/coreclr.dll" | grep -q 80386 && BITY=32
echo '<configuration><packageSources><clear/></packageSources></configuration>' > "$B/NuGet.config"
for f in "$BAZA"/*.dll; do case "$(basename "$f")" in SokolGForce*) ;; *) file -b "$f" | grep -q 'Mono/.Net' && ln -s "$f" "$B/ref/" ;; esac; done
b() { dotnet build "$1" -c Release -p:BAZA="$BAZA" -p:REFY="$B/ref" -p:BaseIntermediateOutputPath="$B/obj-$2/" -p:RestoreConfigFile="$B/NuGet.config" -o "$B/$2" "${@:3}" > "$B/$2.txt" 2>&1 || { grep -E 'error' "$B/$2.txt" | sort -u | head; exit 1; }; }
b narzedzia/bez-nuget/usluga.csproj usluga; b narzedzia/bez-nuget/pulpit.csproj pulpit; b narzedzia/bez-nuget/zasoby/zasoby.csproj zasoby
A=$B/akt-zrodlo; cp -r cctvg/windows/aktualizator "$A"; sed -i '/Microsoft.NETFramework.ReferenceAssemblies/d' "$A/Aktualizator.csproj"; b "$A/Aktualizator.csproj" aktualizator -p:AutomaticallyUseReferenceAssemblyPackages=false -p:FrameworkPathOverride=/usr/lib/mono/4.7.2-api
cp -r "$BAZA/." "$P/"; rm -f "$P/SOKOL-G-FORCE.apk"
cp "$B/usluga/SokolGForce.Usluga.dll" "$B/pulpit/SokolGForce.dll" "$P/"
for k in SokolGForce SokolGForce.Usluga; do dotnet "$B/zasoby/zasoby.dll" "$P/$k.exe" "$P/$k.dll"; sed -i "s#\"$k/[0-9.]*\"#\"$k/$WERSJA\"#g" "$P/$k.deps.json"; done
sed -i 's/"System.GC.Server": true/"System.GC.Server": false/' "$P/SokolGForce.Usluga.runtimeconfig.json"
cp $W/lib/SokolGForce.Obraz.exe $W/LICENCJE.txt "$P/"
APK=$(ls gforce/wydane/*.apk | sort -V | tail -1); cp "$APK" "$P/SOKOL-G-FORCE.apk"; cp "${APK%.apk}.json" "$P/SOKOL-G-FORCE.json"
cp -r $W/materialy "$P/"; mkdir -p "$P/aktualizator"; cp "$B/aktualizator/CCTVG Programy.exe" cctvg/windows/aktualizator/zespol.json "$P/aktualizator/"
[ $BITY = 64 ] || { cp $W/lib/sqlite3.dll "$P/"; python3 -I narzedzia/pe32.py "$P" SokolGForce.exe SokolGForce.Usluga.exe; }
E=$R/wynik/Sokol-G-Force-V12-Instalator-${BITY}bit.exe
(cd $W/instalator && LC_ALL=C.UTF-8 makensis -V2 $([ $BITY = 64 ] && echo -DBITY64) -DWERSJA=$WERSJA -DPLIKI="$P" -DWYNIK="$E" gforce.nsi)
T=$(mktemp -d); 7z x -y -o"$T" "$E" > /dev/null; diff -r "$T/\$PLUGINSDIR/pakiet" "$P"; rm -rf "$T"; ls -la "$E"; sha256sum "$E"
