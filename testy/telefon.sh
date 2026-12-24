#!/bin/bash
# Wirtualny telefon (Robolectric) dla testy/telefon.test.js. Użycie: testy/telefon.sh cctvg|gforce port [sdk 28|36]
# ROBO = folder z bibliotekami: lib/*.jar i sdk/android-all-instrumented-*.jar (patrz testy/telefon/pom.xml). STARE = jar z klasami wydanej wersji.
cd "$(dirname "$0")/.." || exit 1; unset JAVA_TOOL_OPTIONS _JAVA_OPTIONS
A=$1; PORT=$2; API=${3:-36}; ROBO=${ROBO:-wynik/robolectric}; SDK=${ANDROID_HOME:-/opt/android-sdk}; BT=$(ls -d "$SDK"/build-tools/* | tail -1); JAR=$SDK/platforms/android-36/android.jar; P=$PWD/$A/android
T=$(mktemp -d "${TMPDIR:-/tmp}/telefon.XXXX"); mkdir -p "$T"/{gen,app,test/com/android/tools}
[ "$A" = cctvg ] && K="pl.cctvg.sokol.MainActivity Sokol" || K="org.konradszewcctvg.gforce.Glowna Most"; set -- $K
"$BT/aapt2" compile --dir "$P/res" -o "$T/res.zip" && "$BT/aapt2" link -I "$JAR" --manifest "$P/AndroidManifest.xml" -A "$P/assets" --java "$T/gen" --min-sdk-version 26 --target-sdk-version 36 -o "$T/u.apk" "$T/res.zip" || exit 1
L=$(ls "$P"/lib/*.jar 2>/dev/null | tr '\n' ':')
if [ -n "$STARE" ]; then APP=$STARE; else javac -nowarn -encoding UTF-8 -cp "$JAR:$L" -d "$T/app" $(find "$P/java" "$T/gen" -name '*.java') 2>&1 | grep -v ^Note; APP=$T/app; fi
ROBOCP=$(ls "$ROBO"/lib/*.jar | tr '\n' ':')
javac -nowarn -encoding UTF-8 -cp "$JAR:$ROBOCP" -d "$T/test" testy/telefon/TelefonTest.java testy/symulacja/Siec.java 2>&1 | grep -v ^Note
printf 'android_merged_manifest=%s\nandroid_merged_assets=%s\nandroid_resource_apk=%s\nandroid_custom_package=%s\n' "$P/AndroidManifest.xml" "$P/assets" "$T/u.apk" "${1%.*}" > "$T/test/com/android/tools/test_config.properties"
exec java -Dstdout.encoding=UTF-8 -Dfile.encoding=UTF-8 -Drobolectric.offline=true -Drobolectric.dependency.dir="$ROBO/sdk" -Drobolectric.enabledSdks=$API -Drobolectric.logging=stdout -Djava.io.tmpdir="$T" -Dklasa=$1 -Dmost=$2 -Dport=$PORT -XX:+IgnoreUnrecognizedVMOptions ${STARE:+-XX:+UnlockDiagnosticVMOptions -XX:-BytecodeVerificationRemote} --add-opens=java.base/java.lang=ALL-UNNAMED --add-opens=java.base/java.util=ALL-UNNAMED --add-opens=java.base/java.net=ALL-UNNAMED --add-opens=java.base/java.io=ALL-UNNAMED -cp "$T/test:$APP:$L$ROBOCP$JAR" org.junit.runner.JUnitCore TelefonTest
