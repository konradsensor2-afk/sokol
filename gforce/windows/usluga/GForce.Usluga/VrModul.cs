using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using GForce.Wspolne;

namespace GForce.Usluga;

/// <summary>
/// Opcjonalny moduł VR (plik .sgm, podpisany ZIP). Nie ma w nim programów dla Windows, więc ten sam pasuje do Windows 32- i 64-bitowego.
/// Kolejność: podpis, zgodność, miejsce, suma każdego pliku, próba, dopiero potem przełączenie. Do przełączenia działa stary moduł.
/// </summary>
public sealed class VrModul
{
	public const string Kod = "sokol-gforce-vr";

	public const int Protokol = 1;

	private const long Najwiecej = 80_000_000;

	public sealed record PlikM(string nazwa, string sha256, long bajty);

	public sealed record ApkM(int kod, string nazwa, string plik, string podpis);

	public sealed record Opis(string kod, string wersja, string host_od, string host_do, int protokol, string kanal, string[] architektury, string zmiany, ApkM apk, PlikM[] pliki);

	private sealed record Wybor(string aktywny, string poprzedni, bool wylaczony);

	private readonly string kat;

	private readonly string klucz;

	private readonly object brama = new object();

	private Wybor wyb;

	private Opis akt;

	public VrModul(string dane)
	{
		kat = Path.Combine(dane, "moduly", "vr");
		using Stream s = typeof(VrModul).Assembly.GetManifestResourceStream("modul.pub");
		klucz = s == null ? null : new StreamReader(s).ReadToEnd();
		Directory.CreateDirectory(kat);
		// resztki po przerwanej instalacji
		foreach (string x in Directory.GetDirectories(kat, "nowy-*")) Kasuj(x);
		try { wyb = JsonSerializer.Deserialize<Wybor>(File.ReadAllText(Path.Combine(kat, "wybor.json"))); }
		catch (Exception x) when (x is IOException or JsonException or UnauthorizedAccessException) { }
		wyb ??= new Wybor(null, null, false);
		akt = Wczytaj(wyb.aktywny);
		if (akt == null && wyb.aktywny != null) { Log.Pisz("Moduł VR jest uszkodzony, został wyłączony."); }
	}

	public bool Dziala { get { lock (brama) return akt != null && !wyb.wylaczony; } }

	public object Stan()
	{
		lock (brama) return new { jest = akt != null, wylaczony = wyb.wylaczony, wersja = akt?.wersja, kanal = akt?.kanal, poprzednia = wyb.poprzedni, zmiany = akt?.zmiany, apk = akt?.apk, bajty = akt?.pliki.Sum(p => p.bajty) ?? 0, host = Serwer.Wersja, protokol = Protokol };
	}

	/// <summary>Sprawdza paczkę, ale nic nie zapisuje. Program pokazuje wynik przed pytaniem o zgodę.</summary>
	public object Sprawdz(byte[] zip)
	{
		(Opis o, _, _) = Otworz(zip);
		return new { o.wersja, o.kanal, o.zmiany, o.apk, bajty = o.pliki.Sum(p => p.bajty), wolne = Wolne(), wymagania = $"Sokół G-Force {o.host_od}–{o.host_do}, Windows 10 lub 11 ({string.Join(", ", o.architektury)}). Telefon z Androidem 8 lub nowszym." };
	}

	public object Instaluj(byte[] zip)
	{
		lock (brama)
		{
			(Opis o, Dictionary<string, byte[]> pliki, byte[] podpis) = Otworz(zip);
			long potrzeba = o.pliki.Sum(p => p.bajty) * 2 + 5_000_000;
			if (Wolne() < potrzeba) throw new Blad(507, $"Za mało miejsca na dysku. Potrzeba {potrzeba / 1_000_000} MB. Nic nie zmieniono.");
			string tmp = Path.Combine(kat, "nowy-" + Rdzen.Id()), cel = Path.Combine(kat, o.wersja);
			try
			{
				Directory.CreateDirectory(tmp);
				foreach (var (n, d) in pliki) File.WriteAllBytes(Path.Combine(tmp, n), d);
				File.WriteAllBytes(Path.Combine(tmp, "modul.json.podpis"), podpis);
				if (Wczytaj(Path.GetFileName(tmp)) == null) throw new Blad(500, "Próba modułu się nie udała. Działa poprzednia wersja.");
				string stary = null;
				if (Directory.Exists(cel)) { stary = Path.Combine(kat, "nowy-" + Rdzen.Id()); Directory.Move(cel, stary); }
				try { Directory.Move(tmp, cel); }
				catch when (stary != null) { Directory.Move(stary, cel); throw; }
				if (stary != null) Kasuj(stary);
				Wybor przed = wyb;
				Zapisz(new Wybor(o.wersja, wyb.aktywny != o.wersja ? wyb.aktywny : wyb.poprzedni, false));
				akt = Wczytaj(o.wersja);
				if (akt == null) { Zapisz(przed); akt = Wczytaj(przed.aktywny); throw new Blad(500, "Próba modułu się nie udała. Działa poprzednia wersja."); }
				foreach (string x in Directory.GetDirectories(kat)) if (Path.GetFileName(x) != wyb.aktywny && Path.GetFileName(x) != wyb.poprzedni) Kasuj(x);
				return Stan();
			}
			catch (Exception x) when (x is IOException or UnauthorizedAccessException)
			{
				Log.Pisz("BŁĄD instalacji modułu VR: " + x.Message);
				throw new Blad(500, "Nie udało się zapisać modułu. Działa poprzednia wersja.");
			}
			finally { Kasuj(tmp); }
		}
	}

	public object Rob(string co)
	{
		lock (brama)
		{
			switch (co)
			{
			case "wylacz": Zapisz(wyb with { wylaczony = true }); break;
			case "wlacz": Zapisz(wyb with { wylaczony = false }); break;
			case "cofnij":
				if (Wczytaj(wyb.poprzedni) == null) throw new Blad(409, "Nie ma poprzedniej wersji modułu.");
				Zapisz(new Wybor(wyb.poprzedni, wyb.aktywny, false));
				break;
			case "usun":
				Zapisz(new Wybor(null, null, false));
				foreach (string x in Directory.GetDirectories(kat)) Kasuj(x);
				break;
			default: throw new Blad(404, "Nieznana czynność.");
			}
			akt = Wczytaj(wyb.aktywny);
			return Stan();
		}
	}

	public byte[] Apk()
	{
		lock (brama) return akt?.apk == null ? throw new Blad(404, "Moduł nie zawiera aplikacji na telefon.") : File.ReadAllBytes(Path.Combine(kat, wyb.aktywny, akt.apk.plik));
	}

	/// <summary>Aplikacja z modułu do wydania telefonom. Tylko z tym samym podpisem, co aplikacja z programu: innej Android i tak by nie przyjął.</summary>
	public (string plik, Aplikacja.Dane opis)? ApkDlaTelefonow()
	{
		lock (brama)
		{
			if (akt?.apk == null || wyb.wylaczony || akt.apk.podpis != Aplikacja.PodpisWydania) return null;
			PlikM p = akt.pliki.First(x => x.nazwa == akt.apk.plik);
			return (Path.Combine(kat, wyb.aktywny, p.nazwa), new Aplikacja.Dane(akt.apk.kod, akt.apk.nazwa, p.sha256, p.bajty));
		}
	}

	private long Wolne() => new DriveInfo(Path.GetPathRoot(Path.GetFullPath(kat))).AvailableFreeSpace;

	private void Zapisz(Wybor w)
	{
		string p = Path.Combine(kat, "wybor.json");
		File.WriteAllText(p + ".tmp", JsonSerializer.Serialize(w));
		File.Move(p + ".tmp", p, overwrite: true);
		wyb = w;
	}

	private static void Kasuj(string x)
	{
		try { if (Directory.Exists(x)) Directory.Delete(x, recursive: true); }
		catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
	}

	/// <summary>Moduł z dysku. Podpis i sumy sprawdzane przy każdym starcie.</summary>
	private Opis Wczytaj(string folder)
	{
		if (folder == null) return null;
		try
		{
			string k = Path.Combine(kat, folder);
			byte[] m = File.ReadAllBytes(Path.Combine(k, "modul.json"));
			Opis o = Zgodny(m, File.ReadAllBytes(Path.Combine(k, "modul.json.podpis")));
			foreach (PlikM p in o.pliki) Suma(p, File.ReadAllBytes(Path.Combine(k, p.nazwa)));
			return o;
		}
		catch (Exception x) when (x is IOException or UnauthorizedAccessException or Blad) { return null; }
	}

	private Opis Zgodny(byte[] manifest, byte[] podpis)
	{
		if (klucz == null) throw new Blad(409, "Ta wersja programu nie ma klucza wydawcy modułów.");
		bool ok;
		try { using Podpis p = Podpis.Publiczny(klucz); ok = podpis.Length == 64 && p.Sprawdz(manifest, podpis); }
		catch (CryptographicException) { ok = false; }
		if (!ok) throw new Blad(403, "Zły podpis modułu. Plik jest uszkodzony albo nie pochodzi od CCTVG. Nic nie zmieniono.");
		Opis o;
		try { o = JsonSerializer.Deserialize<Opis>(manifest); } catch (JsonException) { throw new Blad(400, "Opis modułu jest uszkodzony."); }
		if (o?.kod != Kod || o.pliki == null || o.pliki.Any(p => !Nazwa(p.nazwa)) || !Version.TryParse(o.wersja, out _) || o.wersja.Length > 20) throw new Blad(400, "To nie jest moduł VR.");
		if (o.protokol != Protokol) throw new Blad(409, "Moduł wymaga innej wersji programu (protokół " + o.protokol + ").");
		Version h = Version.Parse(Serwer.Wersja);
		if (h < Version.Parse(o.host_od) || h > Version.Parse(o.host_do)) throw new Blad(409, $"Moduł {o.wersja} wymaga programu {o.host_od}–{o.host_do}, a tu jest {Serwer.Wersja}.");
		if (OperatingSystem.IsWindows() && !o.architektury.Contains(Environment.Is64BitOperatingSystem ? "x64" : "x86")) throw new Blad(409, "Moduł nie obsługuje tego rodzaju Windows.");
		if (o.apk != null && !o.pliki.Any(p => p.nazwa == o.apk.plik)) throw new Blad(400, "Moduł jest niekompletny.");
		return o;
	}

	private static bool Nazwa(string n) => n is { Length: > 0 and < 80 } && n[0] != '.' && n.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_') && n is not "modul.json" and not "modul.json.podpis";

	private static void Suma(PlikM p, byte[] d)
	{
		if (d.Length != p.bajty || Convert.ToHexStringLower(SHA256.HashData(d)) != p.sha256) throw new Blad(400, "Plik modułu jest uszkodzony (" + p.nazwa + "). Pobierz go jeszcze raz. Nic nie zmieniono.");
	}

	private (Opis, Dictionary<string, byte[]>, byte[]) Otworz(byte[] zip)
	{
		var w = new Dictionary<string, byte[]>();
		try
		{
			using ZipArchive z = new ZipArchive(new MemoryStream(zip));
			if (z.Entries.Count > 40) throw new Blad(400, "To nie jest moduł VR.");
			long razem = 0;
			foreach (ZipArchiveEntry e in z.Entries)
			{
				using Stream s = e.Open();
				using MemoryStream m = new MemoryStream();
				byte[] buf = new byte[81920];
				for (int n; (n = s.Read(buf)) > 0;) { if ((razem += n) > Najwiecej) throw new Blad(413, "Moduł jest za duży."); m.Write(buf, 0, n); }
				w[e.FullName] = m.ToArray();
			}
		}
		catch (InvalidDataException) { throw new Blad(400, "Plik modułu jest niepełny. Pobierz go jeszcze raz. Nic nie zmieniono."); }
		if (!w.TryGetValue("modul.json", out byte[] man) || !w.Remove("modul.json.podpis", out byte[] pod)) throw new Blad(400, "To nie jest moduł VR.");
		Opis o = Zgodny(man, pod);
		if (w.Count != o.pliki.Length + 1) throw new Blad(400, "Moduł ma pliki spoza opisu. Nic nie zmieniono.");
		foreach (PlikM p in o.pliki) Suma(p, w.TryGetValue(p.nazwa, out byte[] d) ? d : Array.Empty<byte>());
		return (o, w, pod);
	}
}
