#!/bin/bash
# Podpis cyfrowy programów Windows: „Adam Burdzy - wykonawca CCTVG”. Użycie: narzedzia/podpisz.sh plik.exe [plik.dll ...]
# Klucz: katalog SOKOL_PODPIS (domyślnie ~/klucz-podpisu-sokol): podpis.key, podpis.crt. NIGDY w repozytorium ani w instalatorze.
# Nowy klucz: narzedzia/podpisz.sh --nowy-klucz. To certyfikat własny, bez urzędu: Windows pokazuje nazwisko we właściwościach pliku, ale nie ufa mu sam z siebie.
set -e
if [ "${CCTVG_UNSIGNED_BUILD:-0}" = 1 ]; then echo "Unsigned Windows build; signing deferred"; exit 0; fi
K=${SOKOL_PODPIS:-$HOME/klucz-podpisu-sokol}
if [ "$1" = --nowy-klucz ]; then
  [ ! -e "$K/podpis.key" ] || { echo "Klucz już jest: $K"; exit 1; }
  umask 077; mkdir -p "$K"
  openssl req -x509 -newkey rsa:3072 -sha256 -nodes -days 3650 -utf8 -subj "/CN=Adam Burdzy - wykonawca CCTVG/C=PL" -addext "basicConstraints=critical,CA:FALSE" -addext "keyUsage=critical,digitalSignature" -addext "extendedKeyUsage=critical,codeSigning" -keyout "$K/podpis.key" -out "$K/podpis.crt" 2>/dev/null
  openssl x509 -in "$K/podpis.crt" -noout -subject -enddate -fingerprint -sha256; exit 0
fi
[ -f "$K/podpis.key" ] || { echo "BŁĄD: brak klucza podpisu w $K (narzedzia/podpisz.sh --nowy-klucz)"; exit 1; }
sprawdz() { osslsigncode verify -CAfile "$K/podpis.crt" -in "$1" 2>&1 | grep "^Signature verification: ok" > /dev/null || { echo "BŁĄD: zły podpis $1"; exit 1; }; }
if [ "$1" = --sprawdz ]; then shift; for f in "$@"; do sprawdz "$f"; done; echo "Podpisy dobre: $#"; exit 0; fi
for f in "$@"; do
  osslsigncode sign -h sha256 -certs "$K/podpis.crt" -key "$K/podpis.key" -n "${NAZWA:-SOKÓŁ}" -in "$f" -out "$f.podpisany" > /dev/null || { echo "BŁĄD: nie podpisano $f"; exit 1; }
  cat "$f.podpisany" > "$f"; rm "$f.podpisany"
  sprawdz "$f"
done
echo "Podpisane: $#"
