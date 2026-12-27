using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace GForce.Usluga;

/// <summary>
/// Odczyt akcji dla gogli (MissionReadAdapter). Tylko SELECT-y: w odróżnieniu od Dowodzenie.Dane nie oznacza rozkazów jako
/// dostarczonych i niczego nie zapisuje. Filtruje serwer, według roli konta zalogowanego w telefonie.
/// </summary>
public static class VrWidok
{
	/// <summary>Obiekt bez miejsca nie ma pól la/lo. Nigdy nie wstawiamy 0,0.</summary>
	public sealed record Ob(string r, string k, string t, string o, string st, string zr, long cz, double? la, double? lo, double[][] ks);

	private const int Dziennik = 40;

	private static readonly string[] Wpisy = { "operacja", "rozstawienie", "meldunek", "służba", "ALARM", "alarm" };

	public static Dictionary<string, Ob> Zbuduj(Baza b, Kto k, string op)
	{
		var w = new Dictionary<string, Ob>();
		Dictionary<string, Wiersz> ludzie = b.Q("SELECT id,stopien,imie,nazwisko FROM konta WHERE sztab=?", k.Sztab).ToDictionary(x => x.S("id"));
		foreach (Wiersz x in b.Q("SELECT * FROM punkty WHERE operacja=? ORDER BY czas", op))
		{
			string rodz = x.S("rodzaj");
			w["p" + x.S("id")] = new Ob("punkt", Kategoria(rodz), x.S("nazwa"), Rodzaj(rodz), "aktywny", k.Dowodzi ? x.S("autor") ?? "Sztab" : x["autor"] == null ? "Sztab" : "Teren", x.N("czas"), x.D("lat"), x.D("lon"), null);
		}
		foreach (Wiersz x in b.Q("SELECT o.*, j.nazwa jedn FROM obszary o LEFT JOIN jednostki j ON j.id=o.jednostka WHERE o.operacja=? ORDER BY o.czas", op))
		{
			bool zakaz = x.S("rodzaj") == "zakaz";
			string st = zakaz ? "zakaz wejścia" : x.S("stan") switch { "gotowy" => "przeszukany", "wtoku" => "w toku", _ => "wolny" };
			w["o" + x.S("id")] = new Ob("obszar", zakaz ? "utrudnienia" : "sektory", x.S("nazwa"), (zakaz ? "Strefa zakazana" : "Sektor") + (k.Dowodzi && x["jedn"] != null ? ", " + x.S("jedn") : ""), st, "Sztab", x.N("czas"), null, null, JsonSerializer.Deserialize<double[][]>(x.S("ksztalt")));
		}
		// Zgłoszenie z terenu trafia do gogli dopiero po „Przyjmij” w sztabie. Uczestnik widzi tylko własne, tak jak w programie.
		foreach (Wiersz x in b.Q("SELECT * FROM meldunki WHERE operacja=? AND przyjeto IS NOT NULL AND rodzaj<>'NFC' ORDER BY numer", op))
		{
			if (!k.Dowodzi && x.S("autor") != k.Id) continue;
			string rodz = x.S("rodzaj");
			w["m" + x.S("id")] = new Ob("meldunek", "zgloszenia", $"{Dowodzenie.Rodz(rodz)} {x.N("numer"):000}", Tresc(rodz, x.S("pola")), "przyjęty", k.Dowodzi && ludzie.TryGetValue(x.S("autor"), out Wiersz a) ? Rdzen.Nazwa(a) : "Ty", x.N("czas"), x.D("lat"), x.D("lon"), null);
		}
		// Alarm widzą wszyscy uczestnicy operacji, tak jak w telefonach. Odwołany znika.
		foreach (Wiersz x in b.Q("SELECT * FROM alarmy WHERE operacja=? AND odwolano IS NULL ORDER BY czas", op))
		{
			w["a" + x.S("id")] = new Ob("alarm", "zgloszenia", "ALARM: " + x.S("nazwa"), x.S("tresc"), x["potwierdzono"] == null ? "bez potwierdzenia" : "odebrany w sztabie", x.S("nazwa"), x.N("czas"), x.D("lat"), x.D("lon"), null);
		}
		if (k.Dowodzi)
		{
			// Meldunek albo zgłoszenie służby jeszcze nieprzyjęte nie może wyciec przez dziennik: wpis ma treść, więc zostaje tylko „Przyjęto”.
			foreach (Wiersz x in b.Q("SELECT * FROM (SELECT * FROM dziennik WHERE operacja=? AND rodzaj IN (" + string.Join(",", Wpisy.Select(_ => "?")) + ") AND NOT (rodzaj IN ('meldunek','alarm','służba') AND tekst NOT LIKE 'Przyjęto%') ORDER BY id DESC LIMIT " + Dziennik + ") ORDER BY id", new object[] { op }.Concat(Wpisy).ToArray()))
			{
				w["d" + x.N("id")] = new Ob("wpis", "dziennik", x.S("tekst"), "", "", x.S("autor"), x.N("czas"), x.D("lat"), x.D("lon"), null);
			}
		}
		return w;
	}

	/// <summary>Ile zgłoszeń czeka na decyzję sztabu. Sama liczba, bez treści, tylko dla dowodzących.</summary>
	public static int Czeka(Baza b, Kto k, string op) => !k.Dowodzi ? 0 : (int)(b.Jeden("SELECT count(*) n FROM meldunki WHERE operacja=? AND przyjeto IS NULL AND rodzaj<>'NFC'", op).N("n") + b.Jeden("SELECT count(*) n FROM zgloszenia WHERE operacja=? AND stan='czeka'", op).N("n"));

	public static string Kategoria(string rodzaj) => rodzaj switch
	{
		"sd" or "zbiorka" or "medyczny" or "zaopatrzenie" => "pomoc",
		"przeszkoda" or "zagrozenie" => "utrudnienia",
		"ladowisko" or "sluzba" => "transport",
		_ => "inne"
	};

	private static string Rodzaj(string r) => r switch
	{
		"sd" => "Stanowisko dowodzenia", "zbiorka" => "Punkt zbiórki", "medyczny" => "Punkt medyczny", "ladowisko" => "Lądowisko",
		"zaopatrzenie" => "Punkt zaopatrzenia", "obserwacja" => "Punkt obserwacyjny", "kontrolny" => "Punkt kontrolny", "ostatni" => "Ostatnio widziano",
		"zagrozenie" => "Zagrożenie", "slad" => "Ślad", "k9" => "Pies tropiący", "przeszkoda" => "Przeszkoda", "sluzba" => "Pozycja służby", _ => "Punkt"
	};

	/// <summary>Dane medyczne i raport końcowy zostają w programie sztabu. W goglach jest tylko informacja, że są.</summary>
	private static string Tresc(string rodz, string pola)
	{
		if (rodz == "MEDEVAC") return "Ewakuacja medyczna. Szczegóły w programie sztabu.";
		if (rodz == "RAPORT") return "Raport misji. Treść w programie sztabu.";
		var p = JsonSerializer.Deserialize<Dictionary<string, string>>(pola);
		string s = string.Join("\n", p.Where(x => !string.IsNullOrWhiteSpace(x.Value)).Select(x => Nazwa(x.Key) + ": " + x.Value));
		return s.Length > 500 ? s[..500] + "…" : s;
	}

	private static string Nazwa(string k) => k switch
	{
		"sytuacja" => "Sytuacja", "dzialania" => "Działania", "potrzeby" => "Potrzeby", "zamiar" => "Zamiar", "ile" => "Ile", "dzialanie" => "Działanie",
		"miejsce" => "Miejsce", "kto" => "Kto", "czas" => "Czas", "wyposazenie" => "Wyposażenie", "woda" => "Woda", "zywnosc" => "Żywność",
		"paliwo" => "Paliwo", "baterie" => "Baterie", "medyczne" => "Medyczne", _ => k
	};
}
