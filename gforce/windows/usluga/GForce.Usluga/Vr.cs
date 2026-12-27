using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GForce.Usluga;

/// <summary>
/// Widok VR sztabu: strona dla dowolnych gogli z przeglądarką (WebXR), pudełka na telefon i zwykłego monitora. Tylko odczyt akcji.
/// Wejście: kod jednorazowy z programu i potwierdzenie na komputerze. Widok ma prawa operatora, który go otworzył, i kończy się razem z nimi.
/// Sesje są tylko w pamięci. Wyłącznik LIVE leży w klucze/vr.json: schemat bazy się nie zmienia, więc można wrócić do 12.0.0.
/// </summary>
public sealed class Vr(Rdzen r, Dowodzenie d, Siec siec, string dane, VrModul modul)
{
	public const long KodMs = 120_000;

	private const long ZgodaMs = 60_000, CiszaMs = 20_000, MartwaMs = 600_000;

	private const int OdbiorMs = 8000, LogMax = 3000, NaStanowisko = 6;

	private sealed class Kod { public string Skrot, Sztab, Stanowisko, Konto, Logowanie; public bool Tu; public long Wygasa; }

	private sealed class Sesja
	{
		public string Id, Skrot, Sztab, Operacja, Nazwa, Konto, Stanowisko, Logowanie, Urz, Stan, Powod, Rola, Epoka = Rdzen.Id();
		public bool Tu;
		public long Czas, Wygasa, Ostatnio, N, Od, Wersja = -1;
		public int Czeka;
		public JsonElement? Diag;
		public readonly Dictionary<string, (long w, string j, VrWidok.Ob o)> Ob = new();
		public readonly List<(long n, string typ, string id)> Zmiany = new();
		public bool Zywa => Stan is "zgoda" or "otwiera" or "aktywna";
	}

	private static readonly JsonSerializerOptions J = new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

	private readonly Baza b = r.B;

	private readonly string plik = Path.Combine(dane, "klucze", "vr.json");

	private readonly object br = new object();

	private Dictionary<string, bool> live;

	private readonly List<Kod> kody = new();

	private readonly List<Sesja> sesje = new();

	private static long T => Rdzen.Teraz;

	private bool Live(string sztab)
	{
		if (live == null)
		{
			try { live = JsonSerializer.Deserialize<Dictionary<string, bool>>(File.ReadAllText(plik)); }
			catch (Exception x) when (x is IOException or JsonException) { }
			live ??= new Dictionary<string, bool>();
		}
		return !live.TryGetValue(sztab, out bool v) || v;
	}

	private static void Dow(Kto k) { if (!k.Dowodzi) throw new Blad(403, "Widok VR otwiera sztabowiec lub administrator."); }

	private static void Adm(Kto k) { if (!k.Admin) throw new Blad(403, "To ustawienie zmienia administrator."); }

	private void Wymagaj() { if (!modul.Dziala) throw new Blad(409, "Moduł VR nie jest zainstalowany albo jest wyłączony."); }

	// ---------- program sztabu ----------
	public object Rob(Kto k, string m, string co, string id, JsonElement e, bool zdalne)
	{
		Dow(k);
		if (m == "GET") return Stan(k, zdalne);
		switch (co)
		{
		case "modul":
			Adm(k);
			if (zdalne) throw new Blad(403, "Moduł instaluje się na komputerze z serwerem.");
			object w;
			if (id is "sprawdz" or "instaluj")
			{
				byte[] z;
				try { z = Convert.FromBase64String(e.Tajne("plik") ?? ""); } catch (FormatException) { throw new Blad(400, "To nie jest moduł VR."); }
				if (id == "sprawdz") return modul.Sprawdz(z);
				w = modul.Instaluj(z);
				ZakonczWszystkie("Wymieniono moduł VR. Otwórz widok jeszcze raz.");
			}
			else
			{
				w = modul.Rob(id);
				if (!modul.Dziala) ZakonczWszystkie("Moduł VR został wyłączony.");
			}
			r.Hist(k.Sztab, k, "moduł VR", null, id, "wykonano");
			r.ZmianaWszystkich();
			return w;
		case "live":
			Adm(k);
			lock (br)
			{
				Live(k.Sztab);
				live[k.Sztab] = e.Tak("tak");
				File.WriteAllText(plik + ".tmp", JsonSerializer.Serialize(live));
				File.Move(plik + ".tmp", plik, overwrite: true);
			}
			r.Hist(k.Sztab, k, "VR na żywo", null, e.Tak("tak") ? "włączone" : "wyłączone", "wykonano");
			break;
		case "kod": return NowyKod(k, id == "tu", zdalne);
		case "zgoda":
			lock (br)
			{
				Sesja s = Znajdz(k, id);
				if (s.Stan != "zgoda") throw new Blad(409, s.Powod ?? "To urządzenie jest już połączone.");
				if (e.Tak("tak")) { s.Stan = "otwiera"; s.Wygasa = T + ZgodaMs; } else Koncz(s, "Sztab odmówił połączenia.");
			}
			r.Hist(k.Sztab, k, e.Tak("tak") ? "dopuszczenie gogli VR" : "odmowa dla gogli VR", null, id, "wykonano");
			break;
		case "zakoncz":
			lock (br) foreach (Sesja s in id == "wszystkie" ? sesje.Where(x => x.Sztab == k.Sztab && x.Stanowisko == k.Urzadzenie).ToList() : new List<Sesja> { Znajdz(k, id) }) if (s.Zywa) Koncz(s, "Sztab zakończył widok VR.");
			break;
		default: throw new Blad(404, "Nieznana czynność.");
		}
		r.Zmiana(k.Sztab);
		return Stan(k, zdalne);
	}

	private Sesja Znajdz(Kto k, string id) => sesje.Find(x => x.Id == id && x.Sztab == k.Sztab && (x.Stanowisko == k.Urzadzenie || k.Admin)) ?? throw new Blad(404, "Nie ma takiego widoku VR.");

	private object Stan(Kto k, bool zdalne)
	{
		Wiersz o = d.Biezaca(k.Sztab);
		lock (br)
		{
			foreach (Sesja s in sesje) Pilnuj(s);
			sesje.RemoveAll(s => !s.Zywa && T - s.Czas > 3_600_000);
			return new
			{
				modul = modul.Stan(),
				live = Live(k.Sztab),
				admin = k.Admin && !zdalne,
				tu = !zdalne,
				siec = siec.Certyfikat != null,
				akcja = o == null ? null : new { id = o.S("id"), nazwa = o.S("kryptonim"), trwa = o.S("stan") == "trwa", cwiczenie = o.S("rodzaj") == "ćwiczenie" },
				widoki = sesje.Where(s => s.Sztab == k.Sztab && s.Zywa && (s.Stanowisko == k.Urzadzenie || k.Admin)).Select(s => new { id = s.Id, urz = s.Urz, tu = s.Tu, moje = s.Stanowisko == k.Urzadzenie, stan = s.Stan, czas = s.Czas, ostatnio = s.Ostatnio, utracona = s.Stan == "aktywna" && T - s.Ostatnio > CiszaMs, diag = s.Diag }).ToList(),
				powod = sesje.Where(s => s.Sztab == k.Sztab && s.Stanowisko == k.Urzadzenie).OrderByDescending(s => s.Czas).FirstOrDefault()?.Powod,
				czas = T
			};
		}
	}

	private object NowyKod(Kto k, bool tu, bool zdalne)
	{
		Wymagaj();
		if (tu && zdalne) throw new Blad(409, "Otwórz widok kodem przez Wi-Fi: ten program łączy się z serwerem przez sieć.");
		if (!tu && siec.Certyfikat == null) throw new Blad(409, "Serwer nie przyjmuje połączeń z sieci. Uruchom instalator i wybierz „Serwer główny”.");
		if (!Live(k.Sztab)) throw new Blad(409, "Administrator wyłączył podgląd akcji w VR.");
		Trwa(k.Sztab);
		r.Hamuj("vrkod:" + k.Id, 30, 600);
		// kod dla sieci ma same cyfry, bo wpisuje się go w goglach; ten dla tego komputera przeglądarka dostaje sama
		string s = tu ? Rdzen.Token() : RandomNumberGenerator.GetString("0123456789", 6);
		lock (br)
		{
			kody.RemoveAll(x => x.Wygasa < T || (x.Sztab == k.Sztab && x.Stanowisko == k.Urzadzenie));
			kody.Add(new Kod { Skrot = Rdzen.Skrot(s), Sztab = k.Sztab, Stanowisko = k.Urzadzenie, Konto = k.Id, Logowanie = k.Sesja, Tu = tu, Wygasa = T + KodMs });
		}
		return new { kod = s, adresy = tu ? null : siec.Wszystkie().Select(x => x + "/vr").ToArray(), wygasa = T + KodMs };
	}

	private Wiersz Trwa(string sztab)
	{
		Wiersz o = d.Biezaca(sztab);
		return o != null && o.S("stan") == "trwa" ? o : throw new Blad(409, "Nie ma trwającej akcji. Widok VR działa tylko w trakcie akcji.");
	}

	private void ZakonczWszystkie(string powod) { lock (br) foreach (Sesja s in sesje) if (s.Zywa) Koncz(s, powod); }

	private static void Koncz(Sesja s, string powod) { s.Stan = "koniec"; s.Powod = powod; s.Ob.Clear(); s.Zmiany.Clear(); }

	/// <summary>Czy widok ma jeszcze prawo trwać. Wołane przy każdym odczycie, więc cofnięcie dostępu działa od razu.</summary>
	private void Pilnuj(Sesja s)
	{
		if (!s.Zywa) return;
		Wiersz o = d.Biezaca(s.Sztab);
		string p = s.Stan != "aktywna" && T > s.Wygasa ? s.Stan == "zgoda" ? "Nikt nie potwierdził połączenia na komputerze." : "Urządzenie nie otworzyło widoku."
			: T - s.Ostatnio > MartwaMs ? "Urządzenie długo się nie odzywało."
			: o == null || o.S("id") != s.Operacja || o.S("stan") != "trwa" ? "Akcja została zakończona."
			: !modul.Dziala ? "Moduł VR został wyłączony."
			: !Live(s.Sztab) ? "Administrator wyłączył podgląd akcji w VR."
			: Operator(s) == null ? "Operator wylogował się ze sztabu albo stracił uprawnienia." : null;
		if (p != null) Koncz(s, p);
	}

	private Kto Operator(Sesja s)
	{
		Wiersz w = b.Jeden("SELECT k.* FROM sesje s JOIN konta k ON k.id=s.konto WHERE s.skrot=? AND s.wygasa>? AND k.stan='aktywne' AND k.rola<>'uczestnik'", s.Logowanie, T);
		if (w == null) return null;
		try { return r.Jako(w); } catch (Blad) { return null; }
	}

	// ---------- gogle i przeglądarka ----------
	public object Wejdz(JsonElement e, string ip, bool zdalne)
	{
		r.Hamuj("vrwej:" + ip, 10, 600);
		r.Hamuj("vrwej", 60, 600);
		Wymagaj();
		string h = Rdzen.Skrot((e.Tajne("kod") ?? "").Trim()), urz = e.T("urz", 60);
		lock (br)
		{
			Kod kod = kody.Find(x => x.Skrot == h && x.Wygasa > T && x.Tu == !zdalne) ?? throw new Blad(403, "Zły albo stary kod. Pokaż w programie nowy.");
			kody.Remove(kod); // jednorazowy
			Wiersz o = Trwa(kod.Sztab);
			foreach (Sesja x in sesje) Pilnuj(x);
			if (sesje.Count(x => x.Zywa && x.Stanowisko == kod.Stanowisko) >= NaStanowisko) throw new Blad(409, "Na tym stanowisku jest już za dużo otwartych widoków. Zamknij któryś.");
			string token = Rdzen.Token();
			Sesja s = new Sesja { Id = Rdzen.Id(), Skrot = Rdzen.Skrot(token), Sztab = kod.Sztab, Operacja = o.S("id"), Nazwa = o.S("kryptonim"), Konto = kod.Konto, Stanowisko = kod.Stanowisko, Logowanie = kod.Logowanie, Urz = urz == "" ? "urządzenie" : urz, Tu = kod.Tu, Stan = kod.Tu ? "otwiera" : "zgoda", Czas = T, Ostatnio = T, Wygasa = T + ZgodaMs };
			sesje.Add(s);
			r.Zwolnij("vrwej:" + ip);
			r.Zmiana(kod.Sztab);
			return new { token, zgoda = !kod.Tu };
		}
	}

	private Sesja Moja(string token)
	{
		string h = Rdzen.Skrot(token ?? "");
		Sesja s = sesje.Find(x => x.Skrot == h) ?? throw new Blad(410, "Serwer nie zna już tego widoku. Pokaż w programie nowy kod.");
		Pilnuj(s);
		return s;
	}

	public object Zapisz(string token, JsonElement e)
	{
		lock (br)
		{
			Sesja s = Moja(token);
			if (!s.Zywa) return new { koniec = s.Powod };
			if (s.Stan == "zgoda") throw new Blad(409, "Najpierw potwierdź na komputerze.");
			s.Ostatnio = T;
			if (e.TryGetProperty("diag", out JsonElement g) && g.GetRawText().Length < 1000) s.Diag = g.Clone();
			string st = e.T("stan", 12);
			if (st == "gotowe" && s.Stan == "otwiera") { s.Stan = "aktywna"; r.Zmiana(s.Sztab); }
			if (st == "koniec") { Koncz(s, "Zamknięto w goglach."); r.Zmiana(s.Sztab); }
			return new { ok = true };
		}
	}

	public async Task<object> Dane(string token, long od, string epoka, bool czekaj, CancellationToken ct)
	{
		long kon = T + OdbiorMs;
		while (true)
		{
			Task sygnal = r.Sygnal;
			if (!siec.Czynny) throw new Blad(503, "Ten serwer przekazał prowadzenie.");
			lock (br)
			{
				Sesja s = Moja(token);
				if (!s.Zywa) return new { koniec = s.Powod };
				s.Ostatnio = T;
				if (s.Stan != "zgoda")
				{
					Kto k = Operator(s);
					if (k == null) { Koncz(s, "Operator wylogował się ze sztabu albo stracił uprawnienia."); return new { koniec = s.Powod }; }
					Licz(s, k);
					bool pelny = od <= 0 || epoka != s.Epoka || od < s.Od || od > s.N;
					if (pelny || od < s.N || !czekaj || T >= kon) return Odp(s, od, pelny);
				}
				else if (!czekaj || T >= kon) return new { zgoda = true };
			}
			await Task.WhenAny(sygnal, Task.Delay(1000, ct));
			ct.ThrowIfCancellationRequested();
		}
	}

	/// <summary>Porównuje bazę z tym, co widok już dostał. Numer rośnie z każdą zmianą, więc zmiana w trakcie pobierania nigdy nie ginie.</summary>
	private void Licz(Sesja s, Kto k)
	{
		long w = r.Wersja(s.Sztab);
		if (w == s.Wersja && s.Rola == k.Rola) return;
		s.Wersja = w; s.Rola = k.Rola;
		b.Tx(() =>
		{
			Dictionary<string, VrWidok.Ob> nowe = VrWidok.Zbuduj(b, k, s.Operacja);
			s.Czeka = VrWidok.Czeka(b, k, s.Operacja);
			foreach (string id in s.Ob.Keys.Where(x => !nowe.ContainsKey(x)).ToList()) { s.Ob.Remove(id); s.Zmiany.Add((++s.N, "usun", id)); }
			foreach (var (id, o) in nowe)
			{
				string j = JsonSerializer.Serialize(o, J);
				bool byl = s.Ob.TryGetValue(id, out var x);
				if (byl && x.j == j) continue;
				s.Ob[id] = (++s.N, j, o);
				s.Zmiany.Add((s.N, byl ? "zmien" : "dodaj", id));
			}
			return 0;
		});
		if (s.Zmiany.Count > LogMax) { int ile = s.Zmiany.Count - LogMax / 2; s.Od = s.Zmiany[ile - 1].n; s.Zmiany.RemoveRange(0, ile); }
	}

	private object Odp(Sesja s, long od, bool pelny)
	{
		Wiersz o = b.Jeden("SELECT kryptonim, rodzaj, miejsce, lat, lon, promien FROM operacje WHERE id=?", s.Operacja);
		var ob = pelny ? s.Ob.Select(x => (object)new { n = x.Value.w, typ = "dodaj", id = x.Key, w = x.Value.w, x.Value.o }).ToList()
			: s.Zmiany.Where(x => x.n > od).GroupBy(x => x.id).Select(g => g.Last()).OrderBy(x => x.n).Select(x => s.Ob.TryGetValue(x.id, out var y) ? (object)new { x.n, x.typ, x.id, y.w, y.o } : new { x.n, typ = "usun", x.id, w = x.n }).ToList();
		return new Dictionary<string, object> { ["epoka"] = s.Epoka, ["n"] = s.N, ["od"] = pelny ? 0 : od, ["pelny"] = pelny, ["zmiany"] = JsonSerializer.SerializeToElement(ob, J), ["czas"] = T, ["czeka"] = s.Czeka, ["protokol"] = VrModul.Protokol,
			["akcja"] = JsonSerializer.SerializeToElement(new { id = s.Operacja, nazwa = o.S("kryptonim"), miejsce = o.S("miejsce"), la = o.D("lat"), lo = o.D("lon"), promien = o.N("promien"), cwiczenie = o.S("rodzaj") == "ćwiczenie" }, J) };
	}

	// ---------- mapa ----------
	private static readonly HttpClient H = Klient();

	private static HttpClient Klient()
	{
		HttpClient h = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20) };
		h.DefaultRequestHeaders.UserAgent.ParseAdd("SokolGForce/" + Serwer.Wersja + " (+https://konradszewcctvg.org)");
		return h;
	}

	private readonly SemaphoreSlim mapa = new SemaphoreSlim(6);

	/// <summary>Kafel z Geoportalu przez komputer sztabu, z zapisem na dysku. Gogle nie potrzebują internetu, a obejrzany teren działa bez niego.</summary>
	public async Task<(string typ, byte[] b)> Kafel(string token, string rodz, string zs, string xs, string ys, CancellationToken ct)
	{
		lock (br) { Sesja s = Moja(token); if (!s.Zywa || s.Stan == "zgoda") throw new Blad(403, "Brak dostępu."); }
		if (!int.TryParse(zs, out int z) || !int.TryParse(xs, out int x) || !int.TryParse(ys, out int y) || z < 5 || z > 19 || x < 0 || y < 0 || x >= 1 << z || y >= 1 << z) throw new Blad(400, "Zły fragment mapy.");
		(string u, string typ) = rodz switch { "topo" => ("img/guest/TOPO/MapServer/WMSServer", "image/png"), "orto" => ("PZGIK/ORTO/WMS/StandardResolution", "image/jpeg"), _ => throw new Blad(400, "Nie ma takiej mapy.") };
		string kat = Path.Combine(dane, "mapy-vr", rodz, z.ToString()), p = Path.Combine(kat, x + "_" + y);
		if (File.Exists(p)) return (typ, await File.ReadAllBytesAsync(p, ct));
		const double R = 20037508.342789244;
		double k = 2 * R / (1 << z);
		string q = FormattableString.Invariant($"https://mapy.geoportal.gov.pl/wss/service/{u}?SERVICE=WMS&REQUEST=GetMap&VERSION=1.1.1&LAYERS=Raster&STYLES=&FORMAT={typ}&SRS=EPSG:3857&WIDTH=512&HEIGHT=512&BBOX={-R + x * k:F3},{R - (y + 1) * k:F3},{-R + (x + 1) * k:F3},{R - y * k:F3}");
		await mapa.WaitAsync(ct);
		try
		{
			using HttpResponseMessage o = await H.GetAsync(q, ct);
			byte[] d = o.IsSuccessStatusCode && o.Content.Headers.ContentType?.MediaType?.StartsWith("image/") == true ? await o.Content.ReadAsByteArrayAsync(ct) : null;
			if (d == null || d.Length < 60 || d.Length > 4_000_000) throw new Blad(502, "Geoportal nie odpowiada.");
			Directory.CreateDirectory(kat);
			string tmp = p + "." + Rdzen.Id();
			await File.WriteAllBytesAsync(tmp, d, ct);
			File.Move(tmp, p, overwrite: true);
			return (typ, d);
		}
		catch (Exception x2) when (x2 is HttpRequestException or IOException || x2 is TaskCanceledException && !ct.IsCancellationRequested) { throw new Blad(502, "Brak mapy: komputer sztabu nie łączy się z Geoportalem."); }
		finally { mapa.Release(); }
	}
}
