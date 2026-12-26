using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Sokol.Straz;

public record struct Punkt(long T, double Lat, double Lon, double Acc);

public class Czlowiek
{
	public string Id = "", Nazwa = "";
	/// <summary>Kontakt – ostatni znak życia telefonu. Wejscie – od kiedy jest w akcji.</summary>
	public long Kontakt, Wejscie;
	/// <summary>Od najstarszego do najnowszego.</summary>
	public List<Punkt> Punkty = new();
}

public class StanCzlowieka
{
	public string Id { get; set; }
	public string Nazwa { get; set; }
	public long Kontakt { get; set; }
	/// <summary>Od kiedy stoi w miejscu; 0 – brak pozycji.</summary>
	public long Stoi { get; set; }
	public long WTerenie { get; set; }
	/// <summary>Od kiedy odpoczywa; 0 – jest w terenie.</summary>
	public long Odpoczywa { get; set; }
	/// <summary>"", "cisza", "bezruch" albo "zmiana".</summary>
	public string Alarm { get; set; } = "";
	public long Od { get; set; }
	public double? Lat { get; set; }
	public double? Lon { get; set; }
	public long PozT { get; set; }
}

/// <summary>
/// Pilnuje ratowników po stronie sztabu: kto zamilkł, kto się nie rusza, kogo trzeba zmienić.
/// Niczego nie odwołuje sam. „Sprawdzone” klika człowiek, a gdy nic się nie zmieni, ostrzeżenie wraca.
/// </summary>
public sealed class Straznik
{
	public class Dane
	{
		public string Akcja { get; set; } = "";
		public bool Wl { get; set; } = true;
		public int Cisza { get; set; } = 15;
		public int Bezruch { get; set; } = 20;
		public int Zmiana { get; set; } = 6;
		public Dictionary<string, long> Sprawdzone { get; set; } = new();
		public Dictionary<string, long> Odpoczynek { get; set; } = new();
		public Dictionary<string, long> Powrot { get; set; } = new();
	}

	private readonly object gate = new();
	private readonly string plik;
	private readonly long start;
	private readonly HashSet<string> zgloszone = new();
	private Dane d = new();

	/// <summary>Pierwsze pojawienie się ostrzeżenia, do dziennika akcji.</summary>
	public event Action<StanCzlowieka> Nowe;

	public Straznik(string plik, long teraz)
	{
		this.plik = plik; start = teraz;
		try { if (File.Exists(plik)) d = JsonSerializer.Deserialize<Dane>(File.ReadAllText(plik)) ?? new(); }
		catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { d = new(); }
		d.Sprawdzone ??= new(); d.Odpoczynek ??= new(); d.Powrot ??= new();
	}

	public (bool wl, int cisza, int bezruch, int zmiana) Ustawienia { get { lock (gate) return (d.Wl, d.Cisza, d.Bezruch, d.Zmiana); } }

	/// <summary>Zwraca opis błędu albo null.</summary>
	public string Ustaw(bool wl, int cisza, int bezruch, int zmiana)
	{
		if (cisza is < 1 or > 240 || bezruch is < 1 or > 240) return "Podaj od 1 do 240 minut.";
		if (zmiana is < 1 or > 24) return "Czas do zmiany: od 1 do 24 godzin.";
		lock (gate) { d.Wl = wl; d.Cisza = cisza; d.Bezruch = bezruch; d.Zmiana = zmiana; Zapisz(); }
		return null;
	}

	public void Sprawdzony(string id, string rodzaj, long teraz) { lock (gate) { d.Sprawdzone[id + "|" + rodzaj] = teraz; Zapisz(); } }

	public void Odpoczynek(string id, bool tak, long teraz)
	{
		lock (gate)
		{
			if (tak) d.Odpoczynek.TryAdd(id, teraz);
			else if (d.Odpoczynek.Remove(id)) d.Powrot[id] = teraz;
			Zapisz();
		}
	}

	private void Zapisz()
	{
		try { File.WriteAllText(plik + ".tmp", JsonSerializer.Serialize(d)); File.Move(plik + ".tmp", plik, true); }
		catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* działa dalej z pamięci */ }
	}

	private static double Metry(Punkt a, Punkt b)
	{
		const double r = Math.PI / 180;
		double y = (a.Lat - b.Lat) * r, x = (a.Lon - b.Lon) * r * Math.Cos((a.Lat + b.Lat) / 2 * r);
		return 6371000 * Math.Sqrt(x * x + y * y);
	}

	/// <summary>Od kiedy ktoś jest w jednym miejscu. Pojedyncze skoki GPS pod drzewami nie liczą się jako ruch.</summary>
	public static long StoiOd(List<Punkt> p)
	{
		int i = p.Count - 1; while (i >= 0 && p[i].Acc > 60) i--;
		if (i < 0) return 0;
		// punkt odniesienia to mediana kilku ostatnich pozycji, bo ostatnia sama może być skokiem GPS
		var kon = new List<Punkt>(); for (int j = i; j >= 0 && kon.Count < 7; j--) if (p[j].Acc <= 60) kon.Add(p[j]);
		var ost = new Punkt(p[i].T, kon.Select(x => x.Lat).OrderBy(x => x).ElementAt(kon.Count / 2), kon.Select(x => x.Lon).OrderBy(x => x).ElementAt(kon.Count / 2), kon.Select(x => x.Acc).OrderBy(x => x).ElementAt(kon.Count / 2));
		long od = ost.T; int daleko = 0;
		for (; i >= 0; i--)
		{
			if (p[i].Acc > 60) continue;
			if (Metry(p[i], ost) > Math.Max(30, p[i].Acc + ost.Acc)) { if (++daleko >= 5) break; }
			else { daleko = 0; od = p[i].T; }
		}
		return od;
	}

	public List<StanCzlowieka> Ocen(string akcja, List<Czlowiek> ludzie, long teraz)
	{
		var wyn = new List<StanCzlowieka>(); var nowe = new List<StanCzlowieka>();
		lock (gate)
		{
			if (d.Akcja != akcja) { d.Akcja = akcja; d.Sprawdzone.Clear(); d.Odpoczynek.Clear(); d.Powrot.Clear(); zgloszone.Clear(); Zapisz(); }
			foreach (var c in ludzie)
			{
				var s = new StanCzlowieka { Id = c.Id, Nazwa = c.Nazwa, Kontakt = c.Kontakt, WTerenie = d.Powrot.TryGetValue(c.Id, out long pw) ? pw : c.Wejscie, Odpoczywa = d.Odpoczynek.GetValueOrDefault(c.Id) };
				if (c.Punkty.Count > 0) { var o = c.Punkty[^1]; s.Lat = o.Lat; s.Lon = o.Lon; s.PozT = o.T; s.Stoi = StoiOd(c.Punkty); }
				if (d.Wl && s.Odpoczywa == 0)
				{
					// po starcie serwera i po wejściu do akcji zegar liczy od nowa
					long poczatek = Math.Max(start, s.WTerenie);
					if (Minelo("cisza", Math.Max(c.Kontakt, poczatek), d.Cisza * 60000L)) { s.Alarm = "cisza"; s.Od = c.Kontakt; }
					else if (s.Stoi > 0 && Minelo("bezruch", Math.Max(s.Stoi, d.Powrot.GetValueOrDefault(c.Id)), d.Bezruch * 60000L)) { s.Alarm = "bezruch"; s.Od = s.Stoi; }
					else if (Minelo("zmiana", s.WTerenie, d.Zmiana * 3600000L, 3600000L)) { s.Alarm = "zmiana"; s.Od = s.WTerenie; }
					}
				// do dziennika tylko wtedy, gdy ostrzeżenie dopiero się pojawiło
				zgloszone.RemoveWhere(x => x.StartsWith(s.Id + "|") && x != s.Id + "|" + s.Alarm);
				if (s.Alarm != "" && zgloszone.Add(s.Id + "|" + s.Alarm)) nowe.Add(s);
				wyn.Add(s);

				bool Minelo(string rodzaj, long od, long limit, long przypomnij = 0)
				{
					long ok = d.Sprawdzone.GetValueOrDefault(c.Id + "|" + rodzaj);
					return teraz - od >= limit && (ok < od || teraz - ok >= (przypomnij > 0 ? przypomnij : limit));
				}
			}
		}
		foreach (var s in nowe) Nowe?.Invoke(s);
		return wyn;
	}

	public static string Opis(StanCzlowieka s, long teraz)
	{
		long m = Math.Max(0, teraz - s.Od) / 60000; string ile = s.Od <= 0 ? "" : m < 120 ? $"{m} min" : $"{m / 60} h {m % 60:00} min";
		return s.Alarm switch
		{
			"cisza" => s.Od <= 0 ? s.Nazwa + ": brak kontaktu od wejścia do akcji" : s.Nazwa + ": brak kontaktu od " + ile,
			"bezruch" => s.Nazwa + ": nie rusza się od " + ile,
			"zmiana" => s.Nazwa + ": w terenie od " + ile + ", czas na zmianę",
			_ => s.Nazwa
		};
	}
}
