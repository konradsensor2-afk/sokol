using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GForce.Wspolne;

namespace GForce.Usluga;

public sealed class Nadania(Rdzen r, string publiczny)
{
	public sealed record Zgoda(string Nr, string Prosba, string Instalacja, string Sztab, string Imie, string Nazwisko, string Stopien, long Wydano, long? Wazne, bool Przedluza);

	private readonly Baza b = r.B;

	private static readonly JsonSerializerOptions J = new JsonSerializerOptions(JsonSerializerDefaults.Web);

	public string Instalacja
	{
		get
		{
			string text = b.Jeden("SELECT v FROM meta WHERE k='instalacja'")?.S("v");
			if (text == null)
			{
				text = Rdzen.Id();
				b.W("INSERT INTO meta(k,v) VALUES('instalacja',?)", text);
			}
			return text;
		}
	}

	private static string B64(byte[] x)
	{
		return Convert.ToBase64String(x).Replace('+', '-').Replace('/', '_')
			.TrimEnd('=');
	}

	private static byte[] Z64(string s)
	{
		s = s.Replace('-', '+').Replace('_', '/');
		return Convert.FromBase64String(s.PadRight((s.Length + 3) / 4 * 4, '='));
	}

	private static string Czysty(string s)
	{
		return string.Concat((s ?? "").Where((char c) =>
		{
			bool flag = char.IsAsciiLetterOrDigit(c);
			if (!flag)
			{
				bool flag2;
				switch (c)
				{
				case '-':
				case '.':
				case ':':
				case '_':
					flag2 = true;
					break;
				default:
					flag2 = false;
					break;
				}
				flag = flag2;
			}
			return flag;
		}));
	}

	public Podpis Otworz(string pem, string haslo)
	{
		r.Hamuj("super", 6, 600);
		Podpis podpis;
		try
		{
			podpis = Podpis.Zaszyfrowany(pem ?? "", haslo ?? "");
		}
		catch (Exception ex) when (((ex is CryptographicException || ex is ArgumentException || ex is FormatException) ? 1 : 0) != 0)
		{
			throw new Blad(403, "Zły plik klucza lub hasło do klucza.");
		}
		if (!CryptographicOperations.FixedTimeEquals(podpis.PublicznyBajty(), PublicznyBajty()))
		{
			podpis.Dispose();
			throw new Blad(403, "Ten klucz nie pasuje do tego programu.");
		}
		r.Zwolnij("super");
		return podpis;
	}

	private byte[] PublicznyBajty()
	{
		using Podpis podpis = Podpis.Publiczny(publiczny);
		return podpis.PublicznyBajty();
	}

	public void Zachowaj(string pem)
	{
		b.W("DELETE FROM meta WHERE k='kluczsuper'");
		b.W("INSERT INTO meta(k,v) VALUES('kluczsuper',?)", pem);
	}

	public object Popros(JsonElement e)
	{
		r.Hamuj("prosba", 30, 600);
		string text = e.T("dlasztabu", 40);
		string text2 = Rdzen.Id();
		object value;
		if (text != "")
		{
			Wiersz wiersz = b.Jeden("SELECT s.nazwa, k.imie, k.nazwisko, k.stopien FROM sztaby s JOIN konta k ON k.sztab=s.id AND k.rola='administrator' WHERE s.id=? ORDER BY k.utworzono LIMIT 1", text) ?? throw new Blad(404, "Nie ma takiego sztabu.");
			value = new
			{
				v = 1,
				id = text2,
				inst = Instalacja,
				komputer = Environment.MachineName,
				sztab = wiersz.S("nazwa"),
				imie = wiersz.S("imie"),
				nazwisko = wiersz.S("nazwisko"),
				stopien = wiersz.S("stopien"),
				przedluza = true,
				czas = Rdzen.Teraz
			};
		}
		else
		{
			value = new
			{
				v = 1,
				id = text2,
				inst = Instalacja,
				komputer = Environment.MachineName,
				sztab = e.T("nazwa", 60, wymagane: true, "nazwa sztabu"),
				imie = e.T("imie", 40, wymagane: true, "imię"),
				nazwisko = e.T("nazwisko", 60, wymagane: true, "nazwisko"),
				stopien = e.T("stopien", 40),
				przedluza = false,
				czas = Rdzen.Teraz
			};
		}
		byte[] array = JsonSerializer.SerializeToUtf8Bytes(value, J);
		b.W("DELETE FROM prosby WHERE uzyto IS NULL AND czas<?", Rdzen.Teraz - 5184000000L);
		b.W("INSERT INTO prosby(id,sztab,dane,czas) VALUES(?,?,?,?)", text2, (text == "") ? null : text, Encoding.UTF8.GetString(array), Rdzen.Teraz);
		return new
		{
			kod = "PROSBA:" + B64(array) + "." + B64(SHA256.HashData(array)).Substring(0, 6)
		};
	}

	private static JsonElement Czytaj(string kod)
	{
		try
		{
			string text = Czysty(kod);
			if (!text.StartsWith("PROSBA:"))
			{
				throw new FormatException();
			}
			string text2 = text;
			string[] array = text2.Substring(7, text2.Length - 7).Split('.');
			byte[] array2 = Z64(array[0]);
			if (array.Length != 2 || B64(SHA256.HashData(array2)).Substring(0, 6) != array[1])
			{
				throw new FormatException();
			}
			return JsonDocument.Parse((ReadOnlyMemory<byte>)array2, default(JsonDocumentOptions)).RootElement;
		}
		catch (Exception ex) when (((ex is FormatException || ex is JsonException) ? 1 : 0) != 0)
		{
			throw new Blad(400, "Ten kod prośby jest niepełny lub uszkodzony. Skopiuj go w całości.");
		}
	}

	private static void Super(Kto k)
	{
		if (!k.Super)
		{
			throw new Blad(403, "Uprawnienia sztabom nadaje administrator główny.");
		}
	}

	public object Podglad(Kto kto, JsonElement e)
	{
		Super(kto);
		return Czytaj(e.Tajne("prosba"));
	}

	public static long? Do(JsonElement e)
	{
		double? num = e.L("dni");
		if (num.HasValue)
		{
			double valueOrDefault = num.GetValueOrDefault();
			if (valueOrDefault >= 1.0 && valueOrDefault <= 3660.0)
			{
				return Rdzen.Teraz + (long)valueOrDefault * 86400000;
			}
		}
		return null;
	}

	public object Nadaj(Kto kto, JsonElement e)
	{
		Super(kto);
		JsonElement p = Czytaj(e.Tajne("prosba"));
		string pem = b.Jeden("SELECT v FROM meta WHERE k='kluczsuper'")?.S("v") ?? throw new Blad(409, "Na tym komputerze nie ma klucza administratora głównego.");
		using Podpis podpis = Otworz(pem, e.Tajne("haslosuper"));
		string nr = "Z-" + RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 6);
		string nr2 = nr;
		string prosba = p.T("id", 40, wymagane: true);
		string instalacja = p.T("inst", 40, wymagane: true);
		string text = e.T("nazwa", 60);
		Zgoda z = new Zgoda(nr2, prosba, instalacja, (text != null && text.Length > 0) ? text : p.T("sztab", 60, wymagane: true), p.T("imie", 40, wymagane: true), p.T("nazwisko", 60, wymagane: true), p.T("stopien", 40), Rdzen.Teraz, Do(e), p.Tak("przedluza"));
		byte[] array = JsonSerializer.SerializeToUtf8Bytes(z, J);
		string kod = "ZGODA:" + B64(array) + "." + B64(podpis.Podpisz(array));
		b.Tx(() =>
		{
			b.W("INSERT INTO nadania(nr,prosba,osoba,sztab,komputer,instalacja,wydano,wazne,autor) VALUES(?,?,?,?,?,?,?,?,?)", nr, z.Prosba, $"{z.Stopien} {z.Imie} {z.Nazwisko}".Trim(), z.Sztab, p.T("komputer", 60), z.Instalacja, z.Wydano, z.Wazne, kto.Nazwa);
			r.Hist(kto.Sztab, kto, z.Przedluza ? "przedłużenie uprawnień sztabu" : "nadanie uprawnień sztabu", null, $"{z.Stopien} {z.Imie} {z.Nazwisko}".Trim(), "wydano zgodę", $"{nr}, {z.Sztab}, komputer {p.T("komputer", 60)}, {((!z.Wazne.HasValue) ? "bezterminowo" : ("do " + DateTimeOffset.FromUnixTimeMilliseconds(z.Wazne.Value).ToLocalTime().ToString("dd.MM.yyyy")))}");
			return 0;
		});
		r.Zmiana(kto.Sztab);
		return new { kod, nr };
	}

	public Zgoda Sprawdz(string kod)
	{
		r.Hamuj("zgoda", 30, 600);
		byte[] array2;
		byte[] podpis;
		try
		{
			string text = Czysty(kod);
			if (!text.StartsWith("ZGODA:"))
			{
				throw new FormatException();
			}
			string text2 = text;
			string[] array = text2.Substring(6, text2.Length - 6).Split('.');
			array2 = Z64(array[0]);
			podpis = Z64(array[1]);
		}
		catch (Exception ex) when (((ex is FormatException || ex is IndexOutOfRangeException) ? 1 : 0) != 0)
		{
			throw new Blad(400, "Ten kod zgody jest niepełny lub uszkodzony. Skopiuj go w całości.");
		}
		using Podpis podpis2 = Podpis.Publiczny(publiczny);
		if (!podpis2.Sprawdz(array2, podpis))
		{
			throw new Blad(403, "Tej zgody nie wydał administrator główny.");
		}
		Zgoda zgoda = JsonSerializer.Deserialize<Zgoda>(array2, J);
		if (zgoda.Instalacja != Instalacja)
		{
			throw new Blad(403, "Ta zgoda została wydana dla innego komputera.");
		}
		if ((b.Jeden("SELECT * FROM prosby WHERE id=?", zgoda.Prosba) ?? throw new Blad(404, "Ta zgoda nie pasuje do żadnej prośby z tego komputera."))["uzyto"] != null)
		{
			throw new Blad(409, "Ta zgoda została już wykorzystana.");
		}
		long? wazne = zgoda.Wazne;
		if (wazne.HasValue && wazne.GetValueOrDefault() < Rdzen.Teraz)
		{
			throw new Blad(410, "Ta zgoda już wygasła.");
		}
		return zgoda;
	}

	public object Pokaz(JsonElement e)
	{
		Zgoda zgoda = Sprawdz(e.Tajne("kod"));
		return new { zgoda.Nr, zgoda.Sztab, zgoda.Imie, zgoda.Nazwisko, zgoda.Stopien, zgoda.Wazne, zgoda.Przedluza };
	}

	public void Zuzyj(Zgoda z)
	{
		if (b.W("UPDATE prosby SET uzyto=? WHERE id=? AND uzyto IS NULL", Rdzen.Teraz, z.Prosba) != 1)
		{
			throw new Blad(409, "Ta zgoda została już wykorzystana.");
		}
	}

	public object Przedluz(JsonElement e)
	{
		Zgoda z = Sprawdz(e.Tajne("kod"));
		if (!z.Przedluza)
		{
			throw new Blad(400, "To jest zgoda na nowy sztab, nie przedłużenie.");
		}
		return b.Tx(() =>
		{
			string text = b.Jeden("SELECT sztab FROM prosby WHERE id=?", z.Prosba).S("sztab");
			Zuzyj(z);
			b.W("UPDATE sztaby SET wazne=?, zgoda=? WHERE id=?", z.Wazne, z.Nr, text);
			r.Hist(text, null, "przedłużenie uprawnień sztabu", null, z.Sztab, "wykonano", "zgoda " + z.Nr);
			r.Zmiana(text);
			return new
			{
				ok = true
			};
		});
	}
}
