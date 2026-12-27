using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GForce.Usluga;

/// <summary>
/// Gogle VR: parowanie telefonu ze stanowiskiem, sesje i strumień zmian. Tylko odczyt akcji.
/// Zaufane telefony leżą w pliku klucze/vr.json, a nie w bazie: schemat bazy się nie zmienia (można wrócić do 12.0.0),
/// a wczytanie starego zapisu nie przywraca cofniętego zaufania. Sesje są tylko w pamięci.
/// </summary>
public sealed class Vr(Rdzen r, Dowodzenie d, Siec siec, string dane, VrModul modul)
{
	public const long KodMs = 120_000;

	private const long ProsbaMs = 60_000, CiszaMs = 20_000;

	private const int OdbiorMs = 8000, Log1 = 3000;

	public sealed class Zaufany
	{
		public string Telefon { get; set; }
		public string Konto { get; set; }
		public string Stanowisko { get; set; }
		public string Komputer { get; set; }
		public string Model { get; set; }
		public string Dodal { get; set; }
		public long Czas { get; set; }
		public JsonElement? Sprzet { get; set; }
		public long SprzetCzas { get; set; }
	}

	public sealed class Ust
	{
		public bool Live { get; set; } = true;
		public List<Zaufany> Telefony { get; set; } = new List<Zaufany>();
		public List<string> Zakonczone { get; set; } = new List<string>();
	}

	private sealed class Kod { public string Skrot, Sztab, Stanowisko, Komputer, Kto, Telefon, Konto, Znak, Model; public long Wygasa; public bool Uzyty; }

	private sealed class Prosba { public string Co, Kto; public long Wygasa; }

	private sealed class Sesja
	{
		public string Rola, Id, Sztab, Operacja, Nazwa, Telefon, Konto, Stanowisko, Logowanie, Kto, Stan, Powod, Epoka = Rdzen.Id();
		public long Czas, Wygasa, Ostatnio, N, Od, Wersja = -1, Opoznienie;
		public int Czeka;
		public JsonElement? Diag;
		public readonly Dictionary<string, (long w, string j, VrWidok.Ob o)> Ob = new();
		public readonly List<(long n, string typ, string id)> Zmiany = new();
		public bool Zywa => Stan is "czeka" or "otwiera" or "aktywna";
	}

	private static readonly JsonSerializerOptions J = new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

	private readonly Baza b = r.B;

	private readonly string plik = Path.Combine(dane, "klucze", "vr.json");

	private readonly object br = new object();

	private Dictionary<string, Ust> ust;

	private readonly List<Kod> kody = new();

	private readonly Dictionary<string, Prosba> prosby = new();

	private readonly Dictionary<string, long> wersje = new();

	private readonly List<Sesja> sesje = new();

	private static long T => Rdzen.Teraz;

	// ---------- ustawienia ----------
	private Ust U(string sztab)
	{
		if (ust == null)
		{
			try { ust = JsonSerializer.Deserialize<Dictionary<string, Ust>>(File.ReadAllText(plik)); }
			catch (Exception x) when (x is IOException or JsonException) { if (File.Exists(plik)) Log.Pisz("Plik parowania VR jest uszkodzony. Telefony trzeba sparować od nowa."); }
			ust ??= new Dictionary<string, Ust>();
		}
		return ust.TryGetValue(sztab, out Ust u) ? u : ust[sztab] = new Ust();
	}

	private void Zapisz()
	{
		File.WriteAllText(plik + ".tmp", JsonSerializer.Serialize(ust));
		File.Move(plik + ".tmp", plik, overwrite: true);
	}

	private static void Dow(Kto k) { if (!k.Dowodzi) throw new Blad(403, "Gogle VR otwiera sztabowiec lub administrator."); }

	private void Adm(Kto k) { if (!k.Admin) throw new Blad(403, "To ustawienie zmienia administrator."); }

	/// <summary>Telefon ma od razu zobaczyć prośbę: podbija wersję, którą dostaje w /t/sync, i budzi czekające połączenia.</summary>
	private void Szturchnij(string sztab, string telefon) { lock (br) wersje[telefon] = Math.Max(T, wersje.GetValueOrDefault(telefon) + 1); r.Zmiana(sztab); }

	// ---------- sztab ----------
	public object Rob(Kto k, string m, string co, string id, JsonElement e, bool zdalne)
	{
		if (m == "GET") return co == "apk" ? new { apk = Convert.ToBase64String(modul.Apk()) } : Stan(k, zdalne);
		Dow(k);
		switch (co)
		{
		case "modul":
			Adm(k);
			if (zdalne) throw new Blad(403, "Moduł instaluje się na komputerze z serwerem.");
			if (id is "sprawdz" or "instaluj")
			{
				byte[] z;
				try { z = Convert.FromBase64String(e.Tajne("plik") ?? ""); } catch (FormatException) { throw new Blad(400, "To nie jest moduł VR."); }
				if (id == "sprawdz") return modul.Sprawdz(z);
				lock (br) { foreach (Sesja s in sesje.Where(s => s.Zywa)) Koncz(s, "Trwa wymiana modułu VR."); }
				object o = modul.Instaluj(z);
				r.Hist(k.Sztab, k, "moduł VR", null, "instalacja", "wykonano"); r.ZmianaWszystkich();
				return o;
			}
			object w = modul.Rob(id);
			if (!modul.Dziala) lock (br) foreach (Sesja s in sesje.Where(s => s.Zywa)) Koncz(s, "Moduł VR został wyłączony.");
			r.Hist(k.Sztab, k, "moduł VR", null, id, "wykonano"); r.ZmianaWszystkich();
			return w;
		case "live":
			Adm(k);
			lock (br) { U(k.Sztab).Live = e.Tak("tak"); Zapisz(); if (!e.Tak("tak")) foreach (Sesja s in sesje.Where(s => s.Zywa && s.Sztab == k.Sztab)) Koncz(s, "Administrator wyłączył podgląd akcji w VR."); }
			r.Hist(k.Sztab, k, "VR na żywo", null, e.Tak("tak") ? "włączone" : "wyłączone", "wykonano");
			break;
		case "kod": return NowyKod(k, id == "anuluj");
		case "telefon": Decyzja(k, id, e.Tak("tak")); break;
		case "cofnij": Cofnij(k, id); break;
		case "prosba": Popros(k, id, e.Z("co", "czynność", "sprzet", "gogle")); break;
		case "otworz": return Otworz(k, id);
		case "zakoncz":
			lock (br)
			{
				Sesja s = sesje.Find(x => x.Id == id && x.Sztab == k.Sztab && (x.Stanowisko == k.Urzadzenie || k.Admin)) ?? throw new Blad(404, "Nie ma takiej sesji VR.");
				if (s.Zywa) Koncz(s, "Sztab zakończył VR.");
			}
			break;
		default: throw new Blad(404, "Nieznana czynność.");
		}
		r.Zmiana(k.Sztab);
		return Stan(k, zdalne);
	}

	public object Stan(Kto k, bool zdalne)
	{
		Dow(k);
		Wiersz o = d.Biezaca(k.Sztab);
		lock (br)
		{
			foreach (Sesja s in sesje.Where(s => s.Zywa).ToList()) Pilnuj(s);
			Sprzataj();
			Ust u = U(k.Sztab);
			Kod kod = kody.Find(x => x.Stanowisko == k.Urzadzenie && x.Sztab == k.Sztab && x.Wygasa > T);
			return new
			{
				modul = modul.Stan(),
				u.Live,
				admin = k.Admin && !zdalne,
				akcja = o == null ? null : new { id = o.S("id"), nazwa = o.S("kryptonim"), trwa = o.S("stan") == "trwa", cwiczenie = o.S("rodzaj") == "ćwiczenie" },
				czeka = kod?.Uzyty == true ? new { telefon = kod.Telefon, znak = kod.Znak, model = kod.Model } : null,
				telefony = u.Telefony.Where(x => x.Stanowisko == k.Urzadzenie || k.Admin).Select(x =>
				{
					Wiersz t = b.Jeden("SELECT t.znak, t.zgoda, u.ostatnio, u.odlaczono, k.stan, k.rola FROM telefony t JOIN urzadzenia u ON u.id=t.id AND u.konto=t.konto JOIN konta k ON k.id=t.konto WHERE t.id=? AND t.sztab=?", x.Telefon, k.Sztab);
					return new { id = x.Telefon, znak = t?.S("znak") ?? "telefon usunięty", model = x.Model, tu = x.Stanowisko == k.Urzadzenie, komputer = x.Komputer, x.Czas, x.Sprzet, x.SprzetCzas, wazny = t != null && t.N("zgoda") == 1 && t["odlaczono"] == null && t.S("stan") == "aktywne", online = t != null && T - t.N("ostatnio") < 100_000, dowodzi = t?.S("rola") is "dowodca" or "administrator" };
				}).ToList(),
				sesja = sesje.Where(s => s.Sztab == k.Sztab && s.Stanowisko == k.Urzadzenie).OrderByDescending(s => s.Czas).Take(1).Select(s => new { s.Id, s.Telefon, s.Operacja, s.Nazwa, s.Stan, s.Powod, s.Czas, s.Ostatnio, s.Wygasa, utracona = s.Stan == "aktywna" && T - s.Ostatnio > CiszaMs, s.Diag, opoznienie = s.Opoznienie }).FirstOrDefault(),
				inne = sesje.Count(s => s.Sztab == k.Sztab && s.Stanowisko != k.Urzadzenie && s.Zywa),
				czas = T
			};
		}
	}

	private object NowyKod(Kto k, bool anuluj)
	{
		lock (br) kody.RemoveAll(x => x.Wygasa < T || (x.Sztab == k.Sztab && x.Stanowisko == k.Urzadzenie));
		if (anuluj) return new { ok = true };
		Wymagaj();
		if (siec.Certyfikat == null) throw new Blad(409, "Serwer nie przyjmuje połączeń z sieci. Uruchom instalator i wybierz „Serwer główny”.");
		r.Hamuj("vrkod:" + k.Id, 20, 600);
		string s = RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 8);
		string komp = b.Jeden("SELECT nazwa FROM urzadzenia WHERE id=? AND konto=?", k.Urzadzenie, k.Id)?.S("nazwa") ?? "komputer sztabu";
		lock (br) kody.Add(new Kod { Skrot = Rdzen.Skrot(s), Sztab = k.Sztab, Stanowisko = k.Urzadzenie, Komputer = komp, Kto = k.Nazwa, Wygasa = T + KodMs });
		// w kodzie QR nie ma hasła, stałego klucza ani danych akcji: tylko odcisk serwera i kod jednorazowy
		return new { kod = s[..4] + "-" + s[4..], qr = "SGVR1." + Siec.B64(JsonSerializer.SerializeToUtf8Bytes(new { p = siec.Odcisk, k = s, s = komp })), wygasa = T + KodMs };
	}

	private void Decyzja(Kto k, string telefon, bool tak)
	{
		lock (br)
		{
			Kod kod = kody.Find(x => x.Uzyty && x.Telefon == telefon && x.Sztab == k.Sztab && x.Stanowisko == k.Urzadzenie && x.Wygasa > T) ?? throw new Blad(409, "Ta prośba o połączenie wygasła. Pokaż kod jeszcze raz.");
			kody.Remove(kod);
			if (tak)
			{
				Ust u = U(k.Sztab);
				u.Telefony.RemoveAll(x => x.Telefon == telefon && x.Stanowisko == k.Urzadzenie);
				if (u.Telefony.Count >= 100) throw new Blad(409, "Za dużo sparowanych telefonów. Usuń nieużywane.");
				u.Telefony.Add(new Zaufany { Telefon = telefon, Konto = kod.Konto, Stanowisko = k.Urzadzenie, Komputer = kod.Komputer, Model = kod.Model, Dodal = k.Nazwa, Czas = T });
				Zapisz();
			}
			r.Hist(k.Sztab, k, tak ? "sparowanie gogli VR" : "odmowa dla gogli VR", kod.Konto, kod.Znak, "wykonano", kod.Komputer);
		}
		Szturchnij(k.Sztab, telefon);
	}

	private void Cofnij(Kto k, string telefon)
	{
		lock (br)
		{
			if (U(k.Sztab).Telefony.RemoveAll(x => x.Telefon == telefon && (x.Stanowisko == k.Urzadzenie || k.Admin)) == 0) throw new Blad(404, "Nie ma takiego telefonu.");
			Zapisz();
			foreach (Sesja s in sesje.Where(s => s.Zywa && s.Telefon == telefon)) Pilnuj(s);
		}
		r.Hist(k.Sztab, k, "cofnięcie gogli VR", null, telefon, "wykonano");
		Szturchnij(k.Sztab, telefon);
	}

	private Zaufany Moj(Kto k, string telefon) => U(k.Sztab).Telefony.Find(x => x.Telefon == telefon && x.Stanowisko == k.Urzadzenie) ?? throw new Blad(404, "Ten telefon nie jest sparowany z tym stanowiskiem.");

	private void Popros(Kto k, string telefon, string co)
	{
		Wymagaj();
		lock (br) { Moj(k, telefon); prosby[telefon] = new Prosba { Co = co, Kto = k.Nazwa, Wygasa = T + ProsbaMs }; }
		Szturchnij(k.Sztab, telefon);
	}

	private void Wymagaj() { if (!modul.Dziala) throw new Blad(409, "Moduł VR nie jest zainstalowany albo jest wyłączony."); }

	private object Otworz(Kto k, string telefon)
	{
		Wymagaj();
		Wiersz o = d.Biezaca(k.Sztab);
		if (o == null || o.S("stan") != "trwa") throw new Blad(409, "Nie ma trwającej akcji. W przygotowaniu i po zakończeniu VR na żywo nie działa.");
		Sesja s;
		lock (br)
		{
			Moj(k, telefon);
			if (!U(k.Sztab).Live) throw new Blad(409, "Administrator wyłączył podgląd akcji w VR. Ćwiczenia na telefonie dalej działają.");
			foreach (Sesja x in sesje.Where(x => x.Zywa && x.Sztab == k.Sztab)) Pilnuj(x);
			if (sesje.Any(x => x.Zywa && x.Stanowisko == k.Urzadzenie && x.Sztab == k.Sztab)) throw new Blad(409, "Na tym stanowisku VR jest już otwarte albo czeka na telefon.");
			if (sesje.Any(x => x.Zywa && x.Telefon == telefon)) throw new Blad(409, "Ten telefon pokazuje już VR z innego stanowiska.");
			s = new Sesja { Id = Rdzen.Id() + Rdzen.Id(), Sztab = k.Sztab, Operacja = o.S("id"), Nazwa = o.S("kryptonim"), Telefon = telefon, Stanowisko = k.Urzadzenie, Logowanie = k.Sesja, Kto = k.Nazwa, Stan = "czeka", Czas = T, Ostatnio = T, Wygasa = T + ProsbaMs };
			sesje.Add(s);
		}
		r.Hist(k.Sztab, k, "otwarcie VR", null, o.S("kryptonim"), "oczekuje");
		Szturchnij(k.Sztab, telefon);
		return new { id = s.Id, wygasa = s.Wygasa };
	}

	private void Koncz(Sesja s, string powod, string stan = "koniec")
	{
		s.Stan = stan; s.Powod = powod; s.Ob.Clear(); s.Zmiany.Clear();
		List<string> z = U(s.Sztab).Zakonczone;
		z.Add(s.Id); if (z.Count > 200) z.RemoveRange(0, z.Count - 200);
		Zapisz();
		Szturchnij(s.Sztab, s.Telefon);
	}

	/// <summary>Sprawdza, czy sesja ma jeszcze prawo trwać. Wołane przy każdym odczycie, więc cofnięcie dostępu działa najpóźniej po sekundzie.</summary>
	private void Pilnuj(Sesja s)
	{
		if (!s.Zywa) return;
		if (s.Stan is "czeka" or "otwiera" && T > s.Wygasa) { Koncz(s, s.Stan == "czeka" ? "Telefon nie odpowiedział na prośbę." : "Telefon nie otworzył widoku VR.", "wygasla"); return; }
		Wiersz o = d.Biezaca(s.Sztab);
		string p = o == null || o.S("id") != s.Operacja || o.S("stan") != "trwa" ? "Akcja została zakończona."
			: !modul.Dziala ? "Moduł VR został wyłączony."
			: !U(s.Sztab).Live ? "Administrator wyłączył podgląd akcji w VR."
			: !U(s.Sztab).Telefony.Any(x => x.Telefon == s.Telefon && x.Stanowisko == s.Stanowisko) ? "Cofnięto połączenie telefonu ze stanowiskiem."
			: b.Jeden("SELECT 1 x FROM sesje s JOIN konta k ON k.id=s.konto WHERE s.skrot=? AND s.wygasa>? AND k.stan='aktywne' AND k.rola<>'uczestnik'", s.Logowanie, T) == null ? "Operator wylogował się ze sztabu albo stracił uprawnienia." : null;
		if (p != null) Koncz(s, p);
	}

	private void Sprzataj()
	{
		sesje.RemoveAll(s => !s.Zywa && T - s.Czas > 3_600_000);
		foreach (string x in prosby.Where(p => p.Value.Wygasa < T).Select(p => p.Key).ToList()) prosby.Remove(x);
	}

	// ---------- telefon ----------
	/// <summary>Dokładane do /t/sync, gdy telefon zna VR (podaje vv). Starsze telefony nic nie dostają.</summary>
	public (long v, object o) DlaTelefonu(string telefon, string sztab)
	{
		lock (br)
		{
			foreach (Sesja x in sesje.Where(x => x.Telefon == telefon).ToList()) Pilnuj(x);
			Sesja s = sesje.Where(x => x.Telefon == telefon && x.Zywa).OrderByDescending(x => x.Czas).FirstOrDefault();
			prosby.TryGetValue(telefon, out Prosba p);
			if (p != null && p.Wygasa < T) p = null;
			List<Zaufany> z = U(sztab).Telefony.Where(x => x.Telefon == telefon).ToList();
			return (wersje.GetValueOrDefault(telefon), new { v = wersje.GetValueOrDefault(telefon), modul = modul.Dziala, para = z.Select(x => x.Komputer).ToList(), prosba = p == null ? null : new { co = p.Co, kto = p.Kto, do_ = p.Wygasa }, sesja = s == null ? null : new { id = s.Id, s.Nazwa, s.Kto, s.Stan, s.Wygasa } });
		}
	}

	public async Task<object> Telefon(string m, string co, Kto k, string telefon, string znak, string model, Func<JsonElement> e, Func<string, string> q, CancellationToken ct)
	{
		switch (m + " " + co)
		{
		case "POST paruj": return Paruj(k, telefon, znak, model, e());
		case "POST sprzet":
		{
			JsonElement x = e();
			if (x.GetRawText().Length > 3000) throw new Blad(400, "Za duży opis sprzętu.");
			lock (br)
			{
				foreach (Zaufany z in U(k.Sztab).Telefony.Where(z => z.Telefon == telefon)) { z.Sprzet = x.Clone(); z.SprzetCzas = T; }
				prosby.Remove(telefon); Zapisz();
			}
			Szturchnij(k.Sztab, telefon);
			return new { ok = true };
		}
		case "POST zgoda":
		{
			JsonElement x = e();
			lock (br)
			{
				Sesja s = Sesja1(x.T("sesja", 40), telefon);
				if (s.Stan != "czeka") throw new Blad(409, s.Powod ?? "Ta prośba jest już nieaktualna.");
				if (!x.Tak("tak")) Koncz(s, "Odmowa na telefonie.", "odmowa");
				else { s.Stan = "otwiera"; s.Konto = k.Id; s.Wygasa = T + ProsbaMs; s.Ostatnio = T; }
			}
			Szturchnij(k.Sztab, telefon);
			return new { ok = true };
		}
		case "POST stan":
		{
			JsonElement x = e();
			bool zmiana = false;
			lock (br)
			{
				Sesja s = Sesja1(x.T("sesja", 40), telefon);
				if (!s.Zywa) return new { koniec = s.Powod };
				if (s.Stan == "czeka") throw new Blad(409, "Najpierw potwierdź na telefonie.");
				s.Ostatnio = T;
				if (x.TryGetProperty("diag", out JsonElement g) && g.GetRawText().Length < 2000) { s.Diag = g.Clone(); if (g.L("opoznienie") is double op) s.Opoznienie = (long)op; }
				string st = x.T("stan", 12);
				if (st == "gotowe" && s.Stan == "otwiera") { s.Stan = "aktywna"; zmiana = true; }
				if (st == "koniec") { Koncz(s, "Zamknięto na telefonie."); zmiana = true; }
			}
			if (zmiana) r.Zmiana(k.Sztab);
			return new { ok = true };
		}
		case "POST wznow": return Wznow(k, telefon, e());
		case "GET dane":
			long.TryParse(q("od"), out long od);
			return await Dane(k, telefon, q("sesja"), od, q("epoka"), q("czekaj") == "1", ct);
		default: throw new Blad(404, "Nie ma takiego adresu.");
		}
	}

	private Sesja Sesja1(string id, string telefon)
	{
		Sesja s = sesje.Find(x => x.Id == id && x.Telefon == telefon);
		if (s != null) { Pilnuj(s); return s; }
		throw new Blad(410, "Serwer nie zna tej sesji VR.", new { stan = "nieznana" });
	}

	private object Paruj(Kto k, string telefon, string znak, string model, JsonElement e)
	{
		r.Hamuj("vrpar:" + telefon, 6, 600);
		r.Hamuj("vrpar-sztab:" + k.Sztab, 60, 600);
		Wymagaj();
		string s = Rdzen.CzystyKod(e.T("kod", 20)), h = Rdzen.Skrot(s);
		lock (br)
		{
			Kod kod = kody.Find(x => x.Skrot == h && x.Sztab == k.Sztab);
			if (kod == null) throw new Blad(403, "Zły kod albo kod z innego sztabu. Pokaż na komputerze nowy.");
			if (kod.Wygasa < T) { kody.Remove(kod); throw new Blad(403, "Kod wygasł. Pokaż na komputerze nowy."); }
			if (kod.Uzyty) throw new Blad(403, "Ten kod został już użyty. Pokaż na komputerze nowy.");
			kod.Uzyty = true; kod.Telefon = telefon; kod.Konto = k.Id; kod.Znak = znak; kod.Model = model; kod.Wygasa = T + KodMs;
			r.Zwolnij("vrpar:" + telefon);
			r.Zmiana(k.Sztab);
			return new { ok = true, komputer = kod.Komputer };
		}
	}

	/// <summary>Po restarcie serwera sesji nie ma już w pamięci. Telefon może ją odtworzyć tylko, gdy nikt jej nie zakończył, a prawa są te same.</summary>
	private object Wznow(Kto k, string telefon, JsonElement e)
	{
		r.Hamuj("vrwzn:" + telefon, 30, 600);
		Wymagaj();
		string id = e.T("sesja", 40), op = e.T("akcja", 40);
		lock (br)
		{
			Ust u = U(k.Sztab);
			Sesja s = sesje.Find(x => x.Id == id && x.Telefon == telefon);
			if (s != null) { Pilnuj(s); return s.Zywa ? new { sesja = s.Id } : throw new Blad(410, s.Powod, new { stan = "koniec" }); }
			Zaufany z = u.Telefony.Find(x => x.Telefon == telefon) ?? throw new Blad(403, "Ten serwer nie zna tego telefonu. Sparuj go jeszcze raz ze stanowiskiem.", new { stan = "koniec" });
			if (u.Zakonczone.Contains(id)) throw new Blad(410, "Sztab zakończył tę sesję VR.", new { stan = "koniec" });
			if (!u.Live) throw new Blad(409, "Administrator wyłączył podgląd akcji w VR.", new { stan = "koniec" });
			Wiersz o = d.Biezaca(k.Sztab);
			if (o == null || o.S("id") != op || o.S("stan") != "trwa") throw new Blad(410, "Akcja została zakończona.", new { stan = "koniec" });
			Wiersz l = b.Jeden("SELECT s.skrot, k.stopien, k.imie, k.nazwisko FROM sesje s JOIN konta k ON k.id=s.konto WHERE s.urzadzenie=? AND k.sztab=? AND k.stan='aktywne' AND k.rola<>'uczestnik' AND s.wygasa>? ORDER BY s.ostatnio DESC LIMIT 1", z.Stanowisko, k.Sztab, T) ?? throw new Blad(403, "Nikt nie jest zalogowany na stanowisku. Otwórz VR ze sztabu.", new { stan = "koniec" });
			if (sesje.Any(x => x.Zywa && x.Stanowisko == z.Stanowisko)) throw new Blad(409, "Na tym stanowisku otwarto już inne VR.", new { stan = "koniec" });
			sesje.Add(new Sesja { Id = id, Sztab = k.Sztab, Operacja = op, Nazwa = o.S("kryptonim"), Telefon = telefon, Konto = k.Id, Stanowisko = z.Stanowisko, Logowanie = l.S("skrot"), Kto = Rdzen.Nazwa(l), Stan = "aktywna", Czas = T, Ostatnio = T });
		}
		r.Zmiana(k.Sztab);
		return new { sesja = id };
	}

	private async Task<object> Dane(Kto k, string telefon, string sesja, long od, string epoka, bool czekaj, CancellationToken ct)
	{
		long kon = T + OdbiorMs;
		while (true)
		{
			Task sygnal = r.Sygnal;
			if (!siec.Czynny) throw new Blad(503, "Ten serwer przekazał prowadzenie.");
			lock (br)
			{
				Sesja s = Sesja1(sesja, telefon);
				if (!s.Zywa) return new { koniec = s.Powod };
				if (s.Stan == "czeka") throw new Blad(409, "Najpierw potwierdź na telefonie.");
				if (s.Konto != k.Id) { Koncz(s, "Telefon zalogował się na inne konto."); return new { koniec = s.Powod }; }
				s.Ostatnio = T;
				Licz(s, k);
				bool pelny = od <= 0 || epoka != s.Epoka || od < s.Od || od > s.N;
				if (pelny || od < s.N || !czekaj || T >= kon) return Odp(s, od, pelny);
			}
			await Task.WhenAny(sygnal, Task.Delay(1000, ct));
			ct.ThrowIfCancellationRequested();
		}
	}

	/// <summary>Porównuje bazę z tym, co telefon już dostał. Numer rośnie z każdą zmianą, więc zmiana w trakcie pobierania nigdy nie ginie.</summary>
	private void Licz(Sesja s, Kto k)
	{
		long w = r.Wersja(s.Sztab);
		string rola = k.Rola;
		if (w == s.Wersja && s.Rola == rola) return;
		s.Wersja = w; s.Rola = rola;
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
		if (s.Zmiany.Count > Log1) { int ile = s.Zmiany.Count - Log1 / 2; s.Od = s.Zmiany[ile - 1].n; s.Zmiany.RemoveRange(0, ile); }
	}

	private object Odp(Sesja s, long od, bool pelny)
	{
		Wiersz o = b.Jeden("SELECT kryptonim, rodzaj, miejsce, lat, lon, promien FROM operacje WHERE id=?", s.Operacja);
		var ob = pelny ? s.Ob.Select(x => (object)new { n = x.Value.w, typ = "dodaj", id = x.Key, w = x.Value.w, x.Value.o }).ToList()
			// obiekt zmieniony kilka razy idzie raz, w ostatniej postaci; dodany i zaraz usunięty idzie tylko jako usunięcie
			: s.Zmiany.Where(x => x.n > od).GroupBy(x => x.id).Select(g => g.Last()).OrderBy(x => x.n).Select(x => s.Ob.TryGetValue(x.id, out var y) ? (object)new { x.n, x.typ, x.id, y.w, y.o } : new { x.n, typ = "usun", x.id, w = x.n }).ToList();
		return new Dictionary<string, object> { ["epoka"] = s.Epoka, ["n"] = s.N, ["od"] = pelny ? 0 : od, ["pelny"] = pelny, ["zmiany"] = JsonSerializer.SerializeToElement(ob, J), ["czas"] = T, ["czeka"] = s.Czeka, ["protokol"] = VrModul.Protokol,
			["akcja"] = JsonSerializer.SerializeToElement(new { id = s.Operacja, nazwa = o.S("kryptonim"), miejsce = o.S("miejsce"), la = o.D("lat"), lo = o.D("lon"), promien = o.N("promien"), cwiczenie = o.S("rodzaj") == "ćwiczenie" }, J) };
	}
}
