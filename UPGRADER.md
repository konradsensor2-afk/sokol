# Sokół i CCTVG Upgrader – umowa
Podstawa: `CCTVG_Upgrader_architektura.md` (24.12.2026). Tu jest tylko to, co dotyczy Sokoła.

## Sokół CCTVG, Windows – gotowe po stronie Sokoła
- Kod programu: `sokol-cctvg`. Trzeba go dodać do listy programów na serwerze Upgradera.
- Wpis `C:\ProgramData\CCTVG\Upgrader\programy\sokol-cctvg.json` tworzy instalator za zgodą administratora (`Sokol.exe --zarejestruj`), a usuwa odinstalowanie (`--wyrejestruj`). Folder `programy` zmienia tylko administrator.
- Sokół woła `<Program Files (x86)>\CCTVG\Upgrader\CCTVG_Upgrader.exe --program sokol-cctvg` minutę po starcie i co 24 h oraz po kliknięciu „Aktualizacje”.
- Nie woła, gdy trwa lub jest wstrzymana akcja, gdy jest niepotwierdzony SOS albo gdy nie wiadomo (serwer nie odpowiada).

## CCTVG Programy (działający aktualizator, 25.12.2026)
- Gdy nie ma `CCTVG_Upgrader.exe`, Sokół woła `%LOCALAPPDATA%\Programs\CCTVG Programy\CCTVG Programy.exe`: w tle z `--sprawdz`, z przycisku bez parametru.
- **Sokół to osobny projekt dla firmy, nie towar w sklepie.** Nic o nim nie trafia do bazy, magazynu ani na stronę konradszewcctvg.org.
- Programy zespołu są w `%LOCALAPPDATA%\CCTVG\Programy\zespol.json`, który wgrywa instalator Sokoła. Bez tego pliku updater ich nie pokazuje.
- Bez kluczy do wpisywania. Pole `serwer` = `https://raw.githubusercontent.com/WŁAŚCICIEL/aktualizacje/main` (publiczne repozytorium), a pole `klucz` = 64 bajty (AES-256 i HMAC-SHA256).
- W publicznym repozytorium są tylko zaszyfrowane pliki: `lista.bin` i instalatory o losowych nazwach. Klucz do nich jest w `zespol.json`, czyli w instalatorze Sokoła i w prywatnym repozytorium. To świadomy wyjątek od zasady „żadnych kluczy”, za zgodą Konrada. Kto ma instalator Sokoła, może pobierać aktualizacje.
- Nowa wersja: `python3 narzedzia/wydaj.py ../aktualizacje sokol-gforce 1.3.0 plik.exe`, commit i push w `aktualizacje`. Tylko gdy Konrad da znak.
- Zmiana klucza odcina wszystkie zainstalowane kopie: trzeba im ręcznie dać nowy instalator.
- Kopia updatera z programami zespołu (1.2.0) nie aktualizuje się ze sklepu, bo wersja ze sklepu nie zna programów zespołu. Nowszą przynoszą instalatory Sokoła. Docelowo tę obsługę trzeba przenieść do głównego kodu CCTVG Programy.

## Sokół G-Force, Windows (od 1.1.0)
- Kod `sokol-gforce`, wpis `sokol-gforce.json` robi i usuwa sam instalator (`SokolGForce.exe`, klasa `Upgrader`). `"instalacja": "komputer"`: potrzebny administrator.
- Woła aktualizator tak samo jak CCTVG. O trwającą operację pyta serwer na tym komputerze: `GET /api/stan`, pole `trwa` (z sieci zawsze puste).
- Instalator: `--cicho` albo `/S` zachowuje rodzaj (główny, zapasowy, sztabowiec) i folder. Kod 0 = zrobione, inny = zmiany cofnięte. Odmawia, gdy trwa operacja.
- CCTVG Programy leży w `program\aktualizator`. Kopiuje je na konto użytkownika sam program: minutę po starcie albo po kliknięciu „Aktualizacje”.

## Co musi umieć Upgrader
1. **Instalować Sokoła na koncie zalogowanego użytkownika, bez administratora.** Sokół siedzi w `%LOCALAPPDATA%\Programs\SokolCCTVG` (pole `"instalacja": "uzytkownik"`). Instalator uruchomiony jako inny administrator trafiłby na jego konto.
2. Cicha instalacja: `/S`. Kod 2 = Sokół jest uruchomiony, nic nie zmieniono. Cicha instalacja nie rusza skrótów.
3. Zamykać Sokoła zwykłym zamknięciem okna, nigdy siłą: to wyłącza serwer dla telefonów. Program działa, dopóki istnieje mutex z pola `blokada`.
4. **Zapytać o akcję jeszcze raz tuż przed instalacją**, bo między powiadomieniem a kliknięciem mogła ruszyć. Najprościej: zamknięcie okna Sokoła pyta użytkownika, a odmowa przerywa aktualizację.
5. Po udanej instalacji wpisać nową wersję do pliku JSON (cicha instalacja nie ma praw, żeby to zrobić). Sprawdzić ją można w wersji pliku `Sokol.exe` albo w `HKCU\...\Uninstall\SokolCCTVG\DisplayVersion`.
6. Dane akcji są w `%LOCALAPPDATA%\SokolCCTVG` i zostają. Kopia przed aktualizacją: ten folder bez `WebView2` i `dotnet`.
7. Zabezpieczyć cały folder `C:\ProgramData\CCTVG`, nie tylko `programy`.

## Telefon CCTVG – gotowe
Upgrader aktualizuje sztab, a w nim jest APK. Telefon widzi nowszą wersję i po akcji pokazuje „Jest nowa wersja”. Działa też bez internetu. APK musi mieć oryginalny podpis, inaczej Android go odrzuci.

## Jeszcze nie ma
- Moduły (`folder_modulow` jest pusty, Sokół ich nie wczytuje).
- Telefon G-Force: nie sprawdza jeszcze, czy sztab ma nowszą aplikację.
- Dokładanie samego Upgradera do instalatora Sokoła: gdy będzie gotowy `upgrader-pakiet` (`cctvg_upgrader.nsh`).
