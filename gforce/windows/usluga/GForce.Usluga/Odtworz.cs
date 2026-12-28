using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sokol.Straz;

namespace GForce.Usluga;

/// <summary>Odtwarzanie zakończonej operacji i jej ocena. Odtwarzacz to jeden plik HTML: działa bez internetu i niczego nie pobiera.</summary>
public sealed class Odtworz(Rdzen r, Dowodzenie d)
{
	public static readonly (string k, string t)[] Kryteria = new (string, string)[6]
	{
		("dowodzenie", "Dowodzenie i podział zadań"), ("lacznosc", "Łączność i meldunki"), ("reakcja", "Szybkość reakcji"), ("teren", "Przeszukanie terenu"), ("bezpieczenstwo", "Bezpieczeństwo ludzi"), ("medyczne", "Pomoc poszkodowanym")
	};

	private const int MaxPozycji = 2500, MaxZdarzen = 5000;

	private readonly Baza b = r.B;

	private Wiersz Zakonczona(Kto k, string id)
	{
		if (!k.Dowodzi) throw new Blad(403, "Przebieg operacji ogląda dowództwo.");
		Wiersz o = b.Jeden("SELECT * FROM operacje WHERE id=? AND sztab=?", id ?? "", k.Sztab) ?? throw new Blad(404, "Nie ma takiej operacji.");
		if (o.S("stan") != "zakończona") throw new Blad(409, "Najpierw zakończ operację.");
		if (o.N("start") == 0) throw new Blad(409, "Ta operacja nigdy nie wystartowała, więc nie ma czego odtwarzać.");
		return o;
	}

	/// <summary>Alarm nadany przez sztab jest od razu odebrany, więc nie mówi nic o szybkości reakcji.</summary>
	private static bool ZeSztabu(Wiersz x) => x.S("potwierdzil") != null && x.S("potwierdzil") == x.S("nazwa");

	private static string Ile(long ms)
	{
		TimeSpan t = TimeSpan.FromMilliseconds(Math.Max(0, ms));
		return t.TotalMinutes < 1 ? t.Seconds + " s" : t.TotalHours < 1 ? $"{t.Minutes} min {t.Seconds:00} s" : $"{(int)t.TotalHours} h {t.Minutes:00} min";
	}

	/// <summary>Tylko to, co da się policzyć z zapisanych danych. Czego program nie mierzy, tego tu nie ma.</summary>
	public static List<string[]> Wyniki(Baza b, Wiersz o)
	{
		string op = o.S("id");
		long start = o.N("start"), kon = o.N("koniec") > 0 ? o.N("koniec") : Rdzen.Teraz;
		List<string[]> w = new List<string[]>();
		void P(string n, string v) => w.Add(new string[2] { n, v });
		var sl = StrazSztabu.Slady(b, op, 0).Select(x => x.Value.Where(p => p.t >= start && p.t <= kon).ToList()).Where(x => x.Count > 0).ToList();
		P("Czas trwania", start > 0 ? Ile(kon - start) : "–");
		P("Osób ze śladem", sl.Count.ToString());
		P("Przebyta droga, razem", (sl.Sum(Raport.Droga) / 1000).ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " km");
		List<Wiersz> al = b.Q("SELECT * FROM alarmy WHERE operacja=?", op).Where(x => !ZeSztabu(x)).ToList();
		long[] cz = al.Where(x => x["potwierdzono"] != null).Select(x => Math.Max(0, x.N("potwierdzono") - x.N("czas"))).OrderBy(x => x).ToArray();
		P("Alarmy z terenu", al.Count.ToString());
		if (cz.Length > 0)
		{
			P("Odbiór alarmu, najdłużej", Ile(cz[^1]));
			if (cz.Length > 1) P("Odbiór alarmu, zwykle (mediana)", Ile(cz.Length % 2 == 1 ? cz[cz.Length / 2] : (cz[cz.Length / 2 - 1] + cz[cz.Length / 2]) / 2));
		}
		int bez = al.Count(x => x["potwierdzono"] == null && x["odwolano"] == null);
		if (bez > 0) P("Alarmy bez odpowiedzi sztabu", bez.ToString());
		List<Wiersz> od = b.Q("SELECT x.stan FROM odpowiedzi x JOIN rozkazy r ON r.id=x.rozkaz WHERE r.operacja=? AND r.odwolany IS NULL", op);
		P("Rozkazy", b.Jeden("SELECT count(*) n FROM rozkazy WHERE operacja=?", op).N("n").ToString());
		if (od.Count > 0)
		{
			P("Rozkazy wykonane", $"{od.Count(x => x.S("stan") == "wykonany")} z {od.Count} odbiorców");
			P("Rozkazy bez odpowiedzi", $"{od.Count(x => x.S("stan") is "wysłany" or "dostarczony")} z {od.Count} odbiorców");
		}
		P("Meldunki", b.Jeden("SELECT count(*) n FROM meldunki WHERE operacja=?", op).N("n").ToString());
		List<Wiersz> se = b.Q("SELECT stan FROM obszary WHERE operacja=? AND rodzaj<>'zakaz'", op);
		if (se.Count > 0) P("Sektory przeszukane", $"{se.Count(x => x.S("stan") == "gotowy")} z {se.Count}");
		if (o.S("misja") is { Length: > 0 } mj)
		{
			List<Dowodzenie.Zad> z = JsonSerializer.Deserialize<Dowodzenie.Misja>(mj, new JsonSerializerOptions(JsonSerializerDefaults.Web)).Zadania;
			if (z.Count > 0) P("Zadania scenariusza", $"{z.Count(x => x.Stan == "wykonane")} z {z.Count}, {z.Where(x => x.Stan == "wykonane").Sum(x => x.Pkt)} z {z.Sum(x => x.Pkt)} pkt");
		}
		return w;
	}

	public static (List<object[]> punkty, string dobrze, string poprawic, string autor)? Ocena(Baza b, string op)
	{
		Wiersz x = b.Jeden("SELECT * FROM oceny WHERE operacja=?", op);
		if (x == null) return null;
		using JsonDocument j = JsonDocument.Parse(x.S("punkty"));
		return (Kryteria.Select(k => new object[2] { k.t, j.RootElement.TryGetProperty(k.k, out JsonElement v) ? v.GetInt32() : 0 }).ToList(), x.S("dobrze"), x.S("poprawic"), x.S("autor"));
	}

	public object Pokaz(Kto k, string id)
	{
		Wiersz o = Zakonczona(k, id);
		Wiersz x = b.Jeden("SELECT * FROM oceny WHERE operacja=?", id);
		using JsonDocument j = JsonDocument.Parse(x?.S("punkty") ?? "{}");
		return new
		{
			wyniki = Wyniki(b, o),
			kryteria = Kryteria.Select(q => new { q.k, q.t, p = j.RootElement.TryGetProperty(q.k, out JsonElement v) ? v.GetInt32() : 0 }).ToArray(),
			dobrze = x?.S("dobrze") ?? "",
			poprawic = x?.S("poprawic") ?? "",
			autor = x?.S("autor")
		};
	}

	public object Ocen(Kto k, string id, JsonElement e)
	{
		Zakonczona(k, id);
		Dictionary<string, int> p = new Dictionary<string, int>();
		if (e.TryGetProperty("punkty", out JsonElement pk) && pk.ValueKind == JsonValueKind.Object)
		{
			foreach (var q in Kryteria)
			{
				if (!pk.TryGetProperty(q.k, out JsonElement v)) continue;
				if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out int n) || n < 0 || n > 5) throw new Blad(400, q.t + ": ocena od 1 do 5 albo pusto.");
				if (n > 0) p[q.k] = n;
			}
		}
		string dob = e.T("dobrze", 2000, wymagane: false, null, wiele: true), pop = e.T("poprawic", 2000, wymagane: false, null, wiele: true);
		if (p.Count == 0 && dob == "" && pop == "") throw new Blad(400, "Wpisz choć jedną ocenę albo uwagę.");
		b.Tx(() =>
		{
			b.W("INSERT INTO oceny(operacja,punkty,dobrze,poprawic,autor,czas) VALUES(?,?,?,?,?,?) ON CONFLICT(operacja) DO UPDATE SET punkty=excluded.punkty, dobrze=excluded.dobrze, poprawic=excluded.poprawic, autor=excluded.autor, czas=excluded.czas", id, JsonSerializer.Serialize(p), dob, pop, k.Nazwa, Rdzen.Teraz);
			r.Hist(k.Sztab, k, "ocena operacji", null, b.Jeden("SELECT kryptonim FROM operacje WHERE id=?", id).S("kryptonim"), "zapisano");
			return 0;
		});
		r.Zmiana(k.Sztab);
		return new { ok = true };
	}

	private static string Zasob(string n)
	{
		using Stream s = typeof(Odtworz).Assembly.GetManifestResourceStream("www/" + n);
		return new StreamReader(s, Encoding.UTF8).ReadToEnd().Replace("\r\n", "\n");
	}

	public object Strona(Kto k, string id)
	{
		Wiersz o = Zakonczona(k, id);
		long start = o.N("start"), kon = Math.Max(o.N("koniec"), start + 1000);
		var tele = b.Q("SELECT id,znak FROM telefony WHERE sztab=?", k.Sztab).ToDictionary(x => x.S("id"), x => x.S("znak"));
		var osoby = b.Q("SELECT id,imie,nazwisko,stopien,login FROM konta WHERE sztab=?", k.Sztab).ToDictionary(x => x.S("id"), x => Rdzen.Nazwa(x));
		var ludzie = StrazSztabu.Slady(b, id, 0).Select(x =>
		{
			var l = x.Value.Where(p => p.t >= start && p.t <= kon).ToList();
			int co = Math.Max(1, (int)Math.Ceiling(l.Count / (double)MaxPozycji));
			return new { n = tele.GetValueOrDefault(x.Key, "telefon usunięty"), p = l.Where((_, i) => i % co == 0 || i == l.Count - 1).Select(p => new double[3] { p.t, Math.Round(p.la, 6), Math.Round(p.lo, 6) }).ToArray() };
		}).Where(x => x.p.Length > 0).OrderBy(x => x.n, StringComparer.Ordinal).ToArray();
		List<Zd> zd = new List<Zd>();
		foreach (Wiersz x in b.Q("SELECT * FROM dziennik WHERE operacja=? ORDER BY czas", id))
		{
			string rodz = x.S("rodzaj"), t = x.S("tekst");
			// SOS z telefonu i jego odbiór są niżej, dokładniej, z tabeli alarmów
			if (rodz == "ALARM" && (t.StartsWith("SOS: ") || t.StartsWith("Alarm ze sztabu: ") || t.StartsWith("Potwierdzono alarm: "))) continue;
			bool wazne = rodz.Equals("alarm", StringComparison.OrdinalIgnoreCase);
			zd.Add(new Zd(x.N("czas"), wazne ? "uwaga" : rodz, rodz == "jednostka" ? "formacja" : rodz.ToLowerInvariant(), t, x.S("autor"), x.D("lat"), x.D("lon"), null));
		}
		foreach (Wiersz x in b.Q("SELECT * FROM alarmy WHERE operacja=?", id))
		{
			long? ko = ZeSztabu(x) ? x.N("czas") + 60000 : x["potwierdzono"] != null ? x.N("potwierdzono") : x["odwolano"] != null ? x.N("odwolano") : null;
			zd.Add(new Zd(x.N("czas"), "alarm", ZeSztabu(x) ? "alarm ze sztabu" : "ALARM SOS", x.S("tresc"), x.S("nazwa"), x.D("lat"), x.D("lon"), ko));
			if (x["potwierdzono"] != null && !ZeSztabu(x)) zd.Add(new Zd(x.N("potwierdzono"), "odbior", "alarm odebrany", $"{x.S("nazwa")}: po {Ile(x.N("potwierdzono") - x.N("czas"))}", x.S("potwierdzil"), null, null, null));
		}
		// prywatnych wiadomości nie ma tu nigdy, a z kanałów formacji tylko te, które ta osoba widzi w programie
		foreach (Wiersz x in b.Q("SELECT * FROM wiadomosci WHERE operacja=?", id))
		{
			string kan = x.S("kanal");
			if (kan.StartsWith("k:") || !(d.DlaMnie(kan, k.Id, k.Jednostka, k.Sztab) || x.S("autor") == k.Id)) continue;
			string t = x.S("tresc");
			zd.Add(new Zd(x.N("czas"), "czat", "czat", string.IsNullOrEmpty(t) ? "(zdjęcie lub nagranie)" : t, osoby.GetValueOrDefault(x.S("autor") ?? "", "konto usunięte"), null, null, null));
		}
		zd = zd.Where(x => x.t >= start && x.t <= kon).OrderBy(x => x.t).ToList();
		int razem = zd.Count;
		if (razem > MaxZdarzen) zd = zd.Where(x => x.r == "alarm").Concat(zd.Where(x => x.r != "alarm").Take(MaxZdarzen)).OrderBy(x => x.t).ToList();
		var oc = Ocena(b, id);
		object dane = new
		{
			nazwa = "Przebieg: " + o.S("kryptonim"),
			opis = o.S("rodzaj") + (o.S("miejsce") is { Length: > 0 } m ? ", " + m : "") + ", " + DateTimeOffset.FromUnixTimeMilliseconds(start).LocalDateTime.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) + (razem > zd.Count ? $". Pokazano {zd.Count} z {razem} zdarzeń" : ""),
			od = start, @do = kon, ludzie, zd,
			sektory = b.Q("SELECT * FROM obszary WHERE operacja=?", id).Select(x => new { n = x.S("nazwa"), z = x.S("rodzaj") == "zakaz", od = x.N("czas"), r = StrazSztabu.Ring(x.S("ksztalt")).Select(p => new double[2] { p.la, p.lo }).ToArray() }).Where(x => x.r.Length > 2).ToArray(),
			punkty = b.Q("SELECT * FROM punkty WHERE operacja=?", id).Select(x => new { n = x.S("nazwa"), la = x.D("lat"), lo = x.D("lon"), od = x.N("czas") }).ToArray(),
			wyniki = Wyniki(b, o),
			ocena = oc == null ? null : new { oc.Value.punkty, oc.Value.dobrze, oc.Value.poprawic, oc.Value.autor }
		};
		// domyślny koder zamienia < > & ' na \u..., więc tekst od ludzi nie zamknie znacznika script
		string json = JsonSerializer.Serialize(dane, new JsonSerializerOptions { Encoder = JavaScriptEncoder.Default }), js = Zasob("odtworz.js"), skrot = "sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(js)));
		string[] cz = Regex.Split(Zasob("odtworz.html"), "%(SKROT|TYTUL|DANE|SKRYPT)%");
		for (int i = 1; i < cz.Length; i += 2) cz[i] = cz[i] switch { "SKROT" => skrot, "TYTUL" => WebUtility.HtmlEncode("Przebieg: " + o.S("kryptonim")), "DANE" => json, _ => js };
		string nazwa = Regex.Replace(o.S("kryptonim") ?? "", @"[^\p{L}\d]+", "_").Trim('_');
		return new { html = string.Concat(cz), nazwa = $"przebieg_{(nazwa == "" ? "operacja" : nazwa)}_{DateTimeOffset.FromUnixTimeMilliseconds(start).LocalDateTime:yyyy-MM-dd}.html" };
	}

	private sealed record Zd(long t, string r, string nr, string x, string a, double? la, double? lo, long? ko);
}
