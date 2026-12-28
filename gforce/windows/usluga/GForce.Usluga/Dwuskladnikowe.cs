using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GForce.Usluga;

/// <summary>Drugi składnik logowania na komputerze: kod z aplikacji (TOTP, RFC 6238) albo jednorazowy kod zapasowy.
/// Telefonów nie dotyczy: każdy nowy telefon i tak dopuszcza ręcznie człowiek ze sztabu.</summary>
public sealed class Dwuskladnikowe(Rdzen r)
{
	private const string B32 = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

	private const int IleZapasowych = 8;

	private readonly Baza b = r.B;

	public static string Base32(byte[] d)
	{
		StringBuilder s = new StringBuilder();
		int bufor = 0, bity = 0;
		foreach (byte x in d)
		{
			bufor = (bufor << 8) | x;
			bity += 8;
			while (bity >= 5)
			{
				bity -= 5;
				s.Append(B32[(bufor >> bity) & 31]);
			}
			bufor &= (1 << bity) - 1;
		}
		if (bity > 0) s.Append(B32[(bufor << (5 - bity)) & 31]);
		return s.ToString();
	}

	public static byte[] ZBase32(string t)
	{
		byte[] w = new byte[t.Length * 5 / 8];
		int bufor = 0, bity = 0, n = 0;
		foreach (char c in t)
		{
			int v = B32.IndexOf(c);
			if (v < 0) throw new FormatException("Zły sekret.");
			bufor = (bufor << 5) | v;
			bity += 5;
			if (bity >= 8)
			{
				bity -= 8;
				w[n++] = (byte)(bufor >> bity);
			}
			bufor &= (1 << bity) - 1;
		}
		return w;
	}

	public static string Kod(byte[] sekret, long krok)
	{
		byte[] m = BitConverter.GetBytes(krok);
		if (BitConverter.IsLittleEndian) Array.Reverse(m);
		byte[] h = HMACSHA1.HashData(sekret, m);
		int o = h[^1] & 15;
		int v = ((h[o] & 127) << 24) | (h[o + 1] << 16) | (h[o + 2] << 8) | h[o + 3];
		return (v % 1000000).ToString("D6");
	}

	public bool Wlaczone(string konto)
	{
		return b.Jeden("SELECT 1 x FROM dwa WHERE konto=? AND wlaczono IS NOT NULL", konto) != null;
	}

	/// <summary>Krok czasu, z którego pochodzi kod, albo -1. Dopuszcza zegar inny o 30 s i nigdy nie przyjmuje kodu już użytego.</summary>
	private static long Krok(Wiersz d, string kod)
	{
		if (kod.Length != 6) return -1;
		byte[] s = ZBase32(d.S("sekret"));
		long teraz = Rdzen.Teraz / 30000, znaleziony = -1;
		for (long k = teraz - 1; k <= teraz + 1; k++)
		{
			if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Kod(s, k)), Encoding.UTF8.GetBytes(kod)) && k > d.N("krok")) znaleziony = k;
		}
		return znaleziony;
	}

	/// <summary>Wołane po poprawnym haśle. Gdy konto nie ma drugiego składnika, nic nie robi.</summary>
	public void Sprawdz(Wiersz konto, string kod)
	{
		string id = konto.S("id");
		if (!Wlaczone(id)) return;
		if (string.IsNullOrWhiteSpace(kod))
		{
			throw new Blad(401, "Podaj kod z aplikacji w telefonie albo kod zapasowy.", new { stan = "kod2" });
		}
		Zuzyj(id, konto.S("sztab"), Rdzen.Nazwa(konto), kod);
	}

	private void Zuzyj(string id, string sztab, string nazwa, string kod)
	{
		r.Hamuj("kod2:" + id, 5, 300);
		string c = Rdzen.CzystyKod(kod);
		bool zapasowy = false;
		bool ok = b.Tx(() =>
		{
			Wiersz d = b.Jeden("SELECT * FROM dwa WHERE konto=?", id);
			long k = Krok(d, c);
			if (k >= 0) return b.W("UPDATE dwa SET krok=? WHERE konto=? AND krok<?", k, id, k) == 1;
			zapasowy = c.Length == 10 && b.W("UPDATE dwakody SET uzyto=? WHERE konto=? AND skrot=? AND uzyto IS NULL", Rdzen.Teraz, id, Rdzen.Skrot(c)) == 1;
			return zapasowy;
		});
		if (!ok)
		{
			r.Hist(sztab, null, "logowanie", id, nazwa, "błędny drugi kod");
			throw new Blad(401, "Zły albo już użyty kod. Poczekaj na następny i sprawdź, czy telefon ma dobrą godzinę.", new { stan = "kod2" });
		}
		r.Zwolnij("kod2:" + id);
		if (zapasowy)
		{
			r.Hist(sztab, null, "kod zapasowy", id, nazwa, "użyto", $"zostało: {Zostalo(id)}");
		}
	}

	private long Zostalo(string id)
	{
		return b.Jeden("SELECT count(*) n FROM dwakody WHERE konto=? AND uzyto IS NULL", id).N("n");
	}

	public object Stan(Kto k)
	{
		bool w = Wlaczone(k.Id);
		return new { wlaczone = w, zapasowych = w ? Zostalo(k.Id) : 0 };
	}

	public object Rob(Kto k, string co, JsonElement e)
	{
		return co switch
		{
			"start" => Start(k, e),
			"wlacz" => Wlacz(k, e),
			"wylacz" => Wylacz(k, e),
			_ => throw new Blad(404, "Nieznana czynność."),
		};
	}

	private void Haslo(Kto k, JsonElement e)
	{
		r.Hamuj("dwa:" + k.Id, 5, 300);
		if (!Rdzen.Zgodne(b.Jeden("SELECT haslo FROM konta WHERE id=?", k.Id).S("haslo"), e.Tajne("haslo")))
		{
			throw new Blad(403, "Złe hasło.");
		}
		r.Zwolnij("dwa:" + k.Id);
	}

	private object Start(Kto k, JsonElement e)
	{
		Haslo(k, e);
		string sekret = Base32(RandomNumberGenerator.GetBytes(20));
		b.Tx(() =>
		{
			if (Wlaczone(k.Id)) throw new Blad(409, "Drugi składnik jest już włączony.");
			b.W("DELETE FROM dwa WHERE konto=?", k.Id);
			b.W("INSERT INTO dwa(konto,sekret) VALUES(?,?)", k.Id, sekret);
			return 0;
		});
		string login = b.Jeden("SELECT login FROM konta WHERE id=?", k.Id).S("login");
		return new { sekret, uri = $"otpauth://totp/SOKOL%20G-Force:{Uri.EscapeDataString(login)}?secret={sekret}&issuer=SOKOL%20G-Force&digits=6&period=30" };
	}

	private object Wlacz(Kto k, JsonElement e)
	{
		r.Hamuj("kod2:" + k.Id, 5, 300);
		string[] kody = Enumerable.Range(0, IleZapasowych).Select(_ => RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 10)).ToArray();
		b.Tx(() =>
		{
			Wiersz d = b.Jeden("SELECT * FROM dwa WHERE konto=? AND wlaczono IS NULL", k.Id) ?? throw new Blad(409, "Zacznij od nowa: pokaż kod QR jeszcze raz.");
			long krok = Krok(d, Rdzen.CzystyKod(e.Tajne("kod")));
			if (krok < 0) throw new Blad(403, "Zły kod. Sprawdź, czy telefon ma dobrą godzinę.");
			b.W("UPDATE dwa SET wlaczono=?, krok=? WHERE konto=?", Rdzen.Teraz, krok, k.Id);
			b.W("DELETE FROM dwakody WHERE konto=?", k.Id);
			foreach (string x in kody) b.W("INSERT INTO dwakody(konto,skrot) VALUES(?,?)", k.Id, Rdzen.Skrot(x));
			b.W("DELETE FROM sesje WHERE konto=? AND skrot<>?", k.Id, k.Sesja);
			r.Hist(k.Sztab, k, "drugi składnik logowania", k.Id, k.Nazwa, "włączono");
			return 0;
		});
		r.Zwolnij("kod2:" + k.Id);
		r.Zmiana(k.Sztab);
		return new { zapasowe = kody.Select(x => x.Substring(0, 5) + "-" + x.Substring(5)).ToArray() };
	}

	private object Wylacz(Kto k, JsonElement e)
	{
		Haslo(k, e);
		if (!Wlaczone(k.Id)) throw new Blad(409, "Drugi składnik nie jest włączony.");
		Zuzyj(k.Id, k.Sztab, k.Nazwa, e.Tajne("kod") ?? "");
		Usun(k.Id);
		r.Hist(k.Sztab, k, "drugi składnik logowania", k.Id, k.Nazwa, "wyłączono");
		r.Zmiana(k.Sztab);
		return new { ok = true };
	}

	public int Usun(string konto)
	{
		b.W("DELETE FROM dwakody WHERE konto=?", konto);
		return b.W("DELETE FROM dwa WHERE konto=?", konto);
	}
}
