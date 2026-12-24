#!/bin/bash
# Testy terenowe: prawdziwy rdzeń telefonu i prawdziwy serwer sztabu w złych warunkach.
# Użycie: testy/uruchom.sh [scenariusz...]      STARE=plik.jar  – klasy z innego wydania zamiast bieżącego kodu
cd "$(dirname "$0")/.." || exit 1
unset JAVA_TOOL_OPTIONS _JAVA_OPTIONS
SER=${SERWER:-wynik/testy/serwer}; KL=wynik/testy/klasy${STARE:+-stare}; mkdir -p "$KL"
[ -n "$SERWER" ] || dotnet build cctvg/windows/serwer -c Release -o "$SER" 2>&1 | grep -E ' error |rror\(s\)' | sort -u
if [ -n "$STARE" ]; then javac -nowarn -encoding UTF-8 -cp "$STARE" -d "$KL" testy/symulacja/*.java testy/symulacja/pl/cctvg/sokol/core/System.java; CP="$KL:$STARE"
else javac -nowarn -encoding UTF-8 -d "$KL" testy/symulacja/*.java testy/symulacja/pl/cctvg/sokol/core/System.java cctvg/android/java/pl/cctvg/sokol/core/*.java 2>&1 | grep -v ^Note; CP="$KL"; fi
WSZ=${*:-pogodnie burza sniezyca zaklocenia powodz zegar koniec zapas film sosproby tlum wyscig podszyty}
W=$(mktemp -d "${TMPDIR:-/tmp}/sokol-testy.XXXX"); n=0; P=${PORT:-21000}
for s in $WSZ; do n=$((n+10)); timeout 100 java -Dstdout.encoding=UTF-8 ${STARE:+-XX:+UnlockDiagnosticVMOptions -XX:-BytecodeVerificationRemote} -cp "$CP" Symulacja "$s" "$SER/Sokol.Server.dll" "$W/$s" $((P+n)) > "$W/$s.txt" 2>&1 & [ $((n/10 % 3)) = 0 ] && wait; done; wait
for s in $WSZ; do echo "=== $s"; cat "$W/$s.txt"; done; echo; zle=0
for s in $WSZ; do t=$(grep ZALICZONY "$W/$s.txt" || echo "NIEZALICZONY $s: przerwany"); echo "$t"; case "$t" in NIE*) zle=1;; esac; done
echo "Pliki: $W"; exit $zle
