# G-Force – etap 1.4: konta i ciągłość pracy (projekt)
26.12.2026. Zakres: cywilne działania poszukiwawczo-ratownicze. Nie jest to wydanie ani instalator.
 
## Etap 1 – konta (zmiany w tym PR)
- Zachowujemy istniejące loginy, konta Android, role administrator / sztabowiec / uczestnik i bazę.
- Superadministrator jest osobnym uprawnieniem. Pierwszy administrator zakłada konto drugiej osoby; po tym, jak osoba aktywuje konto administratora i osobiście ustawi własne hasło, w karcie zespołu nadaje jej superuprawnienie, potwierdzając własne hasło. Nie ma z góry wpisanych kont ani haseł.
- Maksymalnie 2 konta z flagą super; zwykły administrator nie może zmienić konta superadministratora, resetować jego hasła ani odłączać urządzeń. Nadanie i odebranie jest rejestrowane, unieważnia wcześniejsze sesje i kody aktywacji/resetu. Istniejące odzyskiwanie przez administratora lokalnego Windows pozostaje ścieżką awaryjną; dostęp do komputera serwera musi być chroniony.
- Sztabowy może obsługiwać użytkowników zgodnie z dotychczasowymi uprawnieniami. Osobna macierz indywidualnych uprawnień, koordynator zespołu, MFA oraz zmiany aplikacji Android pozostają do kolejnego etapu.
- Uwaga: przed wdrożeniem trzeba sprawdzić wszystkie ścieżki modyfikacji kont, w tym odtwarzanie zapisów i sesje telefoniczne. Nie publikować jako bezpiecznego wydania bez testów serwera i Windowsa.

## Etap 2 – cztery serwery jednego systemu (do wykonania)
A: Stalowa Wola (początkowo główny); B: Pysznica (początkowo zapasowy); C i D: opcjonalne lokalizacje lub serwery hostowane. Bez wymyślania adresów IP. Nie są oddzielnymi sztabami i nie tworzą osobnych baz kont. Obecny kod Zapas.cs utrzymuje jeden serwer zapasowy; sama zmiana rozmiaru listy adresów NIE gwarantuje bezpieczeństwa.

Warunki odbioru:
1. Identyfikator węzła i rejestr przyłączania, uwierzytelnione połączenia; panel Windows pokazuje nazwę, rolę, stan łącza, moment ostatniej synchronizacji, opóźnienie replikacji i wersję.
2. Jedna aktywna instancja zapisu w danej epoce. Przy awarii pojedynczego węzła automatyczne przejęcie tylko po uzyskaniu niezależnego potwierdzenia prawa do zapisu od mechanizmu konsensusu; przy partycji nie dopuścić do zapisu po obu stronach. 4 węzły głosujące wymagają większości 3; typowa konfiguracja 2 laptopów wymaga trzeciego niezależnego głosu/świadka albo ręcznego przejęcia po odizolowaniu A. Wyraźny status niedostępności zamiast pozornej gotowości. Nie implementować własnego naiwnego konsensusu na timeoutach.
3. Replikacja trwałych danych: konta, sesje/odwołania, uprawnienia, rekordy i załączniki. Zdefiniować gwarancję trwałości, RPO/RTO i zasady nadrabiania, zanim zostanie obiecane bezstratne przełączenie. Dane i poświadczenia przywracane dopiero po weryfikacji spójności; nie nadpisywać bieżącej bazy starszą.
4. Po uruchomieniu A nie przejmuje sam zapisu, dopóki nie pobierze aktualnego stanu. Klient Android i Windows zachowuje tożsamość systemu i nie wymaga ponownej konfiguracji ręcznej, o ile istnieje działająca trasa do aktywnego węzła. Zweryfikować zgodność z APK 1.2.2.
5. Instalator zachowuje dane i role przy aktualizacji. Tryby: główny, zapasowy, stanowisko sztabowe. Dodatkowe węzły dołączane autoryzowanym procesem, z możliwością odwołania dostępu. Dwa laptopy w różnych lokalizacjach nie muszą dzielić jednej sieci LAN: potrzebne sprawdzone, prywatne połączenie sieciowe.
6. Testy akceptacyjne na kopii danych: wyłącz A, utrata B, przerwa łącza A-B, dwie równoczesne awarie, opóźniona replika, powrót A, odrzucenie nieautoryzowanego węzła, ponowne logowanie Android, w każdej próbie kontrola pojedynczego autora zapisu. Żadnych testów na aktywnej akcji ani rzeczywistych danych bez osobnej zgody.

## Weryfikacja
Rozszerzony test testy/serwer-gforce.test.js (role i sesje); składnia JavaScript sprawdzona lokalnie. Brak .NET SDK i Windows w tym środowisku: test integracyjny C# oraz WPF i instalator nie były uruchomione. APK i EXE dostarczone przez Konrada pozostają bez zmian. Nie modyfikowano głównej gałęzi, nie publikowano aktualizacji, nie używano klucza podpisu.
