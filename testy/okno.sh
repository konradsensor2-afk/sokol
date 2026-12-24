#!/bin/bash
# Sztab: kod uruchamiania serwera z Sokol.exe, w Mono na Linuksie (to NIE jest prawdziwy Windows). Bez budowania instalatora.
cd "$(dirname "$0")/.." || exit 1; W=cctvg/windows; T=$(mktemp -d "${TMPDIR:-/tmp}/okno.XXXX")
(dotnet build $W/okno -c Release -o wynik/okno; [ -n "$SERWER" ] || dotnet build $W/serwer -c Release -o wynik/testy/serwer) 2>&1 | grep -E ' error |rror\(s\)' | sort -u
mkdir -p "$T/p/web" "$T/dane/SokolCCTVG/dotnet"; cp wynik/okno/Sokol.exe wynik/okno/*.dll "$T/p/"; cp -r "${SERWER:-wynik/testy/serwer}" "$T/p/server"; cp -r $W/web/. "$T/p/web/"; cp "$(ls cctvg/wydane/*.apk | tail -1)" "$T/p/server/sokol.apk"
D="$(dirname "$(readlink -f "$(command -v dotnet)")")"; ln -s "$D/shared" "$T/dane/SokolCCTVG/dotnet/shared"; printf '#!/bin/sh\nunset DOTNET_ROOT\nexec %s "$@"\n' "$D/dotnet" > "$T/dane/SokolCCTVG/dotnet/dotnet.exe"; chmod +x "$T/dane/SokolCCTVG/dotnet/dotnet.exe"
mcs -nologo -out:"$T/p/Straznik.exe" testy/okno/Straznik.cs && XDG_DATA_HOME="$T/dane" LANG=C.UTF-8 timeout 100 xvfb-run -a mono "$T/p/Straznik.exe"; k=$?; [ $k = 124 ] && echo "NIEZALICZONY okno: przekroczony czas"; exit $k
