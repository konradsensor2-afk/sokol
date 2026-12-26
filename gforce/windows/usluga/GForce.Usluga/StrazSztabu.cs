using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Sokol.Straz;

namespace GForce.Usluga;

/// <summary>Strażnik ratowników: kto zamilkł, kto się nie rusza, kogo trzeba zmienić. Pilnuje też, ile sektora już przeszukano.</summary>
public sealed class StrazSztabu
{
	private readonly Rdzen r;
	private readonly Baza b;
	private readonly Dowodzenie d;
	private readonly string kat;
	private readonly long start = Rdzen.Teraz;
	private readonly object gate = new();
	private readonly Dictionary<string, Straznik> straznicy = new();
	private readonly Dictionary<string, (long t, List<StanCzlowieka> l)> ost = new();
	private readonly Dictionary<string, Pamiec> pamiec = new();

	/// <summary>Ślady bieżącej operacji w pamięci. Z bazy dochodzą tylko nowe wiersze, bo po kilku godzinach jest ich ponad milion.</summary>
	private sealed class Pamiec
	{
		public string Op, Znak;
		public long Wiersz, PokrT;
		public Dictionary<string, List<(long t, double la, double lo)>> Slady = new();
		public Dictionary<string, int> Pokr = new();
	}

	private Pamiec Doczytaj(string sztab, string op)
	{
		if (!pamiec.TryGetValue(sztab, out var m) || m.Op != op || b.Jeden("SELECT coalesce(max(rowid),0) n FROM slady").N("n") < m.Wiersz) pamiec[sztab] = m = new Pamiec { Op = op };
		var ruszone = new HashSet<string>();
		while (true)
		{
			var l = b.Q("SELECT rowid r, telefon, t, lat, lon FROM slady WHERE rowid>? AND operacja=? ORDER BY rowid LIMIT 50000", m.Wiersz, op);
			foreach (var x in l)
			{
				string k = x.S("telefon"); if (!m.Slady.TryGetValue(k, out var s)) m.Slady[k] = s = new(); var p = (x.N("t"), x.D("lat").Value, x.D("lon").Value);
				if (s.Count > 0 && s[^1].t > p.Item1) ruszone.Add(k); s.Add(p); m.Wiersz = x.N("r");
			}
			if (l.Count < 50000) break;
		}
		foreach (string k in ruszone) m.Slady[k].Sort((a, c) => a.t.CompareTo(c.t)); // spóźnione paczki z lasu bez zasięgu
		return m;
	}

	public StrazSztabu(Rdzen r, Dowodzenie d, string kat) { this.r = r; b = r.B; this.d = d; this.kat = kat; }

	private static long T => Rdzen.Teraz;

	private Straznik Dla(string sztab)
	{
		if (straznicy.TryGetValue(sztab, out var s)) return s;
		s = new Straznik(Path.Combine(kat, "straz-" + string.Concat(sztab.Where(char.IsLetterOrDigit)) + ".json"), start);
		s.Nowe += x => { Wiersz o = d.Biezaca(sztab); if (o != null) { r.Dz(o.S("id"), "strażnik", Straznik.Opis(x, T), "Strażnik", x.Lat, x.Lon); r.Zmiana(sztab); } };
		return straznicy[sztab] = s;
	}

	public static Dictionary<string, List<(long t, double la, double lo)>> Slady(Baza b, string op, long od) =>
		b.Q("SELECT telefon, t, lat, lon FROM slady WHERE operacja=? AND t>? ORDER BY telefon, t", op, od).GroupBy(x => x.S("telefon")).ToDictionary(g => g.Key, g => g.Select(x => (x.N("t"), x.D("lat").Value, x.D("lon").Value)).ToList());

	public static List<(double la, double lo)> Ring(string ksztalt)
	{
		try { return JsonSerializer.Deserialize<List<double[]>>(ksztalt).Where(p => p.Length >= 2).Select(p => (p[0], p[1])).ToList(); }
		catch (JsonException) { return new(); }
	}

	public object Stan(Kto k)
	{
		if (!k.Dowodzi) throw new Blad(403, "Strażnika obsługuje dowództwo.");
		lock (gate)
		{
			var s = Dla(k.Sztab); var u = s.Ustawienia; long t = T; Wiersz o = d.Biezaca(k.Sztab);
			(long t, List<StanCzlowieka> l) w = (t, new()); var pokr = new Dictionary<string, int>();
			if (o != null && o.S("stan") == "trwa")
			{
				if (!ost.TryGetValue(k.Sztab, out w) || t - w.t is < 0 or >= 5000)
				{
					long poczatek = o.N("start"); var m = Doczytaj(k.Sztab, o.S("id"));
					var ludzie = b.Q("SELECT t.id,t.znak,u.ostatnio FROM telefony t JOIN urzadzenia u ON u.id=t.id AND u.konto=t.konto WHERE t.sztab=? AND t.woperacji=1 AND u.odlaczono IS NULL ORDER BY t.znak", k.Sztab).Select(x =>
					{
						var sl = m.Slady.GetValueOrDefault(x.S("id")) ?? new(); int i = sl.Count; while (i > 0 && sl[i - 1].t > t - 3 * 3600000L) i--;
						return new Czlowiek { Id = x.S("id"), Nazwa = x.S("znak"), Kontakt = x.N("ostatnio"), Wejscie = sl.Count > 0 ? Math.Max(poczatek, sl[0].t) : Math.Max(poczatek, start), Punkty = sl.Skip(Math.Max(0, Math.Min(i, sl.Count - 1))).Select(p => new Punkt(p.t, p.la, p.lo, 12)).ToList() };
					}).ToList();
					w = (t, s.Ocen(o.S("id"), ludzie, t)); ost[k.Sztab] = w;
					var obsz = b.Q("SELECT id, ksztalt FROM obszary WHERE operacja=? AND rodzaj<>'zakaz' ORDER BY id", o.S("id")); string znak = string.Join("|", obsz.Select(x => x.S("id") + x.S("ksztalt")));
					if (m.Znak != znak || t - m.PokrT is < 0 or >= 30000) { m.Pokr = obsz.ToDictionary(x => x.S("id"), x => Pokrycie.Licz(Ring(x.S("ksztalt")), m.Slady.Values).procent); m.Znak = znak; m.PokrT = t; }
				}
				pokr = pamiec.GetValueOrDefault(k.Sztab)?.Pokr ?? pokr;
			}
			else pamiec.Remove(k.Sztab);
			return new { teraz = t, u.wl, u.cisza, u.bezruch, u.zmiana, pokrycie = pokr, ludzie = w.l.Select(x => new { id = x.Id, nazwa = x.Nazwa, kontakt = x.Kontakt, stoi = x.Stoi, wterenie = x.WTerenie, odpoczywa = x.Odpoczywa, alarm = x.Alarm, od = x.Od, lat = x.Lat, lon = x.Lon, opis = x.Alarm == "" ? "" : Straznik.Opis(x, t) }) };
		}
	}

	public object Rob(Kto k, string id, string co, JsonElement e)
	{
		if (!k.Dowodzi) throw new Blad(403, "Strażnika obsługuje dowództwo.");
		lock (gate)
		{
			var s = Dla(k.Sztab);
			if (id == "ustaw")
			{
				if (s.Ustaw(e.Tak("wl"), (int)e.L("cisza").GetValueOrDefault(), (int)e.L("bezruch").GetValueOrDefault(), (int)e.L("zmiana").GetValueOrDefault()) is { } zle) throw new Blad(400, zle);
				r.Hist(k.Sztab, k, "strażnik ratowników", null, e.Tak("wl") ? "włączony" : "wyłączony", "wykonano");
			}
			else
			{
				Wiersz o = d.Biezaca(k.Sztab) ?? throw new Blad(409, "Nie ma operacji."), x = b.Jeden("SELECT znak FROM telefony WHERE id=? AND sztab=?", id ?? "", k.Sztab) ?? throw new Blad(404, "Nie ma takiej osoby.");
				string rodzaj = co == "ok" ? e.T("rodzaj", 10) : "", tekst;
				if (co == "ok" && rodzaj is "cisza" or "bezruch" or "zmiana") { s.Sprawdzony(id, rodzaj, T); tekst = $"Sprawdzono: {x.S("znak")} ({(rodzaj == "cisza" ? "brak kontaktu" : rodzaj == "bezruch" ? "bezruch" : "czas na zmianę")})"; }
				else if (co is "odpoczynek" or "powrot") { s.Odpoczynek(id, co == "odpoczynek", T); tekst = x.S("znak") + (co == "odpoczynek" ? " odpoczywa" : " wraca do operacji"); }
				else throw new Blad(400, "Nieznana czynność.");
				r.Dz(o.S("id"), "strażnik", tekst, k.Nazwa); r.Zmiana(k.Sztab);
			}
			ost.Remove(k.Sztab); return new { ok = true };
		}
	}
}
