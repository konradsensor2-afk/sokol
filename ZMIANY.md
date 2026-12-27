# Zmiany

## G-Force 12.1.0, gogle VR (W TRAKCIE, nie wydawać)
- ZMIANA KIERUNKU (Konrad, 27.12.2026): gogle działają przy komputerze sztabu, bez aplikacji na telefon, z dowolnymi goglami. Widok ma być stroną w przeglądarce (WebXR). Klasy `Vr*.java` i podgląd `podglad-sztab` usunięte (są w historii).
- Symulacja do oglądania: `gforce/vr/symulacja` (zmyślone zdarzenia, polecenia dla jednostek, mapa © autorzy OpenStreetMap). Nie łączy się z serwerem. Panel HTML do wydawania poleceń (przyciski, własna treść, stany: wysłane, potwierdzone, wykonane, odmowa, odwołane). Próby: `proba.js` 9/9, `proba-panel.js` 11/11 w Chrome bez karty graficznej. NIE sprawdzona w goglach.
- Jeden plik do wysłania (bez internetu): `zloz.py`, potem `plik.py` (esbuild i three 0.180.0 z npm). Obie próby przechodzą na nim z odciętą siecią. Gogle (WebXR) nie włączą się z pliku na dysku, potrzebny adres https.
- Serwer VR przepisany pod przeglądarkę (`/vr`, `/api/vr`, kod jednorazowy, zgoda na komputerze, mapa z Geoportalu przez serwer): kompiluje się, NIE ma jeszcze testu. `testy/vr-gforce.test.js` i `testy/vr-krok` dotyczą starego parowania telefonu i nie pasują. Stare testy serwera: 161/161.
- Zakładka „Gogle VR” w programie nadal woła stare adresy, do przerobienia.
- Paczka do dalszej pracy: `narzedzia/paczka-vr.sh`, opis i kolejność prac w `gforce/vr/CZYTAJ.md`.
- Brakuje: strona `gforce/vr/strona` podłączona do serwera, zaufany certyfikat HTTPS dla gogli przez Wi-Fi, instalator, instrukcja, próby na Windows i w goglach.
- Polecenia wydawane z gogli są TYLKO w symulacji. Widok prawdziwej akcji jest do odczytu, zmiana wymaga decyzji Konrada.
- Schemat bazy bez zmian (9). Wyłącznik LIVE jest w `klucze/vr.json`, moduł w `moduly/vr`. Odczyt dla gogli niczego nie zapisuje i nie potwierdza rozkazów.
- Meldunek z terenu trafia do gogli po „Przyjmij” w sztabie. Punkt dodany przez uczestnika na mapie G-Force pokazuje od razu, bo program nie ma dla niego akceptacji.
- Klucz modułów: `narzedzia/modul-vr.py klucz KATALOG_POZA_REPO`. Bez `gforce/windows/usluga/modul.pub` program odmówi instalacji modułu.

## Sokół G-Force V12 (12.0.0): sztab Windows 32-bit i Android
- Nazwa „Sokół G-Force V12” w oknach, instalatorze, skrótach i telefonie. Folder, usługa i baza zostają bez zmian, więc V12 aktualizuje starsze wersje.
- Aktualizacja telefonów ze sztabu: telefon widzi nowszą aplikację, pobiera ją ze sztabu (bez internetu), sprawdza sumę, a instalację zatwierdza człowiek. Nigdy w trakcie operacji. Opis robi `narzedzia/opis-apk.py`.
- NOWY klucz podpisu Androida (SHA-256 certyfikatu BE:D9:B0:CB…). Wersje do 1.4.1 trzeba raz odinstalować, najpierw wysławszy meldunki. Klucz ma Konrad, nie ma go w repozytorium.
- Ładniejszy instalator: ekran powitalny, zdjęcia zmieniające się w czasie instalacji, przyciski „Film”, „Zdjęcia” i „Certyfikat”. To samo jest potem w programie na ekranie logowania („Film i instrukcja”). Pliki: `gforce/windows/materialy` (film 1:49 bez dźwięku, 12 zdjęć, certyfikat PDF). Bez tego folderu program działa dalej.
- Certyfikat i strony robi `narzedzia/materialy.js`, uruchamiaj przy każdej nowej wersji. To dokument wydawcy, nie atest urzędu.
- `ZROB-INSTALATOR.bat` pyta o podpis cyfrowy „CCTVG Konrad Szewc” (certyfikat własny w koncie Windows, niczego nie dodaje do zaufanych). Podpisu NIE sprawdzono: wymaga Windows.
- Aktualizacje Windows jak dotąd przez CCTVG Programy (`narzedzia/wydaj.py`).
- Nowa ikona (tarcza z sokołem i V12) i radar na ekranie instalacji.
- Gotowy instalator 32-bit bez NuGet i bez Windows: `narzedzia/bez-nuget/buduj.sh` (pliki .NET 10.0.16 z wydanego 1.1.1). Port szeregowy radia jest w nim własny (`SerialPort.cs`), nie sprawdzony z prawdziwym radiem.
- Sprawdzone w Wine: 32-bit cicha instalacja od zera i aktualizacja (kod 0, usługa i baza działają); 64-bit klikana instalacja, konto, logowanie, okna Sztab i Logistyka. Okna 32-bitowe wieszają się w Wine tak samo jak w wydanym 1.1.1. Szyfrowanie sieci w Wine nie działa w żadnej wersji, więc połączenia telefonów trzeba sprawdzić na prawdziwym Windows.
- Instalator 32-bit: `ZROB-INSTALATOR.bat` na Windows (.NET SDK 10 i NSIS). Klucza podpisu „Adam Burdzy” nie było w tym środowisku.
- Sprawdzone: okna kompilują się z prawdziwymi bibliotekami WPF 10.0.15, serwer i rdzeń telefonu przechodzą testy na Linuksie, pakowanie instalatora na zastępczych plikach. NIE sprawdzone: prawdziwy Windows, prawdziwy telefon, instalacja aktualizacji na telefonie.

## G-Force 1.4.0 (Windows, robocze) i Android 1.4.2 (robocze)
- Drugi składnik logowania na komputerze (nieobowiązkowy, włącza się w „Mojej karcie”): kod z aplikacji w telefonie (TOTP) i 8 jednorazowych kodów zapasowych. Użytego kodu nie da się powtórzyć, po 5 błędach jest 5 minut przerwy. Zgubiony telefon i kody: wyłącza administrator w „Zespole”, a administratorowi zostaje odzyskiwanie na komputerze serwera. Telefonów nie dotyczy, bo każdy nowy telefon i tak dopuszcza człowiek. Sekret leży w bazie jawnie, jak w większości takich systemów, więc folder danych trzeba chronić.
- Zaszyfrowana kopia bazy na pendrive (`.sgk`, AES-256-GCM, hasło podaje administrator, program go nie zapisuje). Kopie co godzinę dalej są niezaszyfrowane, bo serwer musi umieć wczytać je sam po awarii. Zdjęć i nagrań w kopiach nie ma, tak jak dotąd.
- Wczytanie starego zapisu nie wyłącza drugiego składnika i nie ożywia użytych kodów.
- Raport diagnostyczny (Łączność): wersja, procesor, pamięć, dysk, stan bazy i łączności, rodzaje błędów. Treści z dziennika celowo pominięte. Program sam nic nie wysyła.
- Magazyn (Logistyka): sprzęt, pojazdy, apteczki i ich zawartość. Wydania i zwroty, przeglądy, terminy ważności, najmniejszy zapas, historia każdej rzeczy, zapis do Excela. Przypomina 30 dni przed terminem. Niesprawnego nie da się wydać. Przeterminowane albo bez przeglądu można wydać dopiero po potwierdzeniu, a decyzja zostaje w historii. Dostęp: administrator i sztabowiec. Test: `node testy/magazyn-gforce.test.js KATALOG/SokolGForce.Usluga.dll`.
- Instrukcji pierwszej pomocy NIE dodano: treść musi dać albo zatwierdzić ratownik medyczny. Nie pisać jej z pamięci.
- Naprawione okno NFC: nie skompilowałoby się (wołało niedostępną metodę).
- Odtwarzanie zakończonej operacji (Dziennik, zakończone operacje): jeden plik HTML z mapą śladów, zdarzeniami, SOS i czatem. Prędkość 1–600×, pomijanie cisz, działa bez internetu. Prywatnych wiadomości w nim nie ma. Plik zawiera nazwy i pozycje ludzi, więc nie publikować.
- Wyniki liczy program (czas odbioru SOS, rozkazy, sektory, droga, zadania), a ocenę 1–5 i uwagi wpisuje prowadzący. Oba są też w raporcie. Czasu reakcji na rozkazy nie podajemy, bo baza pamięta tylko ostatnią odpowiedź.
- Test: `node testy/odtworz-gforce.test.js KATALOG/SokolGForce.Usluga.dll [zrzut.png]`.
- Raport do druku: przycisk „Drukuj albo zapisz PDF”, numery stron, format A4, zgłoszenia służb i miejsca z mapy. Pozycje sprzed startu nie psują już mapy i kilometrów.
- „Przekaż służbom”: numerowany protokół z ustaleniami, zaleceniami, sprawami niezakończonymi i miejscem na podpisy, a za nim cała dokumentacja. Bez czatu i wewnętrznej oceny. Numer się nie powtarza, także po wczytaniu kopii. Program niczego sam nie wysyła.
- Kompilacja na Windows: `.github/workflows/gforce-windows.yml` (na razie nie rusza przez rozliczenia konta GitHub) albo `ZROB-INSTALATOR.bat` na własnym komputerze (robi od razu instalator 32-bit; potrzebne .NET SDK 10 i NSIS).
- Schemat bazy 9 (pięć kroków od wydanej 1.3.1, przed zmianą powstaje kopia). Test: `node testy/bezpieczenstwo-gforce.test.js KATALOG/SokolGForce.Usluga.dll`.
- Sprawdzone: serwer na Linuksie (z pustymi zamiennikami klas portu szeregowego i usługi Windows), przejęcie danych z 1.3.1. NIE sprawdzone: okna nie były kompilowane (brak dostępu do bibliotek WPF), nic nie uruchomiono na Windows.
- Rejestr NFC: odczyty UID z zatwierdzonych telefonów także w lobby, kolejka offline, historia, przypisanie nazwy/opisu i wycofanie tagu wyłącznie przez głównego administratora sztabu. Zmiana schematu bazy 4 → 5 (dotychczasowa kopia przed migracją). UID nie jest zabezpieczeniem ani dowodem tożsamości. Nie programuje pamięci fizycznych tagów.
- Radio CB/krótkofalówki: odsłuch przez zgodny interfejs audio Windows (USB/Bluetooth); wybór wejścia i wyjścia audio, zatrzymanie po zamknięciu okna. Nadawanie i PTT nadal na radiu. MeshCore pozostaje osobno.
- Kamera Bluetooth: dodawanie urządzenia, które sterownik Windows udostępnia jako źródło wideo DirectShow; parowanie w ustawieniach Windows. Dla kamer bez takiego sterownika użyj strumienia Wi-Fi lub udostępniania ekranu aplikacji producenta. Dodano skrót do istniejącej prośby o udostępnienie aparatu/ekranu telefonu za jego zgodą.
- Panel Starlink/anteny/repeatery: lokalny profil rozszerzenia, wykaz kart, stan i parametry, próba bramy, diagnostyka Wi-Fi Windows. Nie zmienia mocy radiowej, nie zarządza firmware ani nie mierzy przepustowości Starlink.
- Test SQLite `python3 testy/nfc-gforce-sql.py`: migracja 4→5, zachowanie danych, deduplikacja odczytów, izolacja sztabów, przypisanie, wycofanie i historia zaliczone; składnia JS sprawdzona. Przed wydaniem: pełna kompilacja Windows i APK, test serwera i migracji na kopii, testy prawdziwych radiotelefonów, kamer, NFC i Starlink. Brak sprzętowych testów w tym środowisku.

## G-Force 1.4.2 (telefon, do zbudowania)
- Strażnik połączenia w istniejącej usłudze pierwszoplanowej: kontrola co 10 s, ponowienie 1,5 s po zmianie sieci.
- Cicha awaria łącza: po 20 s bez żadnych danych telefon pyta sztab (`/t/ping`) tą samą drogą, którą idzie odbiór. Dwie nieudane próby po 6 s zrywają martwe połączenie. W teście wykryte po 31 s (wcześniej limit wynosił 75 s, a potem 110 s, więc strażnik niczego nie przyspieszał). Wolne pobieranie liczy się jako znak życia i nie jest przerywane.
- Limit długiego odbioru 60 s zamiast 75 s (sztab odpowiada najpóźniej co 45 s).
- Wznawia zakończony wątek odbierania lub wysyłania bez tworzenia kopii żywego wątku. Zachowuje konto, lokalną kolejkę, dotychczasowe adresy i sprawdzanie klucza serwera.
- W profilu widać stan strażnika, czas od ostatniej odpowiedzi i przycisk diagnostyki. Stałe powiadomienie systemowe nosi nazwę strażnika.
- Test: `testy/gforce/TestStraznikPolaczenia.java` (decyzje i prawdziwy rdzeń na łączu, które pada po cichu; 17/17), `TestGForce` nadal zaliczony. Zbudowany APK sprawdzono tylko pod kątem podpisu i zawartości, nie na telefonie. Konieczne testy całej aplikacji na Androidzie 9–16, również po utracie Wi-Fi, przy wyłączonym ekranie i po restarcie.
- Numer wersji podniesiony do 1.4.2 (kod 9). Do wydania niezbędny oryginalny podpis APK.

## G-Force 1.3.1 i CCTVG 1.8.1 (sztab Windows)
- Podpis cyfrowy „Adam Burdzy - wykonawca CCTVG” na programach, usłudze i serwerze, instalatorach i deinstalatorze CCTVG. Certyfikat własny, bez urzędu: Windows nadal może ostrzegać o nieznanym wydawcy. APK, Upgrader i cudze biblioteki nie mają tego podpisu.

## G-Force 1.3.0 i CCTVG 1.8.0 (sztab Windows)
Oba programy:
- Strażnik ratowników: ostrzega, gdy ktoś zamilknie (15 min), nie rusza się (20 min) albo jest w terenie za długo (6 h). Czasy można zmienić. Ostrzeżenie odhacza człowiek, a gdy nic się nie zmieni, wraca.
- Odpoczynek: kto odpoczywa, tego strażnik nie pilnuje.
- Mapa na wyjazd: teren 2, 5 albo 10 km zapisany na dysku działa w sztabie bez internetu.
- Ludzie z radiem MeshCore widoczni na mapie z godziną pozycji.

CCTVG: kręgi poszukiwań. Zasięg marszu program liczy z czasu i tempa. Promienie 25/50/75/95% wpisuje dowódca z podręcznika, bo nie mamy sprawdzonego źródła tych liczb. Nie wpisywać ich z pamięci.

G-Force: zielony pas wzdłuż śladów i procent przeszukania sektora, raport z operacji (także zakończonej) do wydruku lub PDF.

Sprawdzone: serwery i panel CCTVG na Linuksie, z udawanym Geoportalem i radiem. Nie sprawdzone: okna G-Force na Windows (tylko się kompilują), prawdziwy Geoportal, prawdziwe radio, telefony z aplikacją.
Strażnik działa po stronie sztabu. Pytanie „Wszystko w porządku?” na telefonie i mapa w telefonie wymagają nowego APK, czyli klucza podpisu.

## G-Force 1.2.0 i CCTVG 1.7.0 (sztab Windows)
- Radio MeshCore przy komputerze sztabu (USB albo Wi-Fi): wiadomości, SOS i pozycje bez internetu i bez GSM.
- Zespół ma radia i zwykłą aplikację MeshCore. Wchodzi na prywatny kanał SOKOL po zeskanowaniu kodu QR ze sztabu.
- Wiadomość zaczynająca się od SOS uruchamia alarm. Odpowiedź przez radio idzie dopiero, gdy potwierdzi ją człowiek.
- Rozkazy dla wszystkich i dla grup idą też przez radio. Rozkazy dla jednej osoby nie.
- Aktualizacje w CCTVG Programy bez wpisywania klucza.
- Sprawdzone na udawanym radiu, nie na prawdziwym.

## G-Force 1.1.1 (sztab Windows)
- Aktualizacje przez internet z prywatnego repozytorium. Raz wpisuje się klucz zespołu.

## G-Force 1.1.0 (sztab Windows)
- Cały sztab jest 32-bitowy: program, serwer, baza, odbiór obrazu z kamer i instalator. Działa na Windows 10 i 11, 32- i 64-bitowym.
- Instaluje się na wydaną wersję 1.0.0 (64 bity). Konta, operacje i folder zostają, przed zmianą powstaje kopia bazy, a gdy coś pójdzie źle, instalator wraca do starej wersji.
- Nowy przycisk „Aktualizacje” na górnej belce i sprawdzanie raz na dobę przez CCTVG Programy.
- W trakcie operacji, odliczania i przy niepotwierdzonym alarmie nie da się zaktualizować. Pilnuje tego program i sam instalator (instalator dopiero od wersji 1.1.0 w górę, bo 1.0.0 nie podaje tej informacji).
- W środku ta sama aplikacja na Androida: 1.4.0.
- Niesprawdzone na prawdziwym Windows: instalacja, usługa, okna, kamery.

## CCTVG 1.6.0 (sztab Windows i telefon)
**Naprawione**
- SOS mógł zginąć, gdy został wciśnięty w trakcie wysyłania innego zgłoszenia (w wydanej 1.5.0: 4 z 12 prób).
- SOS nie czeka już, aż wyśle się zdjęcie.
- Sztab nie odrzuca śladu z telefonu, który ma źle ustawiony zegar. Poprawia godziny i zapisuje to w raporcie.
- Dane i SOS wysłane po zamknięciu akcji nie przepadają. Panel ostrzega, które telefony jeszcze ich nie oddały.
- Limit 90 telefonów nie blokuje SOS.
- SOS wciśnięty bez zasięgu dochodzi także przy schowanej, zabitej przez system aplikacji (w wydanej 1.5.0 nic go wtedy nie pilnowało). Po restarcie telefonu też powinien, ale tego nie sprawdzono.
- Gdy dużo osób dołączało naraz, panel sztabu dostawał urwane dane (w wydanej 1.4.2: 265 z 738 odpowiedzi, teraz 0 z 5245).
- Wysyłanie pozycji wraca samo po zabiciu aplikacji, a gdy nie może, telefon ostrzega.
- Strażnik serwera w sztabie nie uruchamia już dwóch serwerów naraz.

**Nowe**
- Stały pasek SOS na ekranie telefonu: czeka / dotarł / sztab potwierdził. Dotknięcie wybiera 112. Czytelny też na małym ekranie (320 px) i w poziomie.
- SOS sam włącza wysyłanie pozycji, jeśli jest zgoda na GPS.
- Wszystko na Windows jest 32-bitowe, także pobierany składnik .NET. Instalator dołącza CCTVG Programy do zdalnych aktualizacji.
- Aktualizacje przez CCTVG Upgrader (Windows): program woła go po starcie i raz na dobę, jest też przycisk „Aktualizacje”. Nigdy w trakcie akcji.
- Telefon po akcji pokazuje „Jest nowa wersja”, gdy sztab ma nowszą aplikację, i otwiera stronę pobierania.
- SOS jest na ekranie także w poziomie i na małych telefonach (wcześniej nie dało się do niego przewinąć).
- Przyciski nad mapą: Rozkazy, Służby, Pogoda, Raport.
- Raport całej akcji, wydruk/PDF i paczka ZIP (zdjęcia, ślady GPX, tabele do Excela, sumy kontrolne).
- Windows: komputer nie zasypia przy włączonym serwerze, a serwer po awarii wstaje sam (niesprawdzone na prawdziwym Windows).

## G-Force 1.4.1 (telefon)
- Alarm idzie przed zdjęciami (przy łączu 8 KB/s: poniżej 1 s zamiast 21 s).
- Jeden odrzucony wpis nie blokuje całej kolejki.
- Stały pasek SOS na ekranie i powiadomienie „Sztab potwierdził Twój SOS”.
- Komunikaty o braku połączenia bez technicznych tekstów.
- Bateria: „brak danych” zamiast błędnej liczby, gdy telefon nie podaje stanu.
- Po restarcie telefonu bez zasięgu alarm ma dobrą godzinę.
