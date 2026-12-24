# Sokół G-Force i Sokół CCTVG
Pisz do Konrada po polsku, krótko i prosto. Najpierw pokaż wygląd, potem kod.

- Kod odtworzono z wydanych plików. Dekompilator robi błędy (blokady, pętle), dlatego po zmianach w Javie porównaj APK z wydanym: `testy/porownanie/Porownaj.java`, oraz uruchom `python3 testy/blokady.py`.
- `cctvg/android`, `gforce/android` – telefony. `cctvg/windows/{serwer,okno,web,instalator}` – sztab. Sztabu G-Force dla Windows tu nie ma.
- Budowanie: `./buduj-apk.sh cctvg|gforce`, `./buduj-windows.sh`. Wyniki w `wynik/`.
- Testy: `testy/uruchom.sh [scenariusz]` (telefon + serwer w złych warunkach), `node testy/panel.test.js`, `testy/gforce/TestGForce.java` (kopiuje `Siec.java` do swojego pakietu, wymaga json.jar), `testy/instalator.sh` (Wine; w kontenerze Ubuntu 24.04 Wine się nie uruchamia).
- Bez oryginalnego klucza APK nie zaktualizuje zainstalowanej aplikacji. Do instalatora trafia ostatni wydany APK z `cctvg/wydane`.
- Klucze, hasła i tokeny nigdy nie trafiają do repozytorium ani do instalatora. Ten kod nie trafia do publicznych repozytoriów.
- Bez wyraźnej zgody: żadnych zmian w bazie licencji, wdrożeń ani wysyłania do klientów.
- Zawsze pisz wprost, co sprawdzono na prawdziwym Windows i telefonie, a czego nie.
