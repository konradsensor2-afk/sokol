using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sokol.Straz;

namespace GForce.Usluga;

/// <summary>Raport z operacji: jedna strona ze wszystkim w środku, do wydruku albo zapisania jako PDF.</summary>
public sealed class Raport
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
	private static readonly string[] Kolory = { "#1f6fd1", "#c2410c", "#15803d", "#a21caf", "#b45309", "#0e7490", "#be123c", "#4d7c0f", "#6d28d9", "#334155" };
	private static readonly Dictionary<string, string> Rodzaje = new() { ["SITREP"] = "Sytuacja", ["SALUTE"] = "Obserwacja", ["MEDEVAC"] = "Ewakuacja medyczna", ["LOGSTAT"] = "Zaopatrzenie", ["RAPORT"] = "Raport z działań", ["NFC"] = "Znacznik NFC", ["OPORD"] = "Rozkaz operacyjny", ["FRAGO"] = "Rozkaz", ["WARNO"] = "Zapowiedź" };
	private readonly Rdzen r;
	private readonly Baza b;
	private readonly Dowodzenie d;
	private readonly Telefony tel;

	public Raport(Rdzen r, Dowodzenie d, Telefony tel) { this.r = r; b = r.B; this.d = d; this.tel = tel; }

	private static string E(string x) => WebUtility.HtmlEncode(x ?? "");
	private static DateTime Cz(long t) => DateTimeOffset.FromUnixTimeMilliseconds(t).LocalDateTime;
	private static string Hm(long t) => t <= 0 ? "–" : Cz(t).ToString("dd.MM HH:mm", Inv);
	private static string Ile(long ms) { var t = TimeSpan.FromMilliseconds(Math.Max(0, ms)); return t.TotalHours < 1 ? t.Minutes + " min" : $"{(int)t.TotalHours} h {t.Minutes:00} min"; }
	private static string Km(double m) => m < 1000 ? $"{m:0} m" : (m / 1000).ToString("0.0", Inv).Replace('.', ',') + " km";
	private static string Ws(Wiersz x) => x.D("lat") is { } a && x.D("lon") is { } o ? a.ToString("0.00000", Inv) + ", " + o.ToString("0.00000", Inv) : "brak";
	private static string Rodz(string k) => Rodzaje.GetValueOrDefault(k ?? "", k);

	private static string Tab(string[] glowa, IEnumerable<string[]> w, string pusto)
	{
		var l = w.ToList(); if (l.Count == 0) return $"<p class=n>{E(pusto)}</p>";
		return "<div class=t><table><thead><tr>" + string.Concat(glowa.Select(x => "<th>" + E(x) + "</th>")) + "</tr></thead><tbody>" + string.Concat(l.Select(x => "<tr>" + string.Concat(x.Select(y => "<td>" + E(y) + "</td>")) + "</tr>")) + "</tbody></table></div>";
	}

	/// <summary>Długość śladu bez drgań na postoju i bez skoków GPS.</summary>
	internal static double Droga(List<(long t, double la, double lo)> p)
	{
		double s = 0; if (p.Count == 0) return 0; var k = p[0];
		foreach (var x in p) { double m = M(k, x), dt = Math.Max(1, (x.t - k.t) / 1000.0); if (m <= 8) continue; if (m > 200 && m / dt > 70) continue; s += m; k = x; }
		return s;
		static double M((long t, double la, double lo) a, (long t, double la, double lo) c) { const double r = Math.PI / 180; double y = (a.la - c.la) * r, x = (a.lo - c.lo) * r * Math.Cos((a.la + c.la) / 2 * r); return 6371000 * Math.Sqrt(x * x + y * y); }
	}

	private sealed record Protokol(string Nr, string Sluzba, string Przyjmuje, string Przekazuje, string Ustalenia, string Zalecenia, bool Zdjecia, long Czas);

	/// <summary>Numery wydanych protokołów, najnowsze pierwsze.</summary>
	public object Przekazania(Kto k, string id)
	{
		if (!k.Dowodzi) throw new Blad(403, "Protokoły widzi dowództwo.");
		return new { lista = b.Q("SELECT * FROM przekazania WHERE sztab=? AND operacja=? ORDER BY czas DESC", k.Sztab, id ?? "").Select(x => new { nr = x.N("numer") + "/" + x.N("rok"), sluzba = x.S("sluzba"), przyjmuje = x.S("przyjmuje"), autor = x.S("autor"), czas = x.N("czas") }).ToArray() };
	}

	/// <summary>Protokół przekazania z całą dokumentacją operacji. Bez czatu i bez wewnętrznej oceny.</summary>
	public object Przekaz(Kto k, string id, JsonElement e)
	{
		if (!k.Dowodzi) throw new Blad(403, "Dokumentację przekazuje dowództwo.");
		if (b.Jeden("SELECT 1 x FROM operacje WHERE id=? AND sztab=? AND start IS NOT NULL", id ?? "", k.Sztab) == null) throw new Blad(404, "Nie ma takiej operacji albo jeszcze się nie zaczęła.");
		string sluzba = e.T("sluzba", 120, wymagane: true, "służba"), kto = e.T("przyjmuje", 120), od = e.T("przekazuje", 120), ust = e.T("ustalenia", 3000, wymagane: false, null, wiele: true), zal = e.T("zalecenia", 3000, wymagane: false, null, wiele: true);
		r.Hamuj("przekaz:" + k.Id, 10, 60);
		return b.Tx(() =>
		{
			long czas = Rdzen.Teraz; int rok = Cz(czas).Year; long nr = b.Jeden("SELECT coalesce(max(numer),0)+1 n FROM przekazania WHERE sztab=? AND rok=?", k.Sztab, rok).N("n");
			b.W("INSERT INTO przekazania(id,sztab,operacja,rok,numer,sluzba,przyjmuje,autor,czas) VALUES(?,?,?,?,?,?,?,?,?)", Rdzen.Id(), k.Sztab, id, rok, nr, sluzba, kto, k.Nazwa, czas);
			r.Hist(k.Sztab, k, "przekazanie dokumentacji", null, sluzba, "protokół " + nr + "/" + rok);
			return Zrob(k, id, new Protokol(nr + "/" + rok, sluzba, kto, od == "" ? k.Nazwa : od, ust, zal, !e.Jest("zdjecia") || e.Tak("zdjecia"), czas));
		});
	}

	public object Zrob(Kto k, string id) => Zrob(k, id, null);

	private object Zrob(Kto k, string id, Protokol p)
	{
		if (!k.Dowodzi) throw new Blad(403, "Raport pobiera dowództwo.");
		Wiersz o = (string.IsNullOrEmpty(id) ? d.Biezaca(k.Sztab) : b.Jeden("SELECT * FROM operacje WHERE id=? AND sztab=?", id, k.Sztab)) ?? throw new Blad(404, "Nie ma takiej operacji.");
		string op = o.S("id"); long start = o.N("start"), kon = o.N("koniec") > 0 ? o.N("koniec") : Rdzen.Teraz;
		var konta = b.Q("SELECT id,imie,nazwisko,stopien,login FROM konta WHERE sztab=?", k.Sztab).ToDictionary(x => x.S("id"), x => Rdzen.Nazwa(x)); string Kto(string i) => i == null ? "" : konta.GetValueOrDefault(i, "konto usunięte");
		var tele = b.Q("SELECT id,znak,konto,funkcja FROM telefony WHERE sztab=?", k.Sztab).ToDictionary(x => x.S("id"));
		var jedn = b.Q("SELECT id,nazwa FROM jednostki WHERE sztab=?", k.Sztab).ToDictionary(x => x.S("id"), x => x.S("nazwa"));
		// pozycje sprzed startu (dojazd, test telefonu) psułyby mapę i kilometry
		var slady = StrazSztabu.Slady(b, op, 0).ToDictionary(x => x.Key, x => x.Value.Where(y => start == 0 || (y.t >= start && y.t <= kon)).ToList()).Where(x => x.Value.Count > 0).ToDictionary(x => x.Key, x => x.Value); var obszary = b.Q("SELECT * FROM obszary WHERE operacja=? ORDER BY czas", op); var punkty = b.Q("SELECT * FROM punkty WHERE operacja=? ORDER BY czas", op);
		var alarmy = b.Q("SELECT * FROM alarmy WHERE operacja=? ORDER BY czas", op); var meld = b.Q("SELECT * FROM meldunki WHERE operacja=? ORDER BY numer", op); var rozk = b.Q("SELECT * FROM rozkazy WHERE operacja=? ORDER BY numer", op); var dz = b.Q("SELECT * FROM dziennik WHERE operacja=? ORDER BY id", op);
		string Znak(string t) => tele.TryGetValue(t, out var x) ? x.S("znak") : "telefon usunięty";
		string Komu(string x) => x == "wszyscy" ? "wszyscy" : x.StartsWith("j:") ? jedn.GetValueOrDefault(x[2..], "formacja usunięta") : x.StartsWith("k:") ? Kto(x[2..]) : x;
		string zad = ""; try { using var j = JsonDocument.Parse(o.S("rozkaz") ?? "{}"); if (j.RootElement.TryGetProperty("zadanie", out var z) && z.ValueKind == JsonValueKind.String) zad = z.GetString(); } catch (JsonException) { }

		var s = new StringBuilder("<!doctype html><html lang=pl><meta charset=utf-8><meta http-equiv=Content-Security-Policy content=\"default-src 'none';style-src 'unsafe-inline';img-src data:;script-src '" + SkrotDruku + "'\"><title>" + (p == null ? "Raport: " : "Przekazanie: ")).Append(E(o.S("kryptonim"))).Append("</title>").Append(Styl).Append(p == null ? "<style>@page{@bottom-right{content:\"Strona \" counter(page) \" z \" counter(pages);font:11px Segoe UI,Arial}}</style>" : "<style>@page{@bottom-right{content:\"Strona \" counter(page) \" z \" counter(pages);font:11px Segoe UI,Arial}@bottom-left{content:\"Protokół przekazania " + p.Nr + "\";font:11px Segoe UI,Arial}}</style>").Append("<div class=dr><button id=dr>Drukuj albo zapisz PDF</button></div><main>");
		if (p != null) Naglowek(s, k, o, p, slady, obszary, alarmy, rozk, meld, dz, tele);
		s.Append($"<h1>Raport z operacji {E(o.S("kryptonim"))}</h1><p class=n>{E(o.S("rodzaj"))}{(o.S("miejsce") is { Length: > 0 } mi ? ", " + E(mi) : "")}. {(o.S("stan") == "zakończona" ? "Operacja zakończona." : "Operacja jeszcze trwa, raport jest częściowy.")} Zrobiono {Hm(Rdzen.Teraz)}.</p>");
		if (zad != "") s.Append("<p>").Append(E(zad)).Append("</p>");
		s.Append("<div class=k>"); foreach (var (a, c) in new[] { (Hm(start), "początek"), (o.N("koniec") > 0 ? Hm(kon) : "trwa", "koniec"), (start > 0 ? Ile(kon - start) : "–", "czas"), (slady.Count.ToString(), "osób ze śladem"), (Km(slady.Values.Sum(Droga)), "przeszli razem"), (alarmy.Count.ToString(), "alarmów") }) s.Append($"<div><b>{E(a)}</b><span>{E(c)}</span></div>"); s.Append("</div>");
		foreach (var a in alarmy.Where(x => x["potwierdzono"] == null && x["odwolano"] == null)) s.Append($"<p class=a><b>Niepotwierdzony alarm:</b> {E(a.S("nazwa"))}, {Hm(a.N("czas"))}, {E(a.S("tresc"))}</p>");
		if (p == null && o.S("stan") == "zakończona" && start > 0)
		{
			s.Append("<h2>Wyniki</h2>").Append(Tab(new[] { "Co", "Wynik" }, Odtworz.Wyniki(b, o), ""));
			if (Odtworz.Ocena(b, op) is { } oc)
			{
				s.Append("<h2>Ocena prowadzącego</h2>").Append(Tab(new[] { "Co", "Ocena" }, oc.punkty.Select(x => new[] { (string)x[0], (int)x[1] > 0 ? x[1] + " z 5" : "nie oceniano" }), ""));
				if (oc.dobrze != "") s.Append("<p><b>Co poszło dobrze:</b> ").Append(E(oc.dobrze)).Append("</p>");
				if (oc.poprawic != "") s.Append("<p><b>Co poprawić:</b> ").Append(E(oc.poprawic)).Append("</p>");
				s.Append("<p class=n>Ocenił: ").Append(E(oc.autor)).Append("</p>");
			}
		}
		s.Append("<h2>Mapa</h2>").Append(Mapa(slady, obszary, punkty, alarmy, Znak));
		s.Append("<h2>Sektory</h2>").Append(Tab(new[] { "Nazwa", "Formacja", "Stan", "Powierzchnia", "Blisko śladu" }, obszary.Where(x => x.S("rodzaj") != "zakaz").Select(x => { var (ha, p) = Pokrycie.Licz(StrazSztabu.Ring(x.S("ksztalt")), slady.Values); return new[] { x.S("nazwa"), jedn.GetValueOrDefault(x.S("jednostka") ?? "", "–"), x.S("stan") switch { "gotowy" => "przeszukany", "wtoku" => "w toku", _ => "nieprzeszukany" }, ha.ToString("0.0", Inv).Replace('.', ',') + " ha", p + "%" }; }), "Nie narysowano sektorów."));
		s.Append("<p class=n>„Blisko śladu” to część sektora do 15 m od czyjegoś śladu GPS. To szacunek. Nie dowodzi, że w terenie nikogo nie ma.</p>");
		s.Append("<h2>Miejsca na mapie</h2>").Append(Tab(new[] { "Czas", "Nazwa", "Miejsce" }, punkty.Select(x => new[] { Hm(x.N("czas")), x.S("nazwa"), Ws(x) }), "Nie zaznaczono miejsc."));
		s.Append("<h2>Ludzie</h2>").Append(Tab(new[] { "Znak", "Osoba", "Funkcja", "Pierwsza pozycja", "Ostatnia", "Droga" }, slady.OrderBy(x => Znak(x.Key), StringComparer.Ordinal).Select(x => new[] { Znak(x.Key), tele.TryGetValue(x.Key, out var t) ? Kto(t.S("konto")) : "", tele.TryGetValue(x.Key, out t) ? t.S("funkcja") : "", Hm(x.Value[0].t), Hm(x.Value[^1].t), Km(Droga(x.Value)) }), "Żaden telefon nie zapisał śladu."));
		s.Append("<h2>Alarmy</h2>").Append(Tab(new[] { "Czas", "Kto", "Treść", "Miejsce", "Odebrał" }, alarmy.Select(x => new[] { Hm(x.N("czas")), x.S("nazwa"), x.S("tresc"), Ws(x), x.S("potwierdzil") is { Length: > 0 } p ? p + ", " + Hm(x.N("potwierdzono")) + " (po " + Ile(x.N("potwierdzono") - x.N("czas")) + ")" : "NIKT" }), "Nie było alarmów."));
		var odp = b.Q("SELECT x.rozkaz,x.stan,count(*) n FROM odpowiedzi x JOIN rozkazy r ON r.id=x.rozkaz WHERE r.operacja=? GROUP BY x.rozkaz,x.stan", op).ToLookup(x => x.S("rozkaz"));
		s.Append("<h2>Rozkazy</h2>").Append(Tab(new[] { "Czas", "Rozkaz", "Dla kogo", "Treść", "Odpowiedzi" }, rozk.Select(x => new[] { Hm(x.N("czas")), Rodz(x.S("rodzaj")) + " " + x.N("numer").ToString("000", Inv) + (x["odwolany"] != null ? ", odwołany" : ""), Komu(x.S("dokogo")), x.S("tresc"), string.Join(", ", odp[x.S("id")].Select(y => y.S("stan") + ": " + y.N("n"))) }), "Nie wydano rozkazów."));
		s.Append("<h2>Meldunki</h2>").Append(Tab(new[] { "Czas", "Meldunek", "Autor", "Treść", "Miejsce" }, meld.Select(x => new[] { Hm(x.N("czas")), Rodz(x.S("rodzaj")) + " " + x.N("numer").ToString("000", Inv), Kto(x.S("autor")), Pola(x.S("pola")), Ws(x) }), "Nie było meldunków."));
		var zgl = b.Q("SELECT z.*, s.nazwa sluzbanazwa FROM zgloszenia z JOIN sluzby s ON s.id=z.sluzba WHERE z.operacja=? AND z.typ<>'pozycja' AND z.stan<>'wycofane' ORDER BY z.czas", op);
		if (zgl.Count > 0) s.Append("<h2>Zgłoszenia służb</h2>").Append(Tab(new[] { "Czas", "Służba", "Osoba", "Treść", "Miejsce", "Stan" }, zgl.Select(x => new[] { Hm(x.N("czas")), x.S("sluzbanazwa"), x.S("osoba"), string.Join(": ", new[] { x.S("nazwa"), x.S("tresc") }.Where(y => !string.IsNullOrEmpty(y))), Ws(x), x.S("stan") }), ""));
		if (p == null || p.Zdjecia) s.Append(Zdjecia(k.Sztab, op, Znak));
		s.Append("<h2>Przebieg</h2>").Append(Tab(new[] { "Czas", "Rodzaj", "Treść", "Autor" }, dz.Select(x => new[] { Hm(x.N("czas")), x.S("rodzaj") == "jednostka" ? "formacja" : x.S("rodzaj"), x.S("tekst"), x.S("autor") }), "Dziennik jest pusty."));
		s.Append("</main><script>").Append(Druk).Append("</script></html>");
		string nazwa = Regex.Replace(o.S("kryptonim") ?? "operacja", @"[^\p{L}\d]+", "_").Trim('_');
		return new { numer = p?.Nr, html = s.ToString(), nazwa = (p == null ? "raport_" : "przekazanie_" + p.Nr.Replace('/', '-') + "_") + (nazwa == "" ? "operacja" : nazwa) + "_" + Cz(start > 0 ? start : o.N("utworzono")).ToString("yyyy-MM-dd", Inv) + ".html" };
	}

	private const string Druk = "document.getElementById('dr').onclick=()=>print()";
	private static readonly string SkrotDruku = "sha256-" + Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(Druk)));

	private void Naglowek(StringBuilder s, Kto k, Wiersz o, Protokol p, Dictionary<string, List<(long t, double la, double lo)>> slady, List<Wiersz> obszary, List<Wiersz> alarmy, List<Wiersz> rozk, List<Wiersz> meld, List<Wiersz> dz, Dictionary<string, Wiersz> tele)
	{
		string op = o.S("id"), sztab = b.Jeden("SELECT nazwa FROM sztaby WHERE id=?", k.Sztab).S("nazwa"); bool trwa = o.S("stan") != "zakończona";
		s.Append($"<section class=pr><h1>Protokół przekazania nr {E(p.Nr)}</h1><p class=n>Dokumentacja operacji {E(o.S("kryptonim"))}. Sporządzono {Cz(p.Czas).ToString("dd.MM.yyyy HH:mm", Inv)}.{(trwa ? " Operacja jeszcze trwa." : "")}</p>");
		s.Append(Tab(new[] { "Przekazuje", "Przyjmuje" }, new[] { new[] { sztab + "\n" + p.Przekazuje, p.Sluzba + "\n" + (p.Przyjmuje == "" ? "................................................" : p.Przyjmuje) } }, ""));
		s.Append("<h2>Ustalenia</h2><p class=w>").Append(p.Ustalenia == "" ? "Bez dodatkowych ustaleń." : E(p.Ustalenia)).Append("</p><h2>Co trzeba zrobić dalej</h2><p class=w>").Append(p.Zalecenia == "" ? "Bez dodatkowych zaleceń." : E(p.Zalecenia)).Append("</p>");
		var ot = new List<string>();
		foreach (var a in alarmy.Where(x => x["potwierdzono"] == null && x["odwolano"] == null)) ot.Add($"Alarm bez odpowiedzi: {a.S("nazwa")}, {Hm(a.N("czas"))}, {a.S("tresc")}, miejsce: {Ws(a)}");
		foreach (var x in obszary.Where(x => x.S("rodzaj") != "zakaz" && x.S("stan") != "gotowy")) ot.Add($"{x.S("nazwa")}: {(x.S("stan") == "wtoku" ? "przeszukanie niedokończone" : "nieprzeszukany")}");
		foreach (var x in b.Q("SELECT r.numer, r.tresc, count(*) n FROM rozkazy r JOIN odpowiedzi x ON x.rozkaz=r.id WHERE r.operacja=? AND r.odwolany IS NULL AND x.stan<>'wykonany' GROUP BY r.id ORDER BY r.numer", op)) ot.Add($"Rozkaz {x.N("numer").ToString("000", Inv)} niewykonany przez {x.N("n")} os.: {x.S("tresc")}");
		foreach (var x in b.Q("SELECT z.nazwa, z.tresc, s.nazwa sl FROM zgloszenia z JOIN sluzby s ON s.id=z.sluzba WHERE z.operacja=? AND z.stan='czeka' AND z.typ<>'pozycja'", op)) ot.Add($"Zgłoszenie bez decyzji sztabu ({x.S("sl")}): {x.S("nazwa")} {x.S("tresc")}");
		s.Append("<h2>Sprawy niezakończone</h2>").Append(ot.Count == 0 ? "<p>Program nie widzi spraw niezakończonych.</p>" : "<ul>" + string.Concat(ot.Select(x => "<li>" + E(x) + "</li>")) + "</ul>");
		long zdj = p.Zdjecia ? b.Jeden("SELECT count(*) n FROM pliki WHERE operacja=? AND sztab=? AND typ='jpg'", op, k.Sztab).N("n") : 0;
		s.Append("<h2>W dokumentacji</h2><p>").Append($"Mapa, sektory: {obszary.Count(x => x.S("rodzaj") != "zakaz")}, osoby ze śladem: {slady.Count}, alarmy: {alarmy.Count}, rozkazy: {rozk.Count}, meldunki: {meld.Count}, zdjęcia: {zdj}, wpisy w dzienniku: {dz.Count}.</p><p class=n>Nie ma tu prywatnych wiadomości, czatu ani wewnętrznej oceny. Dokument zawiera dane osobowe i pozycje ludzi. Jest przeznaczony tylko dla wskazanej służby.</p>");
		s.Append("<div class=po><div>Data, godzina i podpis przekazującego</div><div>Data, godzina i podpis przyjmującego</div></div></section>");
	}

	private static string Pola(string json)
	{
		try { using var j = JsonDocument.Parse(json ?? "{}"); return string.Join("; ", j.RootElement.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.String && p.Value.GetString() != "" && p.Name is not ("foto" or "plik" or "file")).Select(p => p.Value.GetString())); }
		catch (Exception e) when (e is JsonException or InvalidOperationException) { return ""; }
	}

	private string Zdjecia(string sztab, string op, Func<string, string> znak)
	{
		var l = b.Q("SELECT id,telefon,czas,rozmiar FROM pliki WHERE operacja=? AND sztab=? AND typ='jpg' ORDER BY czas", op, sztab); if (l.Count == 0) return "";
		var s = new StringBuilder("<h2>Zdjęcia</h2><div class=f>"); long suma = 0; int n = 0;
		foreach (var x in l)
		{
			if (n >= 80 || suma + x.N("rozmiar") > 60_000_000) break;
			byte[] d = tel.DajPlik(sztab, x.S("id")); if (d == null) continue; suma += d.Length; n++;
			s.Append("<figure><img alt=\"Zdjęcie z terenu\" src=\"data:image/jpeg;base64,").Append(Convert.ToBase64String(d)).Append("\"><figcaption>").Append(E(znak(x.S("telefon") ?? "") + ", " + Hm(x.N("czas")))).Append("</figcaption></figure>");
		}
		s.Append("</div>"); if (n < l.Count) s.Append($"<p class=n>W raporcie jest {n} z {l.Count} zdjęć. Pozostałe są w programie.</p>"); return s.ToString();
	}

	private static string Mapa(Dictionary<string, List<(long t, double la, double lo)>> slady, List<Wiersz> obszary, List<Wiersz> punkty, List<Wiersz> alarmy, Func<string, string> znak)
	{
		var rings = obszary.Select(x => (x, r: StrazSztabu.Ring(x.S("ksztalt")))).Where(x => x.r.Count > 2).ToList(); var zMiejscem = punkty.Concat(alarmy).Where(x => x.D("lat") != null && x.D("lon") != null).ToList();
		var pkt = slady.Values.SelectMany(x => x.Select(p => (p.la, p.lo))).Concat(rings.SelectMany(x => x.r)).Concat(zMiejscem.Select(x => (x.D("lat").Value, x.D("lon").Value))).ToList();
		if (pkt.Count == 0) return "<p class=n>Brak pozycji do pokazania.</p>";
		const double mLa = 111195; double la0 = pkt.Min(p => p.Item1), la1 = pkt.Max(p => p.Item1), lo0 = pkt.Min(p => p.Item2), lo1 = pkt.Max(p => p.Item2), mLo = mLa * Math.Cos((la0 + la1) / 2 * Math.PI / 180);
		double szer = Math.Max((lo1 - lo0) * mLo, 100), wys = Math.Max((la1 - la0) * mLa, 100), sk = Math.Min(920 / szer, 620 / wys), ox = (1000 - szer * sk) / 2; int h = (int)(wys * sk) + 80;
		string X(double lo) => (ox + (lo - lo0) * mLo * sk).ToString("0.#", Inv); string Y(double la) => (h - 40 - (la - la0) * mLa * sk).ToString("0.#", Inv);
		var s = new StringBuilder($"<svg viewBox=\"0 0 1000 {h}\" role=img aria-label=\"Szkic operacji\">");
		foreach (var (x, r) in rings) s.Append($"<polygon class={(x.S("rodzaj") == "zakaz" ? "sz" : "se")} points=\"{string.Join(" ", r.Select(p => X(p.lo) + "," + Y(p.la)))}\"/><text class=sn x={X(r.Average(p => p.lo))} y={Y(r.Average(p => p.la))}>{E(x.S("nazwa"))}</text>");
		int i = 0;
		foreach (var (t, l) in slady)
		{
			string kol = Kolory[i++ % Kolory.Length]; int co = Math.Max(1, l.Count / 1500); var d = new StringBuilder(); long q = 0;
			for (int n = 0; n < l.Count; n++) { if (n % co != 0 && n != l.Count - 1) continue; d.Append(q == 0 || l[n].t - q > 300000 ? 'M' : 'L').Append(X(l[n].lo)).Append(' ').Append(Y(l[n].la)); q = l[n].t; }
			var k = l[^1]; s.Append($"<path d=\"{d}\" fill=none stroke=\"{kol}\" stroke-width=2 stroke-linejoin=round opacity=.85 /><circle cx={X(k.lo)} cy={Y(k.la)} r=4 fill=\"{kol}\"/><text class=kt x={X(k.lo)} y={Y(k.la)} dx=7 dy=4 fill=\"{kol}\">{E(znak(t))}</text>");
		}
		foreach (var p in punkty.Where(zMiejscem.Contains)) s.Append($"<circle class=zg cx={X(p.D("lon").Value)} cy={Y(p.D("lat").Value)} r=5 /><text class=kt x={X(p.D("lon").Value)} y={Y(p.D("lat").Value)} dx=8 dy=-6>{E(p.S("nazwa"))}</text>");
		foreach (var p in alarmy.Where(zMiejscem.Contains)) s.Append($"<circle class=so cx={X(p.D("lon").Value)} cy={Y(p.D("lat").Value)} r=17 /><text class=st x={X(p.D("lon").Value)} y={Y(p.D("lat").Value)} dy=4>SOS</text>");
		double m = new double[] { 5000, 2000, 1000, 500, 200, 100, 50, 20 }.FirstOrDefault(v => v * sk < 250);
		return s.Append($"<path d=\"M30 {h - 16}h{(m * sk).ToString("0", Inv)}\" stroke=\"#111\" stroke-width=3 /><text x=30 y={h - 22} class=kt>{Km(m)}</text><text x=960 y=28 class=kt>N ↑</text></svg><p class=n>Szkic bez podkładu mapy. Kolorowe linie to ślady telefonów.</p>").ToString();
	}

	private const string Styl = "<style>:root{color-scheme:light}*{box-sizing:border-box}body{margin:0;background:#fff;color:#16190f;font:15px/1.5 Segoe UI,Arial,sans-serif}main{max-width:1060px;margin:0 auto;padding:28px 22px 60px}h1{font-size:28px;margin:0 0 4px;line-height:1.2}h2{font-size:19px;margin:34px 0 10px;padding-bottom:5px;border-bottom:3px solid #5b6b2f;break-after:avoid}.n{color:#565d49;margin:6px 0}.k{display:grid;grid-template-columns:repeat(auto-fit,minmax(140px,1fr));gap:10px;margin:18px 0}.k div{border:1px solid #cfd4c2;border-radius:6px;padding:9px 12px}.k b{display:block;font-size:21px;line-height:1.25}.k span{font-size:13px;color:#565d49}.a{border-left:5px solid #b3261e;background:#fdf1f0;padding:9px 13px}.t{overflow-x:auto}table{border-collapse:collapse;width:100%;font-size:13.5px}th,td{border:1px solid #d5d9ca;padding:5px 8px;text-align:left;vertical-align:top;overflow-wrap:anywhere;white-space:pre-wrap}th{background:#eef0e5}tr{break-inside:avoid}svg{width:100%;height:auto;border:1px solid #cfd4c2;background:#fafbf6}.se,.sz{fill:#5b6b2f;fill-opacity:.09;stroke:#5b6b2f;stroke-width:1.5;stroke-dasharray:6 5}.sz{fill:#b3261e;stroke:#b3261e}.sn{font:600 15px Segoe UI,Arial;fill:#4a5726;text-anchor:middle}.kt{font:600 13px Segoe UI,Arial;paint-order:stroke;stroke:#fafbf6;stroke-width:4px}.zg{fill:#fff;stroke:#16190f;stroke-width:2}.so{fill:#b3261e}.st{font:700 10px Segoe UI,Arial;text-anchor:middle;fill:#fff}.f{display:grid;grid-template-columns:repeat(auto-fill,minmax(230px,1fr));gap:12px}.f figure{margin:0;border:1px solid #cfd4c2;border-radius:6px;overflow:hidden;break-inside:avoid}.f img{display:block;width:100%;height:170px;object-fit:cover}.f figcaption{padding:7px 10px;font-size:13px}.w{white-space:pre-wrap;overflow-wrap:anywhere}.pr{break-after:page}.po{display:grid;grid-template-columns:1fr 1fr;gap:50px;margin-top:80px;break-inside:avoid}.po div{border-top:1px solid #16190f;padding-top:6px;font-size:13px}li{margin:4px 0;overflow-wrap:anywhere}.dr{position:sticky;top:0;background:#eef0e5;padding:10px 22px;text-align:center;z-index:2}.dr button{font:600 16px Segoe UI,Arial;padding:10px 22px;background:#4a5726;color:#fff;border:0;border-radius:5px;cursor:pointer}@media print{.dr{display:none}.f{grid-template-columns:1fr 1fr}.f img{height:auto;max-height:105mm;object-fit:contain}thead{display:table-header-group}h2{break-after:avoid}*{-webkit-print-color-adjust:exact;print-color-adjust:exact}main{max-width:none;padding:0}@page{size:A4;margin:14mm 14mm 17mm}}</style>";
}
