using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Sokol;

/// <summary>Raport z całej akcji: liczony z pełnego dziennika (nie z ostatnich 400 wpisów), dla bieżącej i dla każdej z archiwum.</summary>
public static class Raport
{
	public static readonly CultureInfo Pl = Polski();
	private static CultureInfo Polski()
	{
		// bez pl-PL z systemu: serwer działa w trybie Invariant
		var c = (CultureInfo)CultureInfo.InvariantCulture.Clone();
		c.NumberFormat.NumberDecimalSeparator = ",";
		return CultureInfo.ReadOnly(c);
	}
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
	private static readonly string[] Kolory = { "#1f6fd1", "#c2410c", "#15803d", "#a21caf", "#b45309", "#0e7490", "#be123c", "#4d7c0f", "#6d28d9", "#334155" };

	public static readonly Dictionary<string, string> Rodzaje = new()
	{
		["slad"] = "Ślad", ["rzecz"] = "Znaleziona rzecz", ["osoba"] = "Osoba znaleziona", ["medyczna"] = "Potrzebna pomoc medyczna",
		["zagrozenie"] = "Zagrożenie", ["material"] = "Zdjęcie lub film", ["inne"] = "Inne"
	};

	// ---------- liczby ----------
	public class Slad
	{
		public Participant P;
		public List<Pos> Punkty = new();
		public int Wszystkie, Skoki, Slabe;
		public double Metry;
		public long Najdluzej;
		public List<(long od, long doo)> Przerwy = new();
	}

	private const double R = 6371000, Rad = Math.PI / 180;

	public static double Metry(double la1, double lo1, double la2, double lo2)
	{
		double a = Math.Pow(Math.Sin((la2 - la1) * Rad / 2), 2) + Math.Cos(la1 * Rad) * Math.Cos(la2 * Rad) * Math.Pow(Math.Sin((lo2 - lo1) * Rad / 2), 2);
		return 2 * R * Math.Asin(Math.Min(1, Math.Sqrt(a)));
	}

	/// <summary>Czyści ślad: odrzuca słabe próbki (>60 m) i skoki GPS (>70 m/s), nie dolicza drgań podczas postoju.</summary>
	public static Slad Policz(Participant p, IEnumerable<Pos> surowe)
	{
		var s = new Slad { P = p };
		var all = surowe.OrderBy(x => x.T).ToList();
		s.Wszystkie = all.Count;
		Pos ost = null, krok = null, pop = null;
		int zRzedu = 0;
		foreach (var x in all)
		{
			s.Najdluzej = Math.Max(s.Najdluzej, x.Recv - x.T);
			if (pop != null && x.T - pop.T > 300000) s.Przerwy.Add((pop.T, x.T));
			pop = x;
			if (x.Acc > 60) { s.Slabe++; continue; }
			if (ost != null)
			{
				double d = Metry(ost.Lat, ost.Lon, x.Lat, x.Lon), dt = Math.Max(1, (x.T - ost.T) / 1000.0);
				if (d > 200 && d / dt > 70)
				{
					s.Skoki++;
					if (++zRzedu < 20) continue; // po 20 zgodnych próbkach to jednak nowe miejsce, a nie zakłócenie
					krok = null;
				}
			}
			zRzedu = 0;
			ost = x;
			s.Punkty.Add(x);
			if (krok == null) { krok = x; continue; }
			double m = Metry(krok.Lat, krok.Lon, x.Lat, x.Lon);
			if (m > Math.Max(5, (krok.Acc + x.Acc) / 4)) { s.Metry += m; krok = x; }
		}
		return s;
	}

	public class Sektor
	{
		public string Nazwa, Stan, Ludzie;
		public double Ha;
		public int Procent;
		public List<(double la, double lo)> Ring;
	}

	private static List<(double la, double lo)> Pierscien(JsonElement o)
	{
		if (o.ValueKind != JsonValueKind.Object || !o.TryGetProperty("ring", out var r) || r.ValueKind != JsonValueKind.Array) return new();
		return r.EnumerateArray().Where(p => p.Num("lat") != null && p.Num("lon") != null).Select(p => (p.Num("lat").Value, p.Num("lon").Value)).ToList();
	}

	private static bool Wewnatrz(List<(double x, double y)> w, double x, double y)
	{
		bool c = false;
		for (int i = 0, j = w.Count - 1; i < w.Count; j = i++)
			if (w[i].y > y != w[j].y > y && x < (w[j].x - w[i].x) * (y - w[i].y) / (w[j].y - w[i].y) + w[i].x) c = !c;
		return c;
	}

	/// <summary>Sektory z planu i to, jaka część leży najwyżej 15 m od czyjegoś śladu.</summary>
	public static List<Sektor> Sektory(Store s, List<Slad> slady)
	{
		var wyn = new List<Sektor>();
		if (s.Op?.Plan is not { ValueKind: JsonValueKind.Object } plan || !plan.TryGetProperty("sectors", out var sek) || sek.ValueKind != JsonValueKind.Array) return wyn;
		foreach (var o in sek.EnumerateArray())
		{
			var ring = Pierscien(o);
			if (ring.Count < 3) continue;
			double la0 = ring.Average(p => p.la), lo0 = ring.Average(p => p.lo), kx = R * Rad * Math.Cos(la0 * Rad), ky = R * Rad;
			(double x, double y) Xy(double la, double lo) => ((lo - lo0) * kx, (la - la0) * ky);
			var w = ring.Select(p => Xy(p.la, p.lo)).ToList();
			double pole = 0;
			for (int i = 0; i < w.Count; i++) { var a = w[i]; var b = w[(i + 1) % w.Count]; pole += a.x * b.y - b.x * a.y; }
			pole = Math.Abs(pole) / 2;
			double x0 = w.Min(p => p.x), x1 = w.Max(p => p.x), y0 = w.Min(p => p.y), y1 = w.Max(p => p.y);
			double k = Math.Max(10, Math.Sqrt((x1 - x0) * (y1 - y0) / 40000));
			int nx = (int)((x1 - x0) / k) + 1, ny = (int)((y1 - y0) / k) + 1;
			var byl = new bool[nx, ny];
			double zasieg = Math.Max(15, k * 0.75);
			void Zaznacz(double x, double y)
			{
				if (x < x0 - zasieg || x > x1 + zasieg || y < y0 - zasieg || y > y1 + zasieg) return;
				int r = (int)Math.Ceiling(zasieg / k), cx = (int)((x - x0) / k), cy = (int)((y - y0) / k);
				for (int i = Math.Max(0, cx - r); i <= Math.Min(nx - 1, cx + r); i++)
					for (int j = Math.Max(0, cy - r); j <= Math.Min(ny - 1, cy + r); j++)
						if (Math.Pow(x0 + (i + .5) * k - x, 2) + Math.Pow(y0 + (j + .5) * k - y, 2) <= zasieg * zasieg) byl[i, j] = true;
			}
			foreach (var sl in slady)
			{
				Pos q = null;
				foreach (var p in sl.Punkty)
				{
					var a = Xy(p.Lat, p.Lon);
					Zaznacz(a.x, a.y);
					if (q != null && p.T - q.T < 60000)
					{
						var b = Xy(q.Lat, q.Lon);
						double d = Math.Sqrt(Math.Pow(a.x - b.x, 2) + Math.Pow(a.y - b.y, 2));
						if (d < 500) for (double t = k; t < d; t += k) Zaznacz(b.x + (a.x - b.x) * t / d, b.y + (a.y - b.y) * t / d);
					}
					q = p;
				}
			}
			int razem = 0, ok = 0;
			for (int i = 0; i < nx; i++)
				for (int j = 0; j < ny; j++)
					if (Wewnatrz(w, x0 + (i + .5) * k, y0 + (j + .5) * k)) { razem++; if (byl[i, j]) ok++; }
			string ludzie = o.TryGetProperty("assignees", out var asg) && asg.ValueKind == JsonValueKind.Array ? string.Join(", ", asg.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString())) : "";
			wyn.Add(new Sektor { Nazwa = o.Str("name", 80) is { Length: > 0 } n ? n : o.Str("id", 80), Stan = o.Str("status", 40), Ludzie = ludzie, Ha = pole / 10000, Procent = razem == 0 ? 0 : (int)Math.Floor(100.0 * ok / razem), Ring = ring });
		}
		return wyn;
	}

	// ---------- słowa ----------
	private static string E(string x) => WebUtility.HtmlEncode(x ?? "");
	private static DateTime Czas(long t) => TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(t), TimeZoneInfo.Local).DateTime;
	private static string Dt(long t) => t <= 0 ? "–" : Czas(t).ToString("dd.MM.yyyy HH:mm:ss", Inv);
	private static string Hm(long t) => t <= 0 ? "–" : Czas(t).ToString("dd.MM HH:mm", Inv);
	private static string Ile(long ms)
	{
		if (ms < 0) ms = 0;
		var t = TimeSpan.FromMilliseconds(ms);
		return t.TotalMinutes < 1 ? $"{(int)t.TotalSeconds} s" : t.TotalHours < 1 ? $"{t.Minutes} min" : t.TotalDays < 1 ? $"{t.Hours} h {t.Minutes:00} min" : $"{(int)t.TotalDays} d {t.Hours} h {t.Minutes:00} min";
	}
	private static string Km(double m) => m < 1000 ? $"{m:0} m" : (m / 1000).ToString("0.0", Pl) + " km";
	private static string Ws(double? la, double? lo) => la is { } a && lo is { } b ? a.ToString("0.00000", Inv) + ", " + b.ToString("0.00000", Inv) : "brak";
	private static string Kto(Store s, string pid) => string.IsNullOrEmpty(pid) ? "DOWÓDCA" : s.Parts.TryGetValue(pid, out var p) ? p.Call : "?";
	private static string Formacja(Store s, string id) => s.Formations.FirstOrDefault(f => f.Id == id)?.Name ?? (string.IsNullOrEmpty(id) ? "bez formacji" : id);
	private static string Plik(string kod) => Regex.Replace(kod ?? "akcja", @"[^\p{L}\d]+", "_").Trim('_');
	public static string Nazwa(Store s) => (Plik(s.Op?.Code) is { Length: > 0 } n ? n : "akcja") + "_" + (s.Op == null ? "" : Czas(s.Op.Start).ToString("yyyy-MM-dd", Inv));

	private static List<Slad> Slady(Store s)
	{
		var wg = s.Positions.GroupBy(p => p.Pid).ToDictionary(g => g.Key, g => (IEnumerable<Pos>)g);
		return s.Parts.Values.OrderBy(p => p.Call, StringComparer.Ordinal).Select(p => Policz(p, wg.GetValueOrDefault(p.Id) ?? Array.Empty<Pos>())).ToList();
	}

	// ---------- strona ----------
	private static string Tab(string[] glowa, IEnumerable<string[]> w, string pusto)
	{
		var rows = w.ToList();
		if (rows.Count == 0) return $"<p class=n>{E(pusto)}</p>";
		var b = new StringBuilder("<div class=t><table><thead><tr>");
		foreach (var g in glowa) b.Append("<th>").Append(E(g)).Append("</th>");
		b.Append("</tr></thead><tbody>");
		foreach (var r in rows) { b.Append("<tr>"); foreach (var c in r) b.Append("<td>").Append(c).Append("</td>"); b.Append("</tr>"); }
		return b.Append("</tbody></table></div>").ToString();
	}

	private static string Mapa(Store s, List<Slad> slady, List<Sektor> sektory)
	{
		var pkt = slady.SelectMany(x => x.Punkty).Select(p => (p.Lat, p.Lon)).Concat(sektory.SelectMany(x => x.Ring))
			.Concat(s.Alarms.Values.Where(a => a.Lat != null && a.Lon != null).Select(a => (a.Lat.Value, a.Lon.Value)))
			.Concat(s.Reports.Values.Where(a => a.Lat != null && a.Lon != null).Select(a => (a.Lat.Value, a.Lon.Value))).ToList();
		if (pkt.Count == 0) return "<p class=n>Brak pozycji do pokazania.</p>";
		double la0 = pkt.Min(p => p.Item1), la1 = pkt.Max(p => p.Item1), lo0 = pkt.Min(p => p.Item2), lo1 = pkt.Max(p => p.Item2), kc = Math.Cos((la0 + la1) / 2 * Rad);
		double szer = Math.Max((lo1 - lo0) * kc * R * Rad, 100), wys = Math.Max((la1 - la0) * R * Rad, 100), sk = Math.Min(920 / szer, 620 / wys);
		int W = 1000, H = (int)(wys * sk) + 80;
		double ox = (W - szer * sk) / 2;
		string X(double lo) => (ox + (lo - lo0) * kc * R * Rad * sk).ToString("0.#", Inv);
		string Y(double la) => (H - 40 - (la - la0) * R * Rad * sk).ToString("0.#", Inv);
		var b = new StringBuilder($"<svg viewBox=\"0 0 {W} {H}\" role=img aria-label=\"Szkic akcji: sektory, ślady i zgłoszenia\">");
		foreach (var z in sektory)
		{
			b.Append("<polygon class=se points=\"").Append(string.Join(" ", z.Ring.Select(p => X(p.lo) + "," + Y(p.la)))).Append("\"/>");
			b.Append($"<text class=sn x={X(z.Ring.Average(p => p.lo))} y={Y(z.Ring.Average(p => p.la))}>{E(z.Nazwa)}</text>");
		}
		int i = 0;
		foreach (var sl in slady.Where(x => x.Punkty.Count > 0))
		{
			string kol = Kolory[i++ % Kolory.Length];
			int co = Math.Max(1, sl.Punkty.Count / 1500);
			var d = new StringBuilder();
			Pos q = null;
			for (int n = 0; n < sl.Punkty.Count; n++)
			{
				if (n % co != 0 && n != sl.Punkty.Count - 1) continue;
				var p = sl.Punkty[n];
				d.Append(q == null || p.T - q.T > 300000 ? 'M' : 'L').Append(X(p.Lon)).Append(' ').Append(Y(p.Lat));
				q = p;
			}
			var k = sl.Punkty[^1];
			b.Append($"<path d=\"{d}\" fill=none stroke=\"{kol}\" stroke-width=2 stroke-linejoin=round opacity=.85 /><circle cx={X(k.Lon)} cy={Y(k.Lat)} r=4 fill=\"{kol}\"/><text class=kt x={X(k.Lon)} y={Y(k.Lat)} dx=7 dy=4 fill=\"{kol}\">{E(sl.P.Call)}</text>");
		}
		int nr = 0;
		foreach (var r in s.Reports.Values.OrderBy(r => r.T)) { nr++; if (r.Lat != null && r.Lon != null) b.Append($"<circle class=zg cx={X(r.Lon.Value)} cy={Y(r.Lat.Value)} r=11 /><text class=zt x={X(r.Lon.Value)} y={Y(r.Lat.Value)} dy=4>{nr}</text>"); }
		foreach (var a in s.Alarms.Values.Where(a => a.Lat != null && a.Lon != null)) b.Append($"<circle class=so cx={X(a.Lon.Value)} cy={Y(a.Lat.Value)} r=15 /><text class=st x={X(a.Lon.Value)} y={Y(a.Lat.Value)} dy=4>SOS</text>");
		double m = new double[] { 5000, 2000, 1000, 500, 200, 100, 50, 20 }.FirstOrDefault(v => v * sk < 250);
		b.Append($"<path d=\"M30 {H - 16}h{(m * sk).ToString("0", Inv)}\" stroke=\"#111\" stroke-width=3 /><text x=30 y={H - 22} class=kt>{Km(m)}</text><text x={W - 40} y=28 class=kt>N ↑</text></svg>");
		return b.Append("<p class=n>Szkic bez podkładu mapy. Kolorowe linie to ślady, numery to zgłoszenia z listy niżej. Dokładne ślady są w pliku GPX w paczce.</p>").ToString();
	}

	private const string Styl = "<style>:root{color-scheme:light}*{box-sizing:border-box}body{margin:0;background:#fff;color:#16190f;font:15px/1.5 system-ui,Segoe UI,Arial,sans-serif}main{max-width:1060px;margin:0 auto;padding:28px 22px 60px}h1{font-size:28px;margin:0 0 4px;line-height:1.2}h2{font-size:19px;margin:34px 0 10px;padding-bottom:5px;border-bottom:3px solid #5b6b2f;break-after:avoid}h3{font-size:15px;margin:16px 0 4px}.n{color:#565d49;margin:6px 0}.k{display:grid;grid-template-columns:repeat(auto-fit,minmax(150px,1fr));gap:10px;margin:18px 0}.k div{border:1px solid #cfd4c2;border-radius:6px;padding:9px 12px}.k b{display:block;font-size:22px;line-height:1.25}.k span{font-size:13px;color:#565d49}.a{border-left:5px solid #b3261e;background:#fdf1f0;padding:9px 13px;margin:9px 0}.t{overflow-x:auto}table{border-collapse:collapse;width:100%;font-size:13.5px}th,td{border:1px solid #d5d9ca;padding:5px 8px;text-align:left;vertical-align:top;overflow-wrap:anywhere}th{background:#eef0e5}tr{break-inside:avoid}svg{width:100%;height:auto;border:1px solid #cfd4c2;background:#fafbf6}.se{fill:#5b6b2f;fill-opacity:.09;stroke:#5b6b2f;stroke-width:1.5;stroke-dasharray:6 5}.sn{font:600 15px system-ui;fill:#4a5726;text-anchor:middle}.kt{font:600 13px system-ui;paint-order:stroke;stroke:#fafbf6;stroke-width:4px}.zg{fill:#fff;stroke:#16190f;stroke-width:2}.zt,.st{font:700 11px system-ui;text-anchor:middle}.so{fill:#b3261e}.st{fill:#fff;font-size:10px}.f{display:grid;grid-template-columns:repeat(auto-fill,minmax(230px,1fr));gap:12px}.f figure{margin:0;border:1px solid #cfd4c2;border-radius:6px;overflow:hidden;break-inside:avoid}.f img{display:block;width:100%;height:170px;object-fit:cover;background:#eee}.f figcaption{padding:7px 10px;font-size:13px}@media print{main{max-width:none;padding:0}@page{margin:14mm}}</style>";

	public static string Html(Store s, bool zPlikami)
	{
		var op = s.Op;
		var slady = Slady(s);
		var sektory = Sektory(s, slady);
		long teraz = Store.Now, koniec = op.End > 0 ? op.End : teraz;
		var wAkcji = s.Parts.Values.Where(p => p.Approved > 0).ToList();
		var alarmy = s.Alarms.Values.OrderBy(a => a.T).ToList();
		var zgl = s.Reports.Values.OrderBy(r => r.T).ToList();
		var b = new StringBuilder("<!doctype html><html lang=pl><meta charset=utf-8><meta name=viewport content=\"width=device-width,initial-scale=1\"><title>Raport: ").Append(E(op.Code)).Append("</title>").Append(Styl).Append("<main>");
		b.Append($"<h1>Raport z akcji: {E(op.Code)}</h1><p class=n>{E(op.Goal)}</p>");
		b.Append($"<p>Początek: <b>{Dt(op.Start)}</b>. Koniec: <b>{(op.End > 0 ? Dt(op.End) : "akcja trwa (stan: " + E(op.Status) + ")")}</b>. Czas trwania: <b>{Ile(koniec - op.Start)}</b>.</p>");
		b.Append($"<p class=n>Wygenerowano {Dt(teraz)} (godziny w czasie UTC{TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow).TotalHours.ToString("+0.#;-0.#;+0", Pl)}), SOKÓŁ CCTVG {Wersja.Nr}. Dokument zawiera dane osobowe i pozycje ludzi. Przekazuj go tylko uprawnionym.</p>");
		b.Append("<div class=k>");
		void Liczba(string v, string t) => b.Append($"<div><b>{v}</b><span>{t}</span></div>");
		Liczba(wAkcji.Count.ToString(), "osób w akcji"); Liczba(Km(slady.Sum(x => x.Metry)), "razem przeszli"); Liczba(zgl.Count.ToString(), "zgłoszeń"); Liczba(alarmy.Count.ToString(), "alarmów SOS"); Liczba(s.Rozkazy.Count.ToString(), "rozkazów"); Liczba(s.Msgs.Count.ToString(), "wiadomości"); b.Append("</div>");

		var uwagi = new List<string>();
		foreach (var a in alarmy.Where(a => a.AckT == 0)) uwagi.Add($"SOS od {E(Kto(s, a.Pid))} z {Dt(a.T)} nie ma potwierdzenia dowódcy.");
		foreach (var r in zgl.Where(r => r.Type is "osoba" or "medyczna" && r.Status == "nowe")) uwagi.Add($"Zgłoszenie „{Rodzaje[r.Type]}” od {E(Kto(s, r.Pid))} z {Dt(r.T)} nie zostało rozpatrzone.");
		var brak = zgl.Where(r => r.Photo != null && s.Photo(r.Photo) == null || r.Film != null && s.Photo(r.Film) == null).ToList();
		if (brak.Count > 0) uwagi.Add($"Nie dotarły pliki do {brak.Count} zgłoszeń (zdjęcie lub film został w telefonie).");
		var zegary = s.Parts.Values.Where(p => p.ClockOff != 0).ToList();
		if (zegary.Count > 0) uwagi.Add("Poprawiono godziny z telefonów ze złym zegarem: " + string.Join(", ", zegary.Select(p => $"{E(p.Call)} ({(p.ClockOff < 0 ? "+" : "−")}{Math.Abs(p.ClockOff) / 60000} min)")) + ".");
		foreach (var x in slady.Where(x => x.Skoki > 5)) uwagi.Add($"{E(x.P.Call)}: {x.Skoki} skoków GPS (możliwe zakłócenia sygnału). Nie wliczono ich do śladu.");
		if (uwagi.Count > 0) { b.Append("<h2>Wymaga uwagi</h2>"); foreach (var u in uwagi) b.Append("<div class=a>").Append(u).Append("</div>"); }

		b.Append("<h2>Mapa akcji</h2>").Append(Mapa(s, slady, sektory));
		b.Append("<h2>Sektory</h2>").Append(Tab(new[] { "Sektor", "Stan", "Przydzieleni", "Powierzchnia", "Przeszukane" }, sektory.Select(x => new[] { E(x.Nazwa), E(x.Stan), E(x.Ludzie), x.Ha.ToString("0.0", Pl) + " ha", "ok. " + x.Procent + "%" }), "Nie wyznaczono sektorów."));
		if (sektory.Count > 0) b.Append("<p class=n>„Przeszukane” to część sektora leżąca do 15 m od czyjegoś śladu (w dużych sektorach siatka jest rzadsza). To szacunek z GPS, nie dowód, że teren jest pusty.</p>");

		b.Append("<h2>Formacje i służby</h2>").Append(Tab(new[] { "Formacja", "Osób", "Przeszli razem" }, slady.Where(x => x.P.Approved > 0).GroupBy(x => x.P.Formation).OrderByDescending(g => g.Count()).Select(g => new[] { E(Formacja(s, g.Key)), g.Count().ToString(), Km(g.Sum(x => x.Metry)) }), "Nikt nie dołączył."));
		b.Append("<h3>Kontakt ze służbami</h3>").Append(Tab(new[] { "Czas", "Wpis" }, s.Log.Where(a => a.Who == "SŁUŻBY").OrderBy(a => a.T).Select(a => new[] { Dt(a.T), E(a.Text) }), "Brak wpisów o kontakcie ze służbami."));
		b.Append("<h3>Warunki w terenie</h3>").Append(Tab(new[] { "Czas", "Warunki" }, s.Log.Where(a => a.Who == "WARUNKI").OrderBy(a => a.T).Select(a => new[] { Dt(a.T), E(a.Text) }), "Nie zapisano warunków pogodowych."));

		b.Append("<h2>Uczestnicy</h2>").Append(Tab(new[] { "Znak", "Osoba", "Formacja i funkcja", "W akcji od", "Ostatni kontakt", "Droga", "Najdłużej bez zasięgu", "Przerwy w śladzie", "Stan" }, slady.Select(x => new[]
		{
			E(x.P.Call), E($"{(x.P.Rank is { Length: > 0 } and not "bez stopnia" ? x.P.Rank + " " : "")}{x.P.First} {x.P.Last}"), E(Formacja(s, x.P.Formation) + (string.IsNullOrEmpty(x.P.Func) ? "" : ", " + x.P.Func) + (x.P.Role == "obserwator" ? ", obserwator" : "")),
			Hm(x.P.Approved), Hm(x.P.LastSeen), x.Wszystkie == 0 ? "brak śladu" : Km(x.Metry), x.Najdluzej > 60000 ? Ile(x.Najdluzej) : "–",
			x.Przerwy.Count == 0 ? "–" : string.Join("<br>", x.Przerwy.Take(5).Select(p => $"{Hm(p.od)}–{Czas(p.doo).ToString("HH:mm", Inv)} ({Ile(p.doo - p.od)})")) + (x.Przerwy.Count > 5 ? $"<br>i {x.Przerwy.Count - 5} dalszych" : ""), E(x.P.Status)
		}), "Nikt nie dołączył."));

		b.Append("<h2>Alarmy SOS</h2>").Append(Tab(new[] { "Czas", "Kto", "Miejsce", "Dotarł do centrum", "Potwierdzenie" }, alarmy.Select(a => new[]
		{
			Dt(a.T), E(Kto(s, a.Pid)), Ws(a.Lat, a.Lon) + (a.FixAge > 300 ? $" (pozycja sprzed {a.FixAge / 60} min)" : ""), a.Recv == 0 || a.Recv - a.T < 5000 ? "od razu" : "po " + Ile(a.Recv - a.T),
			a.AckT == 0 ? "<b>brak</b>" : $"{E(a.AckBy)}, po {Ile(a.AckT - (a.Recv > 0 ? a.Recv : a.T))}"
		}), "Nie było alarmów SOS."));

		int nr = 0;
		b.Append("<h2>Zgłoszenia z terenu</h2>").Append(Tab(new[] { "Nr", "Czas", "Kto", "Rodzaj", "Opis", "Miejsce", "Stan", "Materiał" }, zgl.Select(r => new[]
		{
			(++nr).ToString(), Dt(r.T) + (r.Recv - r.T > 120000 ? $"<br><small>dotarło po {Ile(r.Recv - r.T)}</small>" : ""), E(Kto(s, r.Pid)), E(Rodzaje.GetValueOrDefault(r.Type, r.Type)), E(r.Note), Ws(r.Lat, r.Lon), E(r.Status),
			Material(s, r, zPlikami)
		}), "Nie było zgłoszeń."));
		if (zPlikami)
		{
			nr = 0;
			var fot = zgl.Select(r => (r, n: ++nr)).Where(x => x.r.Photo != null && s.Photo(x.r.Photo) != null).ToList();
			if (fot.Count > 0) b.Append("<h3>Zdjęcia</h3><div class=f>").Append(string.Concat(fot.Select(x => $"<figure><a href=\"zdjecia/{x.r.Photo}\"><img loading=lazy src=\"zdjecia/{x.r.Photo}\" alt=\"Zdjęcie do zgłoszenia {x.n}\"></a><figcaption><b>{x.n}. {E(Rodzaje.GetValueOrDefault(x.r.Type, x.r.Type))}</b><br>{Dt(x.r.T)}, {E(Kto(s, x.r.Pid))}<br>{E(x.r.Note)}</figcaption></figure>"))).Append("</div>");
		}

		b.Append("<h2>Rozkazy</h2>").Append(Tab(new[] { "Czas", "Dla kogo", "Treść", "Odpowiedzi" }, s.Rozkazy.Values.OrderBy(r => r.T).Select(r =>
		{
			var odp = s.Odpowiedzi.Values.Where(o => o.Order == r.Id).OrderBy(o => o.T).ToList();
			int ilu = wAkcji.Count(p => s.Dla(r, p));
			return new[] { Dt(r.T), E(s.Komu(r.To)), (r.Prio ? "<b>PILNY</b> " : "") + E(r.Text) + (r.Cancelled ? $"<br><i>odwołany {Hm(r.CancelT)}</i>" : ""), string.Join("<br>", odp.Select(o => $"{E(Kto(s, o.Pid))}: {Rozkazy.Slownie(o.State)} {Czas(o.T).ToString("HH:mm", Inv)}{(string.IsNullOrEmpty(o.Note) ? "" : " (" + E(o.Note) + ")")}")) + (ilu > odp.Count ? $"{(odp.Count > 0 ? "<br>" : "")}bez odpowiedzi: {ilu - odp.Count}" : "") };
		}), "Nie wydano rozkazów."));
		b.Append("<h2>Wiadomości</h2>").Append(Tab(new[] { "Czas", "Od", "Do", "Treść" }, s.Msgs.OrderBy(m => m.T).Select(m => new[] { Dt(m.T), E(m.From), E(s.Komu(m.To)), (m.Prio ? "<b>PILNE</b> " : "") + E(m.Text) }), "Nie było wiadomości."));
		b.Append("<h2>Dziennik zdarzeń</h2>").Append(Tab(new[] { "Czas", "Kto", "Zdarzenie" }, s.Log.OrderBy(a => a.T).Select(a => new[] { Dt(a.T), E(a.Who), E(a.Text) }), "Dziennik jest pusty."));
		return b.Append("</main></html>").ToString();
	}

	private static string Material(Store s, Report r, bool zPlikami)
	{
		var w = new List<string>();
		if (r.Photo != null) w.Add(s.Photo(r.Photo) == null ? "zdjęcie nie dotarło" : zPlikami ? $"<a href=\"zdjecia/{r.Photo}\">zdjęcie</a>" : "zdjęcie");
		if (r.Film != null) w.Add(s.Photo(r.Film) == null ? "film nie dotarł" : zPlikami ? $"<a href=\"zdjecia/{r.Film}\">film</a>" : $"film {r.FilmSec} s");
		return string.Join(", ", w);
	}

	// ---------- paczka ----------
	private static string Csv(string[] glowa, IEnumerable<object[]> w)
	{
		string C(object o)
		{
			string x = o switch { null => "", double d => d.ToString("0.######", Pl), _ => o.ToString() };
			if (o is string && x.Length > 0 && "=+-@\t\r".Contains(x[0])) x = "'" + x; // Excel nie wykona tego jako formuły
			return x.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? "\"" + x.Replace("\"", "\"\"") + "\"" : x;
		}
		var b = new StringBuilder("\uFEFF").Append(string.Join(";", glowa)).Append("\r\n");
		foreach (var r in w) b.Append(string.Join(";", r.Select(C))).Append("\r\n");
		return b.ToString();
	}

	private static string Gpx(Store s, List<Slad> slady)
	{
		string X(string t) => System.Security.SecurityElement.Escape(Regex.Replace(t ?? "", @"[\x00-\x08\x0B\x0C\x0E-\x1F]", ""));
		string Iso(long t) => DateTimeOffset.FromUnixTimeMilliseconds(t).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", Inv);
		var b = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<gpx version=\"1.1\" creator=\"SOKOL CCTVG\" xmlns=\"http://www.topografix.com/GPX/1/1\">\n");
		foreach (var r in s.Reports.Values.Where(r => r.Lat != null && r.Lon != null)) b.Append($"<wpt lat=\"{r.Lat.Value.ToString(Inv)}\" lon=\"{r.Lon.Value.ToString(Inv)}\"><time>{Iso(r.T)}</time><name>{X(Rodzaje.GetValueOrDefault(r.Type, r.Type))}</name><desc>{X(Kto(s, r.Pid) + ": " + r.Note)}</desc></wpt>\n");
		foreach (var a in s.Alarms.Values.Where(a => a.Lat != null && a.Lon != null)) b.Append($"<wpt lat=\"{a.Lat.Value.ToString(Inv)}\" lon=\"{a.Lon.Value.ToString(Inv)}\"><time>{Iso(a.T)}</time><name>SOS {X(Kto(s, a.Pid))}</name></wpt>\n");
		foreach (var sl in slady.Where(x => x.Punkty.Count > 0))
		{
			b.Append($"<trk><name>{X(sl.P.Call + " " + sl.P.First + " " + sl.P.Last)}</name><trkseg>\n");
			Pos q = null;
			foreach (var p in sl.Punkty)
			{
				if (q != null && p.T - q.T > 300000) b.Append("</trkseg><trkseg>\n");
				b.Append($"<trkpt lat=\"{p.Lat.ToString(Inv)}\" lon=\"{p.Lon.ToString(Inv)}\">{(p.Alt is { } h ? $"<ele>{h.ToString("0.#", Inv)}</ele>" : "")}<time>{Iso(p.T)}</time></trkpt>\n");
				q = p;
			}
			b.Append("</trkseg></trk>\n");
		}
		return b.Append("</gpx>\n").ToString();
	}

	public static void Paczka(Store s, Stream wyj)
	{
		var slady = Slady(s);
		var sumy = new StringBuilder();
		using var zip = new ZipArchive(wyj, ZipArchiveMode.Create, leaveOpen: true, Encoding.UTF8);
		void Dodaj(string nazwa, Stream dane, CompressionLevel l)
		{
			using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
			using (var o = zip.CreateEntry(nazwa, l).Open())
			{
				var buf = new byte[81920];
				int n;
				while ((n = dane.Read(buf, 0, buf.Length)) > 0) { h.AppendData(buf, 0, n); o.Write(buf, 0, n); }
			}
			sumy.Append(Convert.ToHexString(h.GetHashAndReset()).ToLowerInvariant()).Append("  ").Append(nazwa).Append('\n');
		}
		void Tekst(string nazwa, string t) => Dodaj(nazwa, new MemoryStream(Encoding.UTF8.GetBytes(t)), CompressionLevel.Optimal);
		Tekst("raport.html", Html(s, true));
		Tekst("slady.gpx", Gpx(s, slady));
		Tekst("uczestnicy.csv", Csv(new[] { "Znak", "Stopień", "Imię", "Nazwisko", "Formacja", "Funkcja", "Rola", "Stan", "Przyjęty", "Ostatni kontakt", "Droga (m)", "Pozycji", "Słabych próbek", "Skoków GPS", "Najdłużej bez zasięgu (min)" }, slady.Select(x => new object[] { x.P.Call, x.P.Rank, x.P.First, x.P.Last, Formacja(s, x.P.Formation), x.P.Func, x.P.Role, x.P.Status, Dt(x.P.Approved), Dt(x.P.LastSeen), Math.Round(x.Metry), x.Wszystkie, x.Slabe, x.Skoki, x.Najdluzej / 60000 })));
		Tekst("pozycje.csv", Csv(new[] { "Czas", "Kto", "Szerokość", "Długość", "Dokładność (m)", "Prędkość (m/s)", "Dotarło" }, s.Positions.OrderBy(p => p.T).Select(p => new object[] { Dt(p.T), Kto(s, p.Pid), p.Lat, p.Lon, Math.Round(p.Acc, 1), Math.Round(p.Spd, 1), Dt(p.Recv) })));
		int nr = 0;
		Tekst("zgloszenia.csv", Csv(new[] { "Nr", "Czas", "Kto", "Rodzaj", "Opis", "Szerokość", "Długość", "Stan", "Zdjęcie", "Film", "Dotarło" }, s.Reports.Values.OrderBy(r => r.T).Select(r => new object[] { ++nr, Dt(r.T), Kto(s, r.Pid), Rodzaje.GetValueOrDefault(r.Type, r.Type), r.Note, r.Lat, r.Lon, r.Status, r.Photo, r.Film, Dt(r.Recv) })));
		Tekst("sos.csv", Csv(new[] { "Czas", "Kto", "Szerokość", "Długość", "Dotarł", "Potwierdził", "Czas potwierdzenia" }, s.Alarms.Values.OrderBy(a => a.T).Select(a => new object[] { Dt(a.T), Kto(s, a.Pid), a.Lat, a.Lon, Dt(a.Recv), a.AckBy, Dt(a.AckT) })));
		Tekst("rozkazy.csv", Csv(new[] { "Czas rozkazu", "Dla", "Treść", "Odwołany", "Kto odpowiedział", "Odpowiedź", "Uwaga", "Czas odpowiedzi" }, s.Rozkazy.Values.OrderBy(r => r.T).SelectMany(r => s.Odpowiedzi.Values.Where(o => o.Order == r.Id).DefaultIfEmpty().Select(o => new object[] { Dt(r.T), s.Komu(r.To), r.Text, r.Cancelled ? "tak" : "", o == null ? "" : Kto(s, o.Pid), Rozkazy.Slownie(o?.State), o?.Note, o == null ? "" : Dt(o.T) }))));
		Tekst("wiadomosci.csv", Csv(new[] { "Czas", "Od", "Do", "Pilne", "Treść" }, s.Msgs.OrderBy(m => m.T).Select(m => new object[] { Dt(m.T), m.From, s.Komu(m.To), m.Prio ? "tak" : "", m.Text })));
		Tekst("dziennik.csv", Csv(new[] { "Czas", "Kto", "Zdarzenie" }, s.Log.OrderBy(a => a.T).Select(a => new object[] { Dt(a.T), a.Who, a.Text })));
		foreach (string f in s.Reports.Values.SelectMany(r => new[] { r.Photo, r.Film }).Where(f => f != null).Distinct())
			if (s.Photo(f) is { } sciezka) { using var fs = File.OpenRead(sciezka); Dodaj("zdjecia/" + f, fs, CompressionLevel.NoCompression); }
		string suma = sumy.ToString();
		using var w = new StreamWriter(zip.CreateEntry("SUMY-SHA256.txt").Open());
		w.Write(suma);
	}

	// ---------- adresy ----------
	public static void MapRaport(this RouteGroupBuilder admin, Store store)
	{
		string arch = Path.Combine(store.Dir, "archiwum");
		static IResult Err(int code, string error) => Results.Json(new { error }, (JsonSerializerOptions)null, null, code);
		(Store, IResult) Wez(string a)
		{
			IEnumerable<string> lines;
			if (string.IsNullOrEmpty(a))
			{
				lock (store.Gate) lines = store.Ledger.Lines();
			}
			else
			{
				if (!Regex.IsMatch(a, @"^\d{8}-\d{6}-[0-9a-f]{12}\.jsonl$") || !File.Exists(Path.Combine(arch, a))) return (null, Err(404, "Nie ma takiej akcji w archiwum."));
				lines = File.ReadLines(Path.Combine(arch, a));
			}
			var s = Store.ZWierszy(store.Dir, lines);
			return s.Op == null ? (null, Err(409, "Nie ma jeszcze żadnej akcji.")) : (s, null);
		}
		var znane = new Dictionary<string, object>();
		admin.MapGet("/archiwum", () =>
		{
			var lista = new List<object>();
			if (Directory.Exists(arch))
				lock (znane)
					foreach (string f in Directory.GetFiles(arch, "*.jsonl").OrderByDescending(Path.GetFileName))
					{
						string n = Path.GetFileName(f);
						if (!znane.TryGetValue(n, out var o))
						{
							var s = Store.ZWierszy(store.Dir, File.ReadLines(f).Where(l => l.Contains("\"k\":\"op\"")));
							if (s.Op == null) continue;
							znane[n] = o = new { name = n, s.Op.Code, s.Op.Goal, s.Op.Start, s.Op.End };
						}
						lista.Add(o);
					}
			return Results.Json(lista, Store.Json);
		});
		admin.MapGet("/raport", (string? a) => { var (s, zle) = Wez(a); return zle ?? Results.Content(Html(s, false), "text/html; charset=utf-8"); });
		admin.MapGet("/raport.zip", (HttpContext c, string? a) =>
		{
			var (s, zle) = Wez(a);
			if (zle != null) return zle;
			// najpierw plik na dysku: filmy z długiej akcji nie zmieszczą się w pamięci
			var tmp = new FileStream(Path.Combine(store.Dir, "raport-" + Store.Id() + ".tmp"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose);
			try { Paczka(s, tmp); } catch { tmp.Dispose(); throw; }
			tmp.Position = 0;
			return Results.File(tmp, "application/zip", "raport_" + Nazwa(s) + ".zip");
		});
	}
}
