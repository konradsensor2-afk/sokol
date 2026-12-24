#!/bin/bash
# Instalator w Wine (to NIE jest prawdziwy Windows): stara wersja -> aktualizacja -> odinstalowanie. Użycie: testy/instalator.sh stary.exe nowy.exe
set -u; [ "${CZYSTE:-}" = 1 ] || exec env -i CZYSTE=1 PATH="$PATH" TMPDIR="${TMPDIR:-/tmp}" LANG=C.UTF-8 bash "$0" "$@"
unset WINEPREFIX; export HOME="$(mktemp -d "${TMPDIR:-/tmp}/wine.XXXX")" WINEDEBUG=-all WINEDLLOVERRIDES="mscoree=;mshtml="; zle=0
spr(){ if eval "$1"; then echo "OK    $2"; else echo "BŁĄD  $2"; zle=1; fi; }
# czyste środowisko (env -i): Wine z Ubuntu 24.04 wywala się przy części zmiennych środowiskowych
X="xvfb-run -a"; timeout 90 $X wineboot -i >/dev/null 2>&1; wine reg add 'HKCU\Software\Wine' /v Version /d win10 /f >/dev/null 2>&1; wineserver -w
L=$(ls -d "$HOME/.wine"/drive_c/users/*/AppData/Local | grep -v Public | head -1); P="$L/Programs/SokolCCTVG"; K='HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\SokolCCTVG'; [ -n "$L" ] || { echo "BŁĄD  Wine nie wystartowało, test instalatora się nie odbył"; exit 2; }
ver(){ wine reg query "$K" /v DisplayVersion 2>/dev/null | tr -d '\r' | awk '/DisplayVersion/{print $3}'; }
timeout 60 $X wine "$1" /S; wineserver -w; spr '[ -f "$P/Sokol.exe" ]' "stara wersja zainstalowana: $(ver)"
mkdir -p "$L/SokolCCTVG/dane"; echo akcja > "$L/SokolCCTVG/dane/dziennik.txt"
timeout 60 $X wine "$2" /S; wineserver -w; spr '[ "$(ver)" = 1.6.0 ]' "aktualizacja w tym samym miejscu, wersja: $(ver)"
spr '[ -f "$P/web/dodatki.js" ] && cmp -s "$P/server/Sokol.Server.dll" wynik/windows/pliki/server/Sokol.Server.dll && cmp -s "$P/Sokol.exe" wynik/windows/pliki/Sokol.exe' "nowe pliki na miejscu"
spr '[ -z "$(diff <(cd "$P"; find . -type f | grep -v Odinstaluj | sort) <(cd wynik/windows/pliki; find . -type f | sort))" ]' "nie ma śmieci po starej wersji"
spr '[ -f "$L/SokolCCTVG/dane/dziennik.txt" ]' "dane akcji przetrwały aktualizację"
timeout 60 $X wine "$P/Odinstaluj.exe" /S; sleep 3; wineserver -w; spr '[ ! -e "$P/Sokol.exe" ] && [ -z "$(ver)" ]' "odinstalowanie usuwa program i wpis"
spr '[ -f "$L/SokolCCTVG/dane/dziennik.txt" ]' "dane akcji przetrwały odinstalowanie"
echo "$([ $zle = 0 ] && echo ZALICZONY || echo NIEZALICZONY) instalator"; exit $zle
