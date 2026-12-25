using System.Collections.Generic;
using System.Globalization;

namespace GForce;

public static class Wojsko
{
	private static readonly Dictionary<string, string> St = new Dictionary<string, string>
	{
		["szeregowy"] = "szer.",
		["starszy szeregowy"] = "st. szer.",
		["kapral"] = "kpr.",
		["starszy kapral"] = "st. kpr.",
		["plutonowy"] = "plut.",
		["sierżant"] = "sierż.",
		["starszy sierżant"] = "st. sierż.",
		["sierżant sztabowy"] = "sierż. szt.",
		["młodszy chorąży"] = "mł. chor.",
		["chorąży"] = "chor.",
		["starszy chorąży"] = "st. chor.",
		["starszy chorąży sztabowy"] = "st. chor. szt.",
		["podporucznik"] = "ppor.",
		["porucznik"] = "por.",
		["kapitan"] = "kpt.",
		["major"] = "mjr",
		["podpułkownik"] = "ppłk",
		["pułkownik"] = "płk",
		["generał brygady"] = "gen. bryg.",
		["generał"] = "gen.",
		["druh"] = "dh",
		["druhna"] = "dhna",
		["posterunkowy"] = "post.",
		["starszy posterunkowy"] = "st. post.",
		["młodszy aspirant"] = "mł. asp.",
		["aspirant"] = "asp.",
		["starszy aspirant"] = "st. asp.",
		["podkomisarz"] = "podkom.",
		["komisarz"] = "kom.",
		["inspektor"] = "insp.",
		["strażak"] = "str.",
		["ogniomistrz"] = "ogn."
	};

	public static readonly (string s, string o)[] Slownik = new (string, string)[19]
	{
		("DTG", "grupa data-czas: dzień, godzina, strefa, miesiąc, rok"),
		("MGRS", "wojskowa siatka współrzędnych"),
		("RO", "rejon operacji"),
		("SD", "stanowisko dowodzenia"),
		("PZ", "punkt zbiórki"),
		("PO", "punkt obserwacyjny"),
		("PK", "punkt kontrolny"),
		("PM", "punkt medyczny"),
		("LZ", "lądowisko"),
		("PZA", "punkt zaopatrzenia"),
		("SZ", "strefa zakazana"),
		("AZ", "azymut"),
		("FRAGO", "rozkaz w trakcie operacji"),
		("OPORD", "rozkaz operacyjny, całe zadanie"),
		("WARNO", "zapowiedź rozkazu"),
		("SITREP", "meldunek o sytuacji"),
		("SALUTE", "meldunek z obserwacji"),
		("MEDEVAC", "ewakuacja medyczna"),
		("LOGSTAT", "stan zaopatrzenia")
	};

	public static string Stopien(string s)
	{
		s = (s ?? "").Trim();
		return St.GetValueOrDefault(s.ToLower(), s);
	}

	public static string Duza(string s)
	{
		s = (s ?? "").Trim();
		if (!(s != "") || !(s == s.ToLower()))
		{
			return s;
		}
		return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(s);
	}
}
