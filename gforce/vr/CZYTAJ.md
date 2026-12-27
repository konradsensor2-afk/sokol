# Sokół G-Force, moduł VR: paczka do dalszej pracy

Stan: w trakcie pracy, 27.12.2026. NIE wydawać klientom. Paczka zawiera prywatny kod programu, nie wrzucaj jej do publicznych miejsc.

## Co jest w środku
| Miejsce | Co to jest | Stan |
|---|---|---|
| `gotowe/Sokol-G-Force-symulacja-VR.html` | symulacja do otwarcia w przeglądarce | działa, próby w Chrome |
| `gforce/vr/symulacja/` | źródła symulacji: `symulacja.html` to cały widok 3D i panel poleceń | działa |
| `gforce/windows/usluga/GForce.Usluga/Vr.cs` | serwer: kod jednorazowy, zgoda na komputerze, dane dla gogli, mapa | kompiluje się, BEZ testu |
| `.../VrWidok.cs` | odczyt akcji z bazy, tylko do czytania | sprawdzony ze starym parowaniem telefonu, nie z nowym `Vr.cs` |
| `.../VrModul.cs`, `narzedzia/modul-vr.py` | instalowanie modułu `.sgm` z podpisem | po ostatniej zmianie BEZ testu |
| `gforce/windows/pulpit/GForce/VrW.cs`, `gforce/windows/wspolne/VrKrok.cs` | zakładka „Gogle VR” | woła stare adresy, DO PRZEROBIENIA |
| `testy/vr-gforce.test.js`, `testy/vr-krok/` | testy starego parowania telefonu | nie pasują, DO PRZEROBIENIA |
| `zmiany-wzgledem-V12.patch` | wszystkie zmiany w plikach G-Force V12 | nakłada się na V12 |

Symulacja NIE jest połączona z serwerem. Polecenia nie trafiają do ratowników.

## Zmiana symulacji
Potrzebne: Python 3 i Node.js 18 lub nowszy.

    cd gforce/vr/symulacja
    npm install
    npm run buduj

Gotowy plik: `Sokol-G-Force-symulacja-VR.html` w tym samym folderze. Próby: `npm test` (potrzebny Google Chrome; inną ścieżkę podaj w zmiennej `CHROME`).
Jeśli Python na Windows uruchamia się poleceniem `py`, wpisz `py zloz.py`, potem `py plik.py`.

W `symulacja.html` najłatwiej zmienić: `JE` (jednostki: nazwa, miejsce, prędkość), `ZD` (zgłoszenia: sekunda, treść, miejsce, kto pasuje, ile trwa), `N` i `DR` (drogi). Miejsca to piksele na `mapa.jpg` (860 na 860).

## Wgranie do G-Force V12
W folderze projektu, na osobnej gałęzi od V12 (`gforce/straznik-polaczenia-1.4.2`):

    git apply --index zmiany-wzgledem-V12.patch

Te same zmiany są już na gałęzi `gforce/vr-live-3d` w prywatnym repozytorium, wtedy łatki nie trzeba.

## Co dalej, po kolei
1. Strona `gforce/vr/strona/vr.html`: widok z symulacji, ale z danymi z `/vr/dane` zamiast zmyślonych.
2. Nowy test serwera pod adresy `/vr/...` i `/api/vr/...`.
3. Zakładka „Gogle VR” pod nowe adresy: kod `POST /api/vr/kod`, zgoda `POST /api/vr/zgoda/{id}`.
4. Zaufane https dla gogli przez Wi-Fi. Bez tego przeglądarka w goglach nie włączy VR.
5. Próby na prawdziwym Windows i w goglach, potem instalator i instrukcja.

## Decyzja Konrada
Czy z gogli wolno wydawać polecenia w prawdziwej akcji? Dokument mówi: tylko oglądanie, i tak działa serwer. Polecenia są na razie tylko w symulacji.

## Zasady
- Windows zawsze 32 bity. Widok VR sam niczego nie potwierdza, zwłaszcza SOS.
- Kluczy, haseł i tokenów nie ma w paczce i nie wolno ich do niej dodawać.
- Ćwiczenia zawsze wyraźnie oznaczone, nigdy pomieszane z prawdziwą akcją.

## Tekst dla Claude w nowej rozmowie
> Załączam moduł VR do Sokół G-Force. Przeczytaj CZYTAJ.md i zrób punkt 1 z listy „Co dalej”. Pisz po polsku, krótko. Powiedz wprost, co sprawdziłeś, a czego nie.
