using System.Collections.Generic;

namespace GForce;

public static class Biblioteka
{
	public const string Zasady = "Hasło STOP ĆWICZENIE natychmiast przerywa grę dla wszystkich. • Gra odbywa się pieszo, w dzień, na terenie za zgodą właściciela, z dala od dróg, torów i wody. • Niepełnoletni biorą udział za zgodą opiekunów i zawsze w parach z łącznością. • Tylko oznaczone rekwizyty: bez broni i jej replik, petard, niszczenia rzeczy, unieruchamiania pojazdów i wchodzenia na cudzy teren. • „Złapanie” to dotknięcie ramienia, bez szarpania. Złapany odlicza 5 minut w punkcie zbiórki. • Kierownik ma apteczkę, listę uczestników i telefon do służb. Przy większej grupie warto uprzedzić dyżurnego policji. • Prawdziwy wypadek zgłasza się słowami TO NIE ĆWICZENIE i numerem 112.";

	public static readonly Scenariusz[] Misje = new Scenariusz[3]
	{
		new Scenariusz("atom", "Odbić plany nuklearne", "ĆWICZENIE ATOM", "Wyścig z czasem o skradzioną teczkę", "klodka", 90, 900, "8–40 osób, dwie drużyny", "średnia", "Fikcyjna grupa CIEŃ wykradła z laboratorium teczkę z planami reaktora badawczego. Za 90 minut kurier wywiezie ją z rejonu. Drużyna Sokoła ma odnaleźć skrytkę, odzyskać teczkę i dostarczyć ją do punktu odbioru, zanim skończy się czas. Drużyna przeciwna pilnuje rejonu i podrzuca fałszywe tropy.", "Przygotuj zamkniętą teczkę z kartką „PLANY – REKWIZYT”, dwie teczki‑atrapy, trzy koperty ze wskazówkami i kartki z kodem 4 cyfr. Teczkę ukryj w sektorze CEL, koperty w punktach WSKAZÓWKA. Drużynie przeciwnej daj opaski w innym kolorze.", R("Grupa CIEŃ (drużyna przeciwna) ukryła teczkę w sektorze CEL. Prowadzi patrole pieszo po dwie osoby i ma w rejonie dwie teczki‑atrapy. Teren: las i pola, widoczność dzienna.", "Szukany przedmiot: szara teczka z napisem PLANY – REKWIZYT i pieczęcią z literą A. Atrapy nie mają pieczęci.", "Drużyna rozpoznania, drużyna szturmowa, drużyna osłony i sekcja medyczna. Kierownik ćwiczenia jest w stanowisku dowodzenia.", "Drużyna Sokoła odnajduje i przejmuje teczkę z planami w sektorze CEL oraz dostarcza ją do punktu ODBIÓR w ciągu 90 minut od rozpoczęcia, aby plany nie opuściły rejonu.", "Najpierw wskazówki, potem cichy podchód i szybkie przejęcie. Stan końcowy: teczka w punkcie ODBIÓR, wszyscy policzeni i zdrowi.", "Faza 1, rozpoznanie (0–30 min): zebrać trzy koperty i odczytać kod.\nFaza 2, podejście (30–50 min): drużyna osłony odciąga patrole, szturmowa podchodzi z innego kierunku.\nFaza 3, przejęcie (50–65 min): sprawdzić pieczęć, podać kod kierownikowi, zabrać teczkę.\nFaza 4, wycofanie (65–90 min): inną drogą do punktu ODBIÓR.", "Meldunek o sytuacji co 20 minut. Nie wchodzić do strefy zakazanej. Teczki nie otwierać. Każdy ruch w parach.", "Każdy: woda 1 l, telefon, opaska drużyny. Drużyna: mapa, kompas, latarka, apteczka.", "Punkt medyczny przy stanowisku dowodzenia. Uraz: przerwać grę, meldunek o ewakuacji medycznej, w razie potrzeby 112.", "Dowodzi szef sztabu ze stanowiska dowodzenia. Zastępca: dowódca drużyny rozpoznania.", "Radio, kanał ćwiczebny", "Telefon komórkowy", "Goniec do stanowiska dowodzenia", "Zbiórka w punkcie zbiórki", "STOP ĆWICZENIE: natychmiast przerwać. FENIKS: teczka przejęta. MGŁA: odwrót do punktu zbiórki."), new (string, int)[7]
		{
			("Rozstaw drużyny i potwierdź łączność", 10),
			("Odszukaj trzy koperty ze wskazówkami", 30),
			("Odczytaj kod i podaj go kierownikowi", 20),
			("Wejdź do sektora CEL bez złapania", 30),
			("Przejmij właściwą teczkę (z pieczęcią)", 50),
			("Dostarcz teczkę do punktu ODBIÓR przed czasem", 50),
			("Policz ludzi i zamelduj koniec", 10)
		}, new (int, string, bool)[6]
		{
			(0, "Wywiad: teczkę widziano w sektorze CEL. Kurier przyjedzie za 90 minut.", false),
			(15, "Znaleziono ślady butów prowadzące na zachód od punktu WSKAZÓWKA 2.", false),
			(30, "Anonim: teczkę przeniesiono do punktu WSKAZÓWKA 1. Śpieszcie się.", true),
			(45, "Patrol przeciwnika zmienia trasę. Przez 10 minut północna strona sektora jest słabiej pilnowana.", false),
			(60, "Kurier jest wcześniej, niż zakładano. Zostało 30 minut.", false),
			(75, "Ostatnie 15 minut. Jeśli nie macie teczki, odetnijcie drogę do punktu ODBIÓR.", false)
		}, new (string, string, int, int)[8]
		{
			("sd", "Stanowisko dowodzenia", -620, -520),
			("zbiorka", "Punkt zbiórki", -540, -460),
			("medyczny", "Punkt medyczny", -640, -440),
			("kontrolny", "WSKAZÓWKA 1", -180, 310),
			("kontrolny", "WSKAZÓWKA 2", 160, -260),
			("kontrolny", "WSKAZÓWKA 3", 420, 60),
			("obserwacja", "Punkt obserwacyjny", 60, 120),
			("ladowisko", "ODBIÓR", -420, 560)
		}, new (string, string, int[])[2]
		{
			("CEL", "sektor", new int[8] { 380, 260, 640, 300, 660, 520, 420, 560 }),
			("Zakaz wejścia", "zakaz", new int[8] { -60, -640, 200, -640, 200, -480, -60, -480 })
		}),
		new Scenariusz("cien", "Sabotaż i dezinformacja", "ĆWICZENIE CIEŃ", "Kto kłamie, a kto mówi prawdę", "czat", 120, 1200, "10–60 osób, dwie drużyny", "trudna", "Grupa CIEŃ rozstawiła w rejonie trzy „nadajniki zakłóceń” i zalewa sztab fałszywymi meldunkami. Drużyna Sokoła ma odnaleźć i wyłączyć nadajniki, a sztab musi rozpoznać, które wiadomości są prawdziwe. Punkty daje i praca w terenie, i chłodna głowa przy mapie.", "Przygotuj trzy pudełka z napisem NADAJNIK – REKWIZYT i dużym wyłącznikiem z kartonu. Wyłączenie to przyklejenie naklejki i zdjęcie numeru z pudełka. Ustal hasło dnia i odzew. Drużyna przeciwna dostaje kartki z fałszywymi wiadomościami do przekazywania przez radio.", R("Grupa CIEŃ (drużyna przeciwna) ma trzy nadajniki‑rekwizyty i nadaje fałszywe meldunki. Może podszywać się pod nasze drużyny, ale nie zna hasła dnia.", "Szukane: trzy pudełka NADAJNIK – REKWIZYT z numerami 1, 2, 3. Numer z pudełka jest dowodem wyłączenia.", "Trzy drużyny poszukiwawcze, sekcja łączności i sztab z osobą, która ocenia wiadomości.", "Drużyna Sokoła odnajduje i wyłącza trzy nadajniki w ciągu 120 minut, a sztab rozpoznaje fałszywe wiadomości, aby odzyskać pewną łączność w rejonie.", "Każda wiadomość jest sprawdzana, zanim ktoś na nią zareaguje. Stan końcowy: trzy nadajniki wyłączone, lista fałszywych wiadomości oddana kierownikowi.", "Faza 1 (0–20 min): rozstawienie, próba łączności z hasłem i odzewem.\nFaza 2 (20–90 min): każda drużyna przeszukuje swój sektor i wyłącza nadajnik.\nFaza 3, równolegle: sztab zapisuje każdą wiadomość, źródło i ocenę: prawda, fałsz, nie wiadomo.\nFaza 4 (90–120 min): powrót, porównanie listy z kierownikiem.", "Rozkaz bez hasła jest nieważny. Ważną wiadomość potwierdzić drugim środkiem łączności. Nie niszczyć rekwizytów.", "Każdy: woda 1 l, telefon, opaska. Drużyna: mapa, naklejki, apteczka. Sztab: tabela oceny wiadomości.", "Punkt medyczny przy stanowisku dowodzenia. Uraz: przerwać grę, meldunek o ewakuacji medycznej, w razie potrzeby 112.", "Dowodzi szef sztabu. Za ocenę wiadomości odpowiada wyznaczona osoba ze sztabu.", "Radio, kanał ćwiczebny, zawsze z hasłem", "Telefon komórkowy", "Goniec z kartką podpisaną przez dowódcę", "Zbiórka w punkcie zbiórki", "STOP ĆWICZENIE: natychmiast przerwać. Hasło i odzew ustala szef sztabu przed startem."), new (string, int)[7]
		{
			("Ustal hasło dnia i sprawdź łączność z każdą drużyną", 10),
			("Odnajdź i wyłącz nadajnik nr 1", 30),
			("Odnajdź i wyłącz nadajnik nr 2", 30),
			("Odnajdź i wyłącz nadajnik nr 3", 30),
			("Rozpoznaj co najmniej dwie fałszywe wiadomości", 40),
			("Nie wykonaj żadnego rozkazu bez hasła", 30),
			("Oddaj kierownikowi listę wiadomości z oceną", 30)
		}, new (int, string, bool)[7]
		{
			(0, "Rozpoczyna się zakłócanie. Od teraz każda wiadomość może być podrobiona.", false),
			(12, "Tu sztab. Wszystkie drużyny natychmiast wracają do punktu zbiórki.", true),
			(25, "Mieszkaniec widział dwie osoby z pudełkiem w sektorze B.", false),
			(40, "Nadajnik nr 3 został już wyłączony. Możecie pominąć sektor C.", true),
			(55, "Drużyna przeciwna zostawiła wschodnią część sektora A bez straży.", false),
			(70, "Dowódca zmienił hasło dnia. Nowe hasło podam przez radio.", true),
			(95, "Zakłócenia słabną. Zostało 25 minut, przygotujcie listę wiadomości.", false)
		}, new (string, string, int, int)[6]
		{
			("sd", "Stanowisko dowodzenia", 0, -820),
			("zbiorka", "Punkt zbiórki", 90, -760),
			("medyczny", "Punkt medyczny", -90, -780),
			("obserwacja", "Punkt obserwacyjny", 0, 60),
			("kontrolny", "Punkt kontrolny ZACHÓD", -420, -120),
			("kontrolny", "Punkt kontrolny WSCHÓD", 440, -100)
		}, new (string, string, int[])[3]
		{
			("Sektor A", "sektor", new int[8] { -900, 60, -380, 60, -380, 620, -900, 560 }),
			("Sektor B", "sektor", new int[8] { -300, 260, 300, 260, 260, 860, -280, 860 }),
			("Sektor C", "sektor", new int[8] { 400, 60, 900, 80, 880, 600, 380, 600 })
		}),
		new Scenariusz("konwoj", "Przejmij transport", "ĆWICZENIE KONWÓJ", "Zaplanuj zasadzkę bez jednego strzału", "logistyka", 75, 800, "10–40 osób, dwie drużyny", "średnia", "Grupa CIEŃ przewozi skrzynie z aparaturą. Transport zatrzyma się na postoju w sektorze POSTÓJ. Drużyna Sokoła ma ustalić trasę, odciągnąć straż, przejąć cztery skrzynie i dostarczyć je do swojego punktu, zanim transport ruszy dalej.", "Transportem jest wózek ręczny albo zaparkowany samochód z wyłączonym silnikiem i kluczykami u kierownika. Przygotuj cztery kartony SKRZYNIA – REKWIZYT, w jednym schowaj kartkę z numerem. Trasę przygotuj na ścieżce bez ruchu pojazdów.", R("Transport grupy CIEŃ (drużyna przeciwna) porusza się pieszo z wózkiem ścieżką z północy i robi postój w sektorze POSTÓJ. Straż: 3–6 osób, część odchodzi na obchód.", "Szukane: cztery kartony SKRZYNIA – REKWIZYT. W jednym jest kartka z numerem przesyłki.", "Drużyna obserwacji, drużyna przejęcia, drużyna osłony i sekcja medyczna.", "Drużyna Sokoła przejmuje cztery skrzynie z transportu w sektorze POSTÓJ i dostarcza je do punktu MAGAZYN w ciągu 75 minut, aby aparatura nie dotarła do przeciwnika.", "Wygrywa dokładna obserwacja i zgranie w czasie, nie siła. Stan końcowy: cztery skrzynie w punkcie MAGAZYN, znany numer przesyłki.", "Faza 1 (0–25 min): obserwacja trasy, zapis godzin przejścia i liczby straży.\nFaza 2 (25–40 min): zajęcie pozycji, osłona odciąga straż hałasem lub rozmową.\nFaza 3 (40–55 min): przejęcie skrzyń na postoju, najwyżej dwie osoby na skrzynię.\nFaza 4 (55–75 min): przeniesienie do punktu MAGAZYN i sprawdzenie numeru.", "Nie zatrzymywać żadnego jadącego pojazdu. Nie wchodzić na jezdnię. Skrzynie przenosić, nie rzucać. Meldunek po każdej fazie.", "Każdy: woda 1 l, telefon, opaska. Drużyna: mapa, zegarek, apteczka.", "Punkt medyczny przy stanowisku dowodzenia. Uraz: przerwać grę, meldunek o ewakuacji medycznej, w razie potrzeby 112.", "Dowodzi szef sztabu. Sygnał do przejęcia daje tylko dowódca drużyny przejęcia.", "Radio, kanał ćwiczebny", "Telefon komórkowy", "Sygnał ręką lub gwizdek: trzy krótkie", "Zbiórka w punkcie zbiórki", "STOP ĆWICZENIE: natychmiast przerwać. KURTYNA: rozpocząć przejęcie. PORT: skrzynie w magazynie."), new (string, int)[7]
		{
			("Ustal trasę i godzinę postoju transportu", 25),
			("Policz straż i zamelduj, co widzisz", 20),
			("Zajmij pozycje bez wykrycia", 25),
			("Przejmij cztery skrzynie", 40),
			("Dostarcz skrzynie do punktu MAGAZYN przed czasem", 40),
			("Znajdź i podaj numer przesyłki", 20),
			("Wszyscy wracają, nikt nie został złapany", 20)
		}, new (int, string, bool)[6]
		{
			(0, "Transport wyruszył z północy. Prędkość pieszego.", false),
			(15, "Obserwator: straż liczy cztery osoby, jedna idzie przodem.", false),
			(28, "Transport stanął w sektorze POSTÓJ. Postój potrwa około 25 minut.", false),
			(35, "Kierowca mówi przez radio, że skrzynie są puste.", true),
			(50, "Straż szykuje się do drogi. Zostało kilka minut na przejęcie.", false),
			(65, "Ostatnie 10 minut na dotarcie do punktu MAGAZYN.", false)
		}, new (string, string, int, int)[6]
		{
			("sd", "Stanowisko dowodzenia", -480, -420),
			("zbiorka", "Punkt zbiórki", -400, -380),
			("medyczny", "Punkt medyczny", -500, -340),
			("obserwacja", "Punkt obserwacyjny 1", -120, 380),
			("obserwacja", "Punkt obserwacyjny 2", 260, 160),
			("zaopatrzenie", "MAGAZYN", -360, 120)
		}, new (string, string, int[])[2]
		{
			("POSTÓJ", "sektor", new int[8] { 60, -120, 280, -100, 300, 80, 40, 80 }),
			("Droga publiczna", "zakaz", new int[8] { 420, -700, 500, -700, 540, 700, 460, 700 })
		})
	};

	private static Dictionary<string, string> R(string syt, string os, string wl, string zad, string zam, string wyk, string koo, string zab, string med, string dow, string p, string z, string a, string o, string syg)
	{
		return new Dictionary<string, string>
		{
			["sytuacja"] = syt,
			["osoba"] = os,
			["silywlasne"] = wl,
			["zadanie"] = zad,
			["zamiar"] = zam,
			["wykonanie"] = wyk,
			["koordynacja"] = koo,
			["zabezpieczenie"] = zab,
			["medyczne"] = med,
			["dowodzenie"] = dow,
			["pierwotna"] = p,
			["zapasowa"] = z,
			["awaryjna"] = a,
			["ostateczna"] = o,
			["sygnaly"] = syg
		};
	}
}
