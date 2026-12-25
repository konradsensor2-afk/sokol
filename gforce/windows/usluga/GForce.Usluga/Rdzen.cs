using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using GForce.Wspolne;

namespace GForce.Usluga;

public sealed class Rdzen(Baza b, string dane)
{
	private const int Powtorzen = 210000;

	private static readonly string Pusty = Haszuj("nie-ma-takiego-konta");

	private static readonly HashSet<string> Latwe = new HashSet<string>
	{
		"haslo", "hasło", "password", "qwerty", "qwertyuiop", "zaq12wsx", "sokol", "sokół", "gforce", "sokolgforce",
		"sokółgforce", "stalowawola", "polska", "admin", "administrator", "dowodca", "dowódca", "sztab", "szefsztabu"
	};

	private const string Alfabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

	public static long CzasGodziny = 3600000L;

	private readonly Dictionary<string, (long od, int n)> proby = new Dictionary<string, (long, int)>();

	private readonly Dictionary<string, long> zmiany = new Dictionary<string, long>();

	private long licznik = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000;

	public const long SesjaMs = 43200000L;

	private TaskCompletionSource sygnal = Nowy();

	public Baza B => b;

	public string Dane => dane;

	public static long Teraz => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

	public string PlikKlucza => Path.Combine(dane, "klucze", "obsluga.klucz");

	public Task Sygnal => Volatile.Read(in sygnal).Task;

	public static string Id()
	{
		return Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8));
	}

	public static string Token()
	{
		return Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).Replace('+', '-').Replace('/', '_')
			.TrimEnd('=');
	}

	public static string Skrot(string s)
	{
		return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
	}

	public static string Norma(string s)
	{
		return s.Normalize(NormalizationForm.FormKC).Trim().ToLowerInvariant();
	}

	public static string Haszuj(string h)
	{
		byte[] bytes = RandomNumberGenerator.GetBytes(16);
		return $"pbkdf2-sha512${210000}${Convert.ToBase64String(bytes)}${Convert.ToBase64String(Pbkdf2.Licz(h, bytes, 210000, sha512: true, 32))}";
	}

	public static bool Zgodne(string skrot, string h)
	{
		string[] array = (skrot ?? Pusty).Split('$');
		if (array.Length != 4 || array[0] != "pbkdf2-sha512")
		{
			return false;
		}
		byte[] array2 = Convert.FromBase64String(array[3]);
		if (CryptographicOperations.FixedTimeEquals(array2, Pbkdf2.Licz(h ?? "", Convert.FromBase64String(array[2]), int.Parse(array[1]), sha512: true, array2.Length)))
		{
			return skrot != null;
		}
		return false;
	}

	public static void SprawdzHaslo(string h, string h2)
	{
		if (h == null || h.Length < 8)
		{
			throw new Blad(400, "Hasło musi mieć co najmniej 8 znaków.");
		}
		if (h.Length > 128)
		{
			throw new Blad(400, "Hasło jest za długie.");
		}
		if (h != h2)
		{
			throw new Blad(400, "Hasła nie są takie same.");
		}
		string text = h.ToLowerInvariant();
		if (text.Distinct().Count() < 5 || text.All(char.IsDigit) || Latwe.Contains(text) || Latwe.Contains(Regex.Replace(text, "[^a-ząćęłńóśźż]", "")))
		{
			throw new Blad(400, "To hasło łatwo zgadnąć. Wymyśl inne, na przykład słowo z cyframi.");
		}
	}

	public string NowyKod(string konto, string rodzaj, int godziny)
	{
		string text = RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 10);
		string text2 = text.Substring(0, 5);
		string text3 = text;
		text = text2 + "-" + text3.Substring(5, text3.Length - 5);
		b.W("DELETE FROM kody WHERE konto=? AND uzyto IS NULL", konto);
		b.W("INSERT INTO kody(id,konto,skrot,rodzaj,wygasa) VALUES(?,?,?,?,?)", Id(), konto, Skrot(CzystyKod(text)), rodzaj, Teraz + godziny * CzasGodziny);
		return text;
	}

	public static string CzystyKod(string k)
	{
		return Regex.Replace((k ?? "").ToUpperInvariant(), "[^A-Z0-9]", "");
	}

	public void Hamuj(string klucz, int max, int sekundy)
	{
		lock (proby)
		{
			if (proby.Count > 5000)
			{
				foreach (string item in proby.Where((KeyValuePair<string, (long od, int n)> x) =>
				{
					long teraz2 = Teraz;
					KeyValuePair<string, (long, int)> keyValuePair = x;
					return teraz2 - keyValuePair.Value.Item1 > 900000;
				}).Select((KeyValuePair<string, (long od, int n)> x) =>
				{
					KeyValuePair<string, (long, int)> keyValuePair = x;
					return keyValuePair.Key;
				}).ToList())
				{
					proby.Remove(item);
				}
			}
			var (num, num2) = proby.GetValueOrDefault(klucz);
			if (Teraz - num > (long)sekundy * 1000L)
			{
				long teraz = Teraz;
				num2 = 0;
				num = teraz;
			}
			if (num2 >= max)
			{
				throw new Blad(429, $"Za dużo prób. Poczekaj {Math.Max(1L, ((long)sekundy * 1000L - (Teraz - num)) / 60000 + 1)} min.");
			}
			proby[klucz] = (num, num2 + 1);
		}
	}

	public void Zwolnij(string klucz)
	{
		lock (proby)
		{
			proby.Remove(klucz);
		}
	}

	public void Hist(string sztab, Kto kto, string dzialanie, string konto, string nazwa, string wynik, string opis = "")
	{
		b.W("INSERT INTO historia(czas,sztab,autor,autorid,dzialanie,konto,kontonazwa,wynik,opis) VALUES(?,?,?,?,?,?,?,?,?)", Teraz, sztab, kto?.Nazwa ?? "bez logowania", kto?.Id, dzialanie, konto, nazwa, wynik, opis);
	}

	public void Dz(string op, string rodzaj, string tekst, string autor, double? lat = null, double? lon = null)
	{
		b.W("INSERT INTO dziennik(operacja,czas,rodzaj,tekst,autor,lat,lon) VALUES(?,?,?,?,?,?,?)", op, Teraz, rodzaj, tekst, autor, lat, lon);
	}

	public void Zmiana(string sztab)
	{
		lock (zmiany)
		{
			zmiany[sztab] = ++licznik;
		}
		Interlocked.Exchange(ref sygnal, Nowy()).TrySetResult();
	}

	private static TaskCompletionSource Nowy()
	{
		return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
	}

	public async Task<long> CzekajNaZmiane(string sztab, long od, int ms, CancellationToken k)
	{
		using CancellationTokenSource kon = CancellationTokenSource.CreateLinkedTokenSource(k);
		Task czas = Task.Delay(ms, kon.Token);
		long num;
		while (true)
		{
			Task task = Sygnal;
			num = Wersja(sztab);
			if (num != od || czas.IsCompleted)
			{
				break;
			}
			await Task.WhenAny(task, czas);
		}
		kon.Cancel();
		return num;
	}

	public void ZmianaWszystkich()
	{
		lock (zmiany)
		{
			zmiany.Clear();
		}
		Interlocked.Exchange(ref sygnal, Nowy()).TrySetResult();
	}

	public long Wersja(string sztab)
	{
		lock (zmiany)
		{
			if (!zmiany.TryGetValue(sztab, out var value))
			{
				return zmiany[sztab] = ++licznik;
			}
			return value;
		}
	}

	public string NowaSesja(string konto, string urzadzenie, string nazwa, string rodzaj)
	{
		Wiersz wiersz = b.Jeden("SELECT * FROM urzadzenia WHERE id=? AND konto=?", urzadzenie, konto);
		if (wiersz != null && wiersz["odlaczono"] != null)
		{
			throw new Blad(403, "Sztab odłączył to urządzenie. Skontaktuj się ze sztabem.", new
			{
				stan = "odłączone"
			});
		}
		if (wiersz == null)
		{
			b.W("INSERT INTO urzadzenia(id,konto,nazwa,rodzaj,pierwszy,ostatnio) VALUES(?,?,?,?,?,?)", urzadzenie, konto, nazwa, rodzaj, Teraz, Teraz);
		}
		else
		{
			b.W("UPDATE urzadzenia SET nazwa=?, ostatnio=? WHERE id=? AND konto=?", nazwa, Teraz, urzadzenie, konto);
		}
		string text = Token();
		b.W("DELETE FROM sesje WHERE wygasa<?", Teraz);
		b.W("INSERT INTO sesje(skrot,id,konto,urzadzenie,rodzaj,utworzono,ostatnio,wygasa) VALUES(?,?,?,?,?,?,?,?)", Skrot(text), Id(), konto, urzadzenie, rodzaj, Teraz, Teraz, Teraz + 43200000);
		return text;
	}

	public Kto Sesja(string token)
	{
		if (string.IsNullOrEmpty(token))
		{
			throw new Blad(401, "Zaloguj się.");
		}
		Wiersz wiersz = b.Jeden("SELECT s.skrot, s.urzadzenie, s.ostatnio, k.* FROM sesje s JOIN konta k ON k.id=s.konto WHERE s.skrot=? AND s.wygasa>?", Skrot(token), Teraz);
		if (wiersz == null || wiersz.S("stan") != "aktywne")
		{
			throw new Blad(401, "Sesja wygasła lub dostęp został odebrany. Zaloguj się ponownie.");
		}
		SprawdzWaznosc(wiersz.S("sztab"));
		if (Teraz - wiersz.N("ostatnio") > 20000)
		{
			b.W("UPDATE sesje SET ostatnio=? WHERE skrot=?", Teraz, wiersz.S("skrot"));
			b.W("UPDATE urzadzenia SET ostatnio=? WHERE id=? AND konto=?", Teraz, wiersz.S("urzadzenie"), wiersz.S("id"));
		}
		return new Kto(wiersz.S("id"), wiersz.S("sztab"), wiersz.S("rola"), Nazwa(wiersz), wiersz.S("skrot"), wiersz.S("urzadzenie"), wiersz.S("jednostka"), wiersz.N("super") == 1);
	}

	public Kto Jako(Wiersz w)
	{
		SprawdzWaznosc(w.S("sztab"));
		return new Kto(w.S("id"), w.S("sztab"), w.S("rola"), Nazwa(w), "", "serwer", w.S("jednostka"), w.N("super") == 1);
	}

	public void SprawdzWaznosc(string sztab)
	{
		Wiersz wiersz = b.Jeden("SELECT wazne FROM sztaby WHERE id=?", sztab);
		if (wiersz != null && wiersz["wazne"] is long num && num < Teraz)
		{
			throw new Blad(403, (num <= 1) ? "Administrator główny wstrzymał uprawnienia tego sztabu." : $"Uprawnienia sztabu wygasły {DateTimeOffset.FromUnixTimeMilliseconds(num).ToLocalTime():dd.MM.yyyy}. Poproś administratora głównego o przedłużenie.", new
			{
				stan = "wygasło",
				sztab = sztab
			});
		}
	}

	public static string Nazwa(Wiersz k)
	{
		return $"{k.S("stopien")} {k.S("imie")} {k.S("nazwisko")}".Trim();
	}

	public void NowyKlucz()
	{
		File.WriteAllText(PlikKlucza, Token());
	}

	public void SprawdzKlucz(string k)
	{
		Hamuj("klucz", 10, 600);
		string text = (File.Exists(PlikKlucza) ? File.ReadAllText(PlikKlucza).Trim() : "");
		if (text.Length < 20 || k == null || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(text), Encoding.UTF8.GetBytes(k)))
		{
			throw new Blad(403, "Brak uprawnień administratora Windows.");
		}
		Zwolnij("klucz");
	}
}
