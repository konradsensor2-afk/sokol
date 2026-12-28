#!/usr/bin/env bash
# Buduje APK bez Gradle: ./buduj-apk.sh cctvg|gforce
# Podpis: SOKOL_KEYSTORE, SOKOL_ALIAS, SOKOL_HASLO_PLIK (plik z hasłem). Bez nich: klucz testowy.
set -euo pipefail
R="$(cd "$(dirname "$0")" && pwd)"; A="${1:?podaj cctvg albo gforce}"
SDK="${ANDROID_HOME:-/opt/android-sdk}"; BT="$SDK/build-tools/android-16"; JAR="$SDK/platforms/android-36/android.jar"
[ -x "$BT/aapt2" ] || { BT="$(ls -d "$SDK"/build-tools/* | tail -1)"; }
P="$R/$A/android"; W="$R/wynik/$A"; mkdir -p "$R/wynik"; T="$(mktemp -d)"; mkdir -p "$T"/{gen,cls,dex} "$W"
"$BT/aapt2" compile --dir "$P/res" -o "$T/res.zip"
"$BT/aapt2" link -I "$JAR" --manifest "$P/AndroidManifest.xml" -A "$P/assets" --java "$T/gen" \
  --min-sdk-version 26 --target-sdk-version 36 -o "$T/u.apk" "$T/res.zip"
LIBS=(); for j in "$P"/lib/*.jar; do [ -e "$j" ] && LIBS+=("$j"); done
CP="$JAR"; for j in "${LIBS[@]:-}"; do [ -n "$j" ] && CP="$CP:$j"; done
find "$P/java" "$T/gen" -name '*.java' > "$T/src"
javac -nowarn -encoding UTF-8 -source 17 -target 17 -cp "$CP" -d "$T/cls" @"$T/src"
find "$T/cls" -name '*.class' > "$T/kl"
"$BT/d8" --release --min-api 26 --lib "$JAR" --output "$T/dex" @"$T/kl" ${LIBS[@]+"${LIBS[@]}"}
(cd "$T/dex" && zip -q "$T/u.apk" classes*.dex)
"$BT/zipalign" -f -p 4 "$T/u.apk" "$T/a.apk"
if [ -n "${SOKOL_KEYSTORE:-}" ]; then
  O="$W/$A.apk"; "$BT/apksigner" sign --ks "$SOKOL_KEYSTORE" --ks-key-alias "$SOKOL_ALIAS" --ks-pass "file:$SOKOL_HASLO_PLIK" --out "$O" "$T/a.apk"
else
  K="$R/wynik/test.keystore"; [ -f "$K" ] || keytool -genkeypair -keystore "$K" -storepass testowy -alias test -keyalg RSA -keysize 2048 -validity 3650 -dname "CN=Konrad Szewc - CCTVG,O=CCTVG,C=PL" 2>/dev/null
  O="$W/$A-TEST.apk"; "$BT/apksigner" sign --ks "$K" --ks-pass pass:testowy --out "$O" "$T/a.apk"
  echo "UWAGA: podpis testowy – ten plik nie zainstaluje się na wydanej wersji."
fi
"$BT/apksigner" verify "$O" && "$BT/aapt2" dump badging "$O" | head -1; ls -l "$O"
