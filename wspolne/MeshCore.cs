using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;

namespace Sokol.Radio;

/// <summary>
/// Radio MeshCore (LoRa) podłączone do komputera sztabu przez USB albo Wi-Fi. Wspólne dla G-Force i CCTVG.
/// Protokół: „Companion Protocol” MeshCore, ramki '&lt;' do radia i '&gt;' z radia, potem długość (2 bajty, LE) i treść.
/// Zespół rozmawia na prywatnym, szyfrowanym kanale SOKOL. Kluczem kanału rządzi radio, żeby oba programy i komputer zapasowy miały ten sam.
/// </summary>
public sealed class MeshCore : IDisposable
{
	public const string Kanal = "SOKOL";

	public sealed class Ustawienia
	{
		/// <summary>"" – wyłączone, "usb" – port COM, "wifi" – adres radia.</summary>
		public string Sposob { get; set; } = "";
		public string Adres { get; set; } = "";
		public string Klucz { get; set; } = "";
		/// <summary>Rozkazy dla wszystkich i dla grup idą też przez radio.</summary>
		public bool Rozkazy { get; set; } = true;
		/// <summary>G-Force: do którego sztabu należy radio.</summary>
		public string Sztab { get; set; } = "";
	}

	public sealed class Wiad
	{
		public string Id { get; set; }
		public string Od { get; set; }
		public string Tekst { get; set; }
		public long T { get; set; }
		public bool Moja { get; set; }
		/// <summary>Moje: czeka, wyslano (radio nadało, co nie znaczy, że ktoś przeczytał), przepadlo.</summary>
		public string Stan { get; set; }
		public double? Lat { get; set; }
		public double? Lon { get; set; }
		/// <summary>Kiedy radio podało tę pozycję. 0 – współrzędne były w treści wiadomości.</summary>
		public long PozT { get; set; }
		public bool Sos { get; set; }
		public long Potw { get; set; }
		public string PotwKto { get; set; }
	}

	private sealed class Zapis
	{
		public Ustawienia U { get; set; } = new();
		public List<Wiad> Wiadomosci { get; set; } = new();
	}

	private sealed class Kontakt { public string Nazwa; public double? Lat, Lon; public long T; }

	private sealed class BladRadia(string t) : Exception(t);

	private const int MaxRamka = 176, MaxTekst = 160, Pamietaj = 200;
	private const long Przeterminowane = 30 * 60000L;

	private readonly object gate = new();
	private readonly string plik;
	private readonly Action<string> log;
	private readonly Zapis z;
	private readonly Dictionary<string, Kontakt> kontakty = new();
	private readonly AutoResetEvent budz = new(false);
	private readonly Thread watek;
	private volatile bool koniec, przelacz, nowyKlucz, saWiadomosci;
	private Stream lacze; private IDisposable gniazdo; private BlockingCollection<byte[]> ramki;
	private bool polaczone; private string blad = "", nazwa = "", model = ""; private double freq, bw; private int sf, cr, bateria, kanal = -1;
	private uint ostatniCzas;

	/// <summary>Nowa wiadomość z radia. Wołane z wątku radia, bez żadnej blokady.</summary>
	public event Action<Wiad> Odebrano;

	private static long Teraz => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

	public MeshCore(string plik, Action<string> log)
	{
		this.plik = plik; this.log = log ?? (_ => { });
		try { z = File.Exists(plik) ? JsonSerializer.Deserialize<Zapis>(File.ReadAllText(plik)) ?? new() : new(); }
		catch (Exception e) when (e is JsonException or IOException)
		{
			try { File.Copy(plik, plik + ".uszkodzony", true); } catch (IOException) { }
			this.log("Radio: uszkodzone ustawienia, zaczynam od nowa."); z = new();
		}
		watek = new Thread(Petla) { IsBackground = true, Name = "MeshCore" };
	}

	public void Start() => watek.Start();

	public void Dispose() { koniec = true; budz.Set(); Rozlacz(); if (watek.IsAlive) watek.Join(3000); }

	public Ustawienia U { get { lock (gate) return z.U; } }

	private void Zapisz()
	{
		// wołane pod blokadą
		while (z.Wiadomosci.Count > Pamietaj)
		{
			int i = z.Wiadomosci.FindIndex(w => !(w.Sos && w.Potw == 0) && w.Stan != "czeka"); if (i < 0) break;
			z.Wiadomosci.RemoveAt(i);
		}
		try { File.WriteAllText(plik + ".tmp", JsonSerializer.Serialize(z)); File.Move(plik + ".tmp", plik, true); }
		catch (Exception e) when (e is IOException or UnauthorizedAccessException) { log("Radio: nie zapisano na dysku: " + e.Message); }
	}

	/// <summary>Zwraca opis błędu albo null, gdy ustawienia przyjęto.</summary>
	public string Ustaw(string sposob, string adres, bool rozkazy, string sztab = "")
	{
		adres = (adres ?? "").Trim();
		if (sposob is not ("" or "usb" or "wifi")) return "Nieznany sposób połączenia.";
		if (sposob == "usb" && !(OperatingSystem.IsWindows() ? Regex.IsMatch(adres, "^COM[0-9]{1,3}$") : adres.StartsWith("/dev/"))) return "Wybierz port, do którego podłączono radio.";
		if (sposob == "wifi" && !Regex.IsMatch(adres, "^[A-Za-z0-9.-]{1,200}(:[0-9]{1,5})?$")) return "Podaj adres radia, na przykład 192.168.1.60.";
		lock (gate)
		{
			bool inne = z.U.Sposob != sposob || z.U.Adres != adres;
			z.U.Sposob = sposob; z.U.Adres = sposob == "" ? "" : adres; z.U.Rozkazy = rozkazy; z.U.Sztab = sztab ?? "";
			if (inne) { przelacz = true; blad = ""; }
			Zapisz();
			if (!inne) return null;
		}
		Rozlacz(); budz.Set(); return null;
	}

	public void NowyKlucz() { nowyKlucz = true; budz.Set(); Obudz(); }

	/// <summary>Link i kod QR dla aplikacji MeshCore w telefonie. Kto go ma, czyta i pisze na kanale.</summary>
	public string Link() { lock (gate) return z.U.Klucz == "" ? null : $"meshcore://channel/add?name={Kanal}&secret={z.U.Klucz}"; }

	public bool WysylaRozkazy { get { lock (gate) return z.U.Sposob != "" && z.U.Rozkazy; } }

	public Wiad Wyslij(string tekst)
	{
		var w = new Wiad { Id = Guid.NewGuid().ToString("N").Substring(0, 12), Od = "Sztab", Tekst = Regex.Replace(tekst ?? "", @"\s+", " ").Trim(), T = Teraz, Moja = true, Stan = "czeka" };
		lock (gate) { z.Wiadomosci.Add(w); Zapisz(); }
		Obudz(); return w;
	}

	/// <summary>Człowiek w sztabie potwierdza SOS. Dopiero wtedy odpowiedź idzie przez radio.</summary>
	public bool Potwierdz(string id, string kto)
	{
		string od;
		lock (gate)
		{
			var w = z.Wiadomosci.Find(x => x.Id == id && x.Sos); if (w == null) return false;
			if (w.Potw != 0) return true;
			// powtórzone SOS tej samej osoby potwierdza się razem
			foreach (var x in z.Wiadomosci.Where(x => x.Sos && x.Potw == 0 && x.Od == w.Od)) { x.Potw = Teraz; x.PotwKto = kto; }
			od = w.Od; Zapisz();
		}
		Wyslij($"SOS od {od} przyjęte przez sztab.");
		return true;
	}

	public List<Wiad> NiepotwierdzoneSos() { lock (gate) return z.Wiadomosci.Where(w => w.Sos && w.Potw == 0).ToList(); }

	public object Stan()
	{
		string[] porty; try { porty = SerialPort.GetPortNames().Distinct().OrderBy(x => x.Length).ThenBy(x => x).ToArray(); } catch (Exception) { porty = Array.Empty<string>(); }
		lock (gate)
		{
			var nasi = z.Wiadomosci.Where(w => !w.Moja).GroupBy(w => w.Od).Select(g =>
			{
				var k = Znajdz(g.Key); var w = g.Last(); var zPoz = g.LastOrDefault(x => x.Lat != null && x.PozT == 0);
				bool zTresci = zPoz != null && (k?.Lat == null || zPoz.T > k.T);
				return new { nazwa = g.Key, ostatnio = w.T, lat = zTresci ? zPoz.Lat : k?.Lat, lon = zTresci ? zPoz.Lon : k?.Lon, pozt = zTresci ? zPoz.T : k?.T ?? 0 };
			}).OrderByDescending(x => x.ostatnio).Take(60).ToList();
			return new
			{
				sposob = z.U.Sposob, adres = z.U.Adres, rozkazy = z.U.Rozkazy, polaczone, blad, nazwa, model, freq, bw, sf, cr, bateria, porty, kanal = z.U.Klucz != "",
				pasmo = !polaczone || freq is >= 863 and <= 870, ludzie = nasi,
				wiadomosci = z.Wiadomosci.OrderBy(w => w.T).TakeLast(100).Select(w => new { w.Id, w.Od, w.Tekst, w.T, w.Moja, w.Stan, w.Lat, w.Lon, w.PozT, w.Sos, w.Potw, w.PotwKto }).ToList()
			};
		}
	}

	private Kontakt Znajdz(string n)
	{
		// dwa radia o tej samej nazwie: nie zgadujemy, czyja to pozycja
		var l = kontakty.Values.Where(k => k.Nazwa == n).Take(2).ToList(); return l.Count == 1 ? l[0] : null;
	}

	// ---------- wątek radia ----------
	private void Petla()
	{
		while (!koniec)
		{
			przelacz = false; string s, a; lock (gate) { s = z.U.Sposob; a = z.U.Adres; }
			if (s == "") { Przeterminuj(); budz.WaitOne(60000); continue; }
			try
			{
				Otworz(s, a); Przywitaj(s); long poll = 0, bat = 0, kon = 0;
				while (!koniec && !przelacz)
				{
					if (nowyKlucz) { nowyKlucz = false; UstawKanal(RandomNumberGenerator.GetBytes(16)); }
					Wysylaj();
					if (saWiadomosci || Teraz - poll > 15000) { saWiadomosci = false; Odbierz(); poll = Teraz; }
					if (Teraz - kon > 60000) { Kontakty(); kon = Teraz; }
					if (Teraz - bat > 120000) { var b = Zapytaj(new byte[] { 20 }, 12); if (b[0] == 12 && b.Length > 2) lock (gate) bateria = BitConverter.ToUInt16(b, 1); bat = Teraz; }
					if (ramki.TryTake(out var f, 1000)) { if (f.Length == 0) throw new BladRadia("Radio się rozłączyło. Sprawdź kabel i zasilanie."); Push(f); }
				}
			}
			catch (Exception e) when (e is BladRadia or IOException or SocketException or UnauthorizedAccessException or InvalidOperationException or ObjectDisposedException or ArgumentException or TimeoutException or OperationCanceledException or PlatformNotSupportedException)
			{
				if (!przelacz && !koniec)
				{
					string t = e switch
					{
						BladRadia => e.Message,
						UnauthorizedAccessException => $"Port {a} jest zajęty przez inny program.",
						SocketException or OperationCanceledException => $"Nie ma połączenia z radiem {a}.",
						_ => s == "usb" ? $"Nie ma radia na porcie {a}. Sprawdź kabel." : "Radio się rozłączyło."
					};
					bool nowy; lock (gate) { nowy = blad != t; blad = t; }
					if (nowy) log("Radio: " + t + (e is BladRadia ? "" : " [" + e.GetType().Name + ": " + e.Message + "]"));
				}
			}
			catch (Exception e) { lock (gate) blad = "Błąd łączności z radiem."; log("Radio, nieoczekiwany błąd: " + e); }
			Rozlacz(); lock (gate) { polaczone = false; kanal = -1; }
			Przeterminuj(); if (!koniec && !przelacz) budz.WaitOne(5000);
		}
	}

	private static readonly byte[] Koniec = new byte[0], Pobudka = new byte[1] { 0xFF };

	private void Obudz() { try { ramki?.TryAdd(Pobudka); } catch (Exception e) when (e is ObjectDisposedException or InvalidOperationException) { } }

	private void Otworz(string s, string a)
	{
		var kolejka = new BlockingCollection<byte[]>(); Stream l;
		if (s == "usb")
		{
			var p = new SerialPort(a, 115200, Parity.None, 8, StopBits.One) { WriteTimeout = 5000, ReadTimeout = 500 };
			// DTR potrzebują radia nRF52, a RTS potrafi zrestartować ESP32
			if (!a.StartsWith("/dev/pts/")) { p.DtrEnable = true; p.RtsEnable = false; }
			gniazdo = p; p.Open(); l = p.BaseStream;
		}
		else
		{
			string[] c = a.Split(':'); int port = c.Length > 1 ? int.Parse(c[1]) : 5000;
			if (port is < 1 or > 65535) throw new BladRadia("Zły numer portu w adresie radia.");
			var t = new TcpClient { NoDelay = true }; gniazdo = t; using var cz = new CancellationTokenSource(6000); t.ConnectAsync(c[0], port, cz.Token).AsTask().GetAwaiter().GetResult();
			l = t.GetStream(); l.WriteTimeout = 5000;
		}
		lacze = l; ramki = kolejka;
		new Thread(() => Czytaj(l, kolejka)) { IsBackground = true, Name = "MeshCore odbiór" }.Start();
	}

	private void Rozlacz() { var g = gniazdo; gniazdo = null; try { g?.Dispose(); } catch (Exception e) when (e is IOException or InvalidOperationException or UnauthorizedAccessException) { } }

	private static void Czytaj(Stream s, BlockingCollection<byte[]> k)
	{
		byte[] b = new byte[512], r = null; int stan = 0, dl = 0, n = 0;
		try
		{
			while (true)
			{
				int ile; try { ile = s.Read(b, 0, b.Length); } catch (TimeoutException) { continue; }
				if (ile <= 0) break;
				for (int i = 0; i < ile; i++)
				{
					byte c = b[i];
					switch (stan)
					{
						case 0: if (c == '>') stan = 1; break; // przed ramką bywają napisy ze startu radia
						case 1: dl = c; stan = 2; break;
						case 2: dl |= c << 8; if (dl is 0 or > MaxRamka) stan = 0; else { r = new byte[dl]; n = 0; stan = 3; } break;
						default: r[n++] = c; if (n == dl) { k.Add(r); stan = 0; } break;
					}
				}
			}
		}
		catch (Exception) { /* zamknięte albo wyjęty kabel */ }
		try { k.Add(Koniec); } catch (Exception) { }
	}

	private void Nadaj(byte[] d)
	{
		byte[] r = new byte[d.Length + 3]; r[0] = (byte)'<'; r[1] = (byte)d.Length; r[2] = (byte)(d.Length >> 8); d.CopyTo(r, 3); lacze.Write(r, 0, r.Length); lacze.Flush();
	}

	private byte[] Zapytaj(byte[] d, params int[] kody) => ZapytajDo(d, 6000, kody);

	/// <summary>Jedno polecenie naraz: wysyła i czeka na odpowiedź o podanym kodzie albo na błąd (1).</summary>
	private byte[] ZapytajDo(byte[] d, int ms, params int[] kody) { Nadaj(d); return Czekaj(ms, kody); }

	private byte[] Czekaj(int ms, params int[] kody)
	{
		long kiedy = Teraz + ms;
		while (true)
		{
			long zost = kiedy - Teraz; if (zost <= 0 || !ramki.TryTake(out var f, (int)Math.Min(zost, ms))) throw new BladRadia("Radio nie odpowiada.");
			if (f.Length == 0) throw new BladRadia("Radio się rozłączyło. Sprawdź kabel i zasilanie.");
			if (f[0] >= 0x80) Push(f); else if (f[0] == 1 || kody.Contains(f[0])) return f;
		}
	}

	private void Push(byte[] f) { if (f[0] == 0x83) saWiadomosci = true; else if (f[0] == 0x8A) Kontakt_(f); }

	private void Przywitaj(string s)
	{
		byte[] hej = new byte[13]; hej[0] = 1; Encoding.ASCII.GetBytes("Sokol").CopyTo(hej, 8); byte[] ja = null;
		for (int i = 0; ja == null && i < 5; i++)
			try { ja = ZapytajDo(hej, 2500, 5); } catch (BladRadia e) when (e.Message == "Radio nie odpowiada." && !koniec && !przelacz) { }
		if (ja == null || ja[0] != 5 || ja.Length < 58) throw new BladRadia("Urządzenie nie odpowiada jak radio MeshCore. Wgraj do niego MeshCore „Companion” w wersji " + (s == "usb" ? "USB." : "Wi-Fi."));
		byte[] inf = Zapytaj(new byte[] { 22, 3 }, 13); int ile = inf[0] == 13 && inf.Length > 3 && inf[1] >= 3 ? inf[3] : 8;
		byte[] czas = new byte[5]; czas[0] = 6; BitConverter.GetBytes((uint)(Teraz / 1000)).CopyTo(czas, 1); Zapytaj(czas, 0); // błąd = radio ma już późniejszy czas
		// kanał SOKOL: ten, który jest w radiu, a jak go nie ma, to nasz
		int wolny = -1, jest = -1; string klucz = null;
		for (int i = 1; i < ile; i++)
		{
			byte[] k = Zapytaj(new byte[] { 31, (byte)i }, 18); if (k[0] != 18 || k.Length < 50) break;
			string n = Napis(k, 2, 32), kl = Convert.ToHexString(k, 34, 16).ToLowerInvariant(); bool pusty = kl.All(c => c == '0');
			if (n == Kanal && !pusty) { jest = i; klucz = kl; break; }
			if (wolny < 0 && n == "") wolny = i;
		}
		lock (gate)
		{
			nazwa = Napis(ja, 58, ja.Length - 58); model = inf[0] == 13 && inf.Length >= 60 ? Napis(inf, 20, 40) : ""; freq = BitConverter.ToUInt32(ja, 48) / 1000.0; bw = BitConverter.ToUInt32(ja, 52) / 1000.0; sf = ja[56]; cr = ja[57]; kontakty.Clear();
			if (jest > 0) { kanal = jest; z.U.Klucz = klucz; Zapisz(); }
		}
		if (jest < 0)
		{
			if (wolny < 0) throw new BladRadia("W radiu nie ma wolnego kanału. Usuń jeden kanał w aplikacji MeshCore.");
			lock (gate) { kanal = wolny; klucz = z.U.Klucz; }
			UstawKanal(klucz.Length == 32 ? Convert.FromHexString(klucz) : RandomNumberGenerator.GetBytes(16));
		}
		lock (gate) { polaczone = true; blad = ""; }
		log($"Radio połączone: {nazwa}, {model}, {freq:0.000} MHz"); saWiadomosci = true;
	}

	private void UstawKanal(byte[] klucz)
	{
		byte[] d = new byte[50]; d[0] = 32; d[1] = (byte)kanal; Encoding.ASCII.GetBytes(Kanal).CopyTo(d, 2); klucz.CopyTo(d, 34);
		if (Zapytaj(d, 0)[0] != 0) throw new BladRadia("Radio nie przyjęło kanału SOKOL.");
		lock (gate) { z.U.Klucz = Convert.ToHexString(klucz).ToLowerInvariant(); Zapisz(); }
	}

	private static string Napis(byte[] b, int od, int ile) { int n = 0; while (n < ile && od + n < b.Length && b[od + n] != 0) n++; return Czysty(Encoding.UTF8.GetString(b, od, n)); }

	private static string Czysty(string s) => Regex.Replace(s, @"[\p{Cc}\p{Cf}]+", " ").Trim();

	private void Kontakty()
	{
		Nadaj(new byte[] { 4 }); byte[] f = Czekaj(6000, 2); if (f[0] != 2) return;
		while ((f = Czekaj(6000, 3, 4))[0] == 3) Kontakt_(f);
	}

	private void Kontakt_(byte[] f)
	{
		if (f.Length < 148) return;
		double la = BitConverter.ToInt32(f, 136) / 1e6, lo = BitConverter.ToInt32(f, 140) / 1e6; long t = BitConverter.ToUInt32(f, 144) * 1000L; bool jest = (la != 0 || lo != 0) && Math.Abs(la) <= 90 && Math.Abs(lo) <= 180;
		lock (gate) kontakty[Convert.ToHexString(f, 1, 32)] = new Kontakt { Nazwa = Napis(f, 100, 32), Lat = jest ? la : null, Lon = jest ? lo : null, T = t > 1700000000000L && t < Teraz + 60000 ? t : 0 };
	}

	private void Odbierz()
	{
		for (int i = 0; i < 500 && !przelacz && !koniec; i++)
		{
			byte[] f = Zapytaj(new byte[] { 10 }, 7, 8, 10, 16, 17, 27); if (f[0] is 10 or 1) return;
			int p = f[0] == 17 ? 4 : f[0] == 8 ? 1 : -1; // tylko wiadomości kanałowe; prywatne zostają sprawą aplikacji MeshCore
			if (p < 0 || f.Length < p + 7 || f[p] != kanal) continue;
			string t = Encoding.UTF8.GetString(f, p + 7, f.Length - p - 7).TrimEnd('\uFFFD'); int d = t.IndexOf(": ", StringComparison.Ordinal);
			string od = d > 0 ? Czysty(t.Substring(0, d)) : "?", tekst = Czysty(d > 0 ? t.Substring(d + 2) : t); if (tekst == "") continue;
			Przyjmij(od == "" ? "?" : od, tekst, BitConverter.ToUInt32(f, p + 3) * 1000L);
		}
	}

	private void Przyjmij(string od, string tekst, long czas)
	{
		long teraz = Teraz; bool sos = JestSos(tekst); var poz = Pozycja(tekst);
		// radio przechowuje wiadomości, gdy sztab jest wyłączony, dlatego liczy się czas nadania
		var w = new Wiad { Id = Guid.NewGuid().ToString("N").Substring(0, 12), Od = od, Tekst = tekst, T = czas > teraz - 86400000L && czas <= teraz ? czas : teraz, Sos = sos, Lat = poz?.la, Lon = poz?.lo };
		if (sos && poz == null) try { Kontakty(); } catch (BladRadia e) { log("Radio: brak listy kontaktów przy SOS: " + e.Message); }
		lock (gate)
		{
			if (poz == null && Znajdz(od) is { Lat: not null, T: > 0 } k) { w.Lat = k.Lat; w.Lon = k.Lon; w.PozT = k.T; }
			z.Wiadomosci.Add(w); Zapisz();
		}
		try { Odebrano?.Invoke(w); } catch (Exception e) { log("Radio: nie zapisano wiadomości w dzienniku: " + e.Message); }
	}

	public static bool JestSos(string t) => Regex.IsMatch(t ?? "", @"^\W*(SOS|S\.O\.S|RATUNKU|POMOCY|MAYDAY)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	public static (double la, double lo)? Pozycja(string t)
	{
		var m = Regex.Match(t ?? "", @"(?<![\d.,-])(-?\d{1,2}[.,]\d{3,9})(?:\s*[;/]\s*|\s*,\s+|\s+|,)(-?\d{1,3}[.,]\d{3,9})(?!\d)"); if (!m.Success) return null;
		double L(int i) => double.Parse(m.Groups[i].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture);
		return Math.Abs(L(1)) <= 90 && Math.Abs(L(2)) <= 180 ? (L(1), L(2)) : null;
	}

	/// <summary>Radio ucina tekst po 160 bajtach razem z nazwą, a polskie litery mają po 2 bajty.</summary>
	public static List<string> Podziel(string t, int max)
	{
		if (Encoding.UTF8.GetByteCount(t) <= max) return new List<string> { t };
		var l = new List<string>(); var b = new StringBuilder(); int n = 0; max -= 8; // miejsce na „(10/12) ”
		foreach (string slowo in t.Split(' '))
		{
			string s = slowo;
			while (true)
			{
				int ile = Encoding.UTF8.GetByteCount(s) + (b.Length > 0 ? 1 : 0);
				if (n + ile <= max) { if (b.Length > 0) b.Append(' '); b.Append(s); n += ile; break; }
				if (b.Length > 0) { l.Add(b.ToString()); b.Clear(); n = 0; continue; }
				int k = 0, bajty = 0; foreach (Rune r in s.EnumerateRunes()) { if (bajty + r.Utf8SequenceLength > max) break; bajty += r.Utf8SequenceLength; k += r.Utf16SequenceLength; }
				l.Add(s.Substring(0, k)); s = s.Substring(k);
			}
		}
		if (b.Length > 0) l.Add(b.ToString());
		return l.Select((x, i) => $"({i + 1}/{l.Count}) {x}").ToList();
	}

	private void Przeterminuj()
	{
		lock (gate) { bool zm = false; foreach (var w in z.Wiadomosci) if (w.Stan == "czeka" && Teraz - w.T > Przeterminowane) { w.Stan = "przepadlo"; zm = true; } if (zm) Zapisz(); }
	}

	private void Wysylaj()
	{
		Przeterminuj();
		while (!koniec && !przelacz && !nowyKlucz)
		{
			Wiad w; int max; lock (gate) { w = z.Wiadomosci.Find(x => x.Stan == "czeka"); max = MaxTekst - Encoding.UTF8.GetByteCount(nazwa) - 2; } if (w == null) return;
			foreach (string cz in Podziel(w.Tekst, Math.Max(60, max)))
			{
				byte[] t = Encoding.UTF8.GetBytes(cz), d = new byte[7 + t.Length]; d[0] = 3; d[2] = (byte)kanal;
				ostatniCzas = Math.Max(ostatniCzas + 1, (uint)(Teraz / 1000)); BitConverter.GetBytes(ostatniCzas).CopyTo(d, 3); t.CopyTo(d, 7); // ten sam czas i tekst sieć uznałaby za powtórkę
				int prob = 0; while (Zapytaj(d, 0, 6)[0] == 1) { if (++prob == 4) throw new BladRadia("Radio nie przyjmuje wiadomości."); Thread.Sleep(2000); }
				Thread.Sleep(1200); // nie zapychamy eteru
			}
			lock (gate) { w.Stan = "wyslano"; Zapisz(); }
		}
	}
}
