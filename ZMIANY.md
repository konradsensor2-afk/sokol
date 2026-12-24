# Zmiany

## CCTVG 1.6.0 (sztab Windows i telefon)
**Naprawione**
- SOS mógł zginąć, gdy został wciśnięty w trakcie wysyłania innego zgłoszenia (w wydanej 1.5.0: 4 z 12 prób).
- SOS nie czeka już, aż wyśle się zdjęcie.
- Sztab nie odrzuca śladu z telefonu, który ma źle ustawiony zegar. Poprawia godziny i zapisuje to w raporcie.
- Dane i SOS wysłane po zamknięciu akcji nie przepadają. Panel ostrzega, które telefony jeszcze ich nie oddały.
- Limit 90 telefonów nie blokuje SOS.

**Nowe**
- Przyciski nad mapą: Rozkazy, Służby, Pogoda, Raport.
- Raport całej akcji, wydruk/PDF i paczka ZIP (zdjęcia, ślady GPX, tabele do Excela, sumy kontrolne).
- Windows: komputer nie zasypia przy włączonym serwerze, a serwer po awarii wstaje sam (niesprawdzone na prawdziwym Windows).

## G-Force 1.4.1 (telefon)
- Alarm idzie przed zdjęciami (przy łączu 8 KB/s: poniżej 1 s zamiast 21 s).
- Jeden odrzucony wpis nie blokuje całej kolejki.
- Po restarcie telefonu bez zasięgu alarm ma dobrą godzinę.
