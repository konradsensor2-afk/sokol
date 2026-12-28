# Sokół G-Force i Sokół CCTVG
Pisz do Konrada po polsku, krótko i prosto. Najpierw pokaż wygląd, potem kod.

- Kod odtworzono z wydanych plików. Dekompilator robi błędy (blokady, pętle), dlatego po zmianach w Javie porównaj APK z wydanym: `testy/porownanie/Porownaj.java`, oraz uruchom `python3 testy/blokady.py`.
- `cctvg/android`, `gforce/android` – telefony. `cctvg/windows/{serwer,okno,web,instalator}` – sztab. `gforce/windows/{pulpit,usluga,wspolne,instalator}` – sztab G-Force (WPF + usługa .NET 10), odtworzony z wydania 1.0.0. `lib` = gotowe pliki 32-bitowe: sqlite3.dll 3.55.0 (NuGet SourceGear.sqlite3) i FFmpeg 7.1.1 (konfiguracja w LICENCJE.txt).
- G-Force: `./buduj-gforce.sh [instalator]`. Zawsze 32 bity: funkcje sqlite3 muszą mieć `CallingConvention.Cdecl`, rozmiary struktur licz z `IntPtr.Size`, ścieżki obcych procesów nie z `MainModule`. Wersja w dwóch plikach `Properties/AssemblyInfo.cs`.
- Test serwera G-Force: `dotnet build gforce/windows/usluga -p:RID=linux-x64 -o KATALOG`, potem `node testy/serwer-gforce.test.js KATALOG/SokolGForce.Usluga.dll [stary.dll]`.
- Budowanie: `./buduj-apk.sh cctvg|gforce`, `./buduj-windows.sh` (same pliki). Instalator: `./buduj-windows.sh instalator` – TYLKO gdy Konrad da znak. Wyniki w `wynik/`.
- Aktualizacje: Sokół sam nic nie pobiera, tylko woła CCTVG Upgradera. Umowa jest w `UPGRADER.md`. W trakcie akcji i przy niepotwierdzonym SOS żadnych aktualizacji.
- Radio MeshCore: `wspolne/MeshCore.cs` dla obu sztabów (protokół Companion). Testy z udawanym radiem: `node testy/radio.test.js`, `node testy/radio-gforce.test.js KATALOG/SokolGForce.Usluga.dll`. Kluczem kanału rządzi radio. Niczego nie potwierdzaj przez radio automatycznie: ranny ma wiedzieć, że SOS przeczytał człowiek.
- Podpis Windows: `narzedzia/podpisz.sh` (wołają go skrypty budujące; potrzebny `osslsigncode`). Klucz w `~/klucz-podpisu-sokol`, nigdy w repo ani w instalatorze. Certyfikatu nie dodawaj do zaufanych na cudzych komputerach.
- Strażnik ratowników: `wspolne/Straz.cs` i `wspolne/Pokrycie.cs` dla obu sztabów. Testy: `dotnet run --project testy/straz` (symulowany zegar), `node testy/nowosci.test.js`, `node testy/nowosci-gforce.test.js KATALOG/SokolGForce.Usluga.dll`. Program sam niczego nie odhacza. W G-Force ślady czytaj przyrostowo (`Doczytaj`), nie całe z bazy.
- Wirtualny telefon: cała aplikacja (Activity, usługi, SQLite) w Robolectric + ekran w Chromium, Android 9 i 16. To nie jest prawdziwy telefon. `ROBO=katalog SERWER=wynik/testy/serwer node testy/telefon.test.js zrzuty 36`, tak samo `telefon-awarie.test.js` i `telefon-gforce.test.js` (28 albo 36). `ROBO` = `lib/` z bibliotekami z `testy/telefon/pom.xml` oraz obrazy Androida dla Robolectric.
- Serwer: odpowiedzi JSON zawsze przez `Odp.Json(...)` pod blokadą, nigdy `Results.Json/Ok(new ...)` – inaczej panel dostaje urwane dane.
- Dwa zestawy `uruchom.sh` naraz: `PORT` co najmniej 3000 od siebie (serwer bierze też port +1000).
- Testy: `testy/uruchom.sh [scenariusz]` (telefon + serwer w złych warunkach), `testy/okno.sh` (Sokol.exe w Mono), `node testy/panel.test.js`, `testy/gforce/TestGForce.java` (kopiuje `Siec.java` do swojego pakietu, wymaga json.jar), `testy/instalator.sh` (Wine; w kontenerze Ubuntu 24.04 Wine się nie uruchamia).
- Od V12 (12.0.0) Android ma nowy klucz podpisu, który trzyma Konrad. Każde APK do `gforce/wydane` razem z opisem: `python3 narzedzia/opis-apk.py plik.apk`. Nazwa widoczna dla ludzi: „Sokół G-Force V12”.
- Test bez NuGet: okna da się skompilować Roslynem z bibliotekami WPF wyjętymi z dowolnego wydanego instalatora.
- Bez oryginalnego klucza APK nie zaktualizuje zainstalowanej aplikacji. Do instalatora trafia ostatni wydany APK z `cctvg/wydane`.
- Klucze, hasła i tokeny nigdy nie trafiają do repozytorium ani do instalatora. Ten kod nie trafia do publicznych repozytoriów.
- Bez wyraźnej zgody: żadnych zmian w bazie licencji, wdrożeń ani wysyłania do klientów.
- Zawsze pisz wprost, co sprawdzono na prawdziwym Windows i telefonie, a czego nie.
- Film, zdjęcia i certyfikat instalatora: `gforce/windows/materialy`. Nowa wersja = `node narzedzia/materialy.js "data"`. Nazwy plików bez polskich liter, podpisy w `zdjecia/podpisy.txt`.
- Wine 9 działa tu tylko z czystym środowiskiem: `env -i HOME=/root PATH=/usr/bin:/bin LANG=C.UTF-8 DISPLAY=… wine …`, z czcionkami w `windows/Fonts` i menedżerem okien (openbox). Okna sprawdzaj wersją 64-bitową, instalację 32-bitową przez `/S`.
- Instalator bez NuGet: `narzedzia/bez-nuget/buduj.sh STARY-INSTALATOR.exe`.
