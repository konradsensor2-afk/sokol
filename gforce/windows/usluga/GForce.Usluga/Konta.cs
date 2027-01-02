using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GForce.Usluga;

public sealed class Konta(Rdzen r)
{
	private readonly Baza b = r.B;

	private static readonly string[] Role = new string[3] { "administrator", "dowodca", "uczestnik" };

	private readonly Dictionary<string, (long wygasa, bool ok)> zgody = new Dictionary<string, (long, bool)>();

	private static long Teraz => Rdzen.Teraz;

	public bool Skonfigurowany => b.Jeden("SELECT 1 x FROM sztaby LIMIT 1") != null;

	public string Domyslny => b.Jeden("SELECT id FROM sztaby ORDER BY glowny DESC, utworzono LIMIT 1")?.S("id") ?? throw new Blad(409, "Ten sztab nie ma jeszcze administratora.");

	public object Sztaby()
	{
		return b.Q("SELECT id, nazwa FROM sztaby ORDER BY nazwa");
	}

	public object Pierwszy(JsonElement e)
	{
		r.Hamuj("pierwszy", 20, 600);
		string login = Login(e);
		string nazwa = e.T("nazwa", 60, wymagane: true, "nazwa sztabu");
		string imie = e.T("imie", 40, wymagane: true, "imię");
		string nazw = e.T("nazwisko", 60, wymagane: true, "nazwisko");
		string st = e.T("stopien", 40);
		Rdzen.SprawdzHaslo(e.Tajne("haslo"), e.Tajne("haslo2"));
		string h = Rdzen.Haszuj(e.Tajne("haslo"));
		string sztab = b.Tx(() =>
		{
			if (Skonfigurowany)
			{
				throw new Blad(409, "Administrator już jest na tym serwerze. Załóż zwykłe konto, a on je zatwierdzi.");
			}
			string text = Rdzen.Id();
			string text2 = Rdzen.Id();
			b.W("INSERT INTO sztaby(id,nazwa,norma,utworzono,glowny) VALUES(?,?,?,?,1)", text, nazwa, Rdzen.Norma(nazwa), Teraz);
			b.W("INSERT INTO konta(id,sztab,login,norma,imie,nazwisko,stopien,stanowisko,rola,stan,haslo,utworzono,decyzja,decyzjakto,decyzjaczas,super) VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,1)", text2, text, login, Rdzen.Norma(login), imie, nazw, st, "Dowódca sztabowy", "administrator", "aktywne", h, Teraz, "założyciel", "pierwsze konto na serwerze", Teraz);
			r.Hist(text, null, "założenie sztabu", text2, $"{st} {imie} {nazw}".Trim(), "wykonano", nazwa);
			return text;
		});
		r.Zmiana(sztab);
		return new
		{
			ok = true
		};
	}

	public Wiersz Osoba(string login, string haslo)
	{
		string text = Rdzen.Norma(login);
		string klucz = "log:" + text;
		r.Hamuj("log", 60, 60);
		r.Hamuj(klucz, 5, 300);
		Wiersz wiersz = b.Jeden("SELECT * FROM konta WHERE norma=?", text);
		if (!Rdzen.Zgodne(wiersz?.S("haslo"), haslo))
		{
			if (wiersz != null)
			{
				r.Hist(wiersz.S("sztab"), null, "logowanie z telefonu", wiersz.S("id"), Rdzen.Nazwa(wiersz), "błędne hasło");
			}
			throw new Blad(403, "Zły login lub hasło.");
		}
		r.Zwolnij(klucz);
		if (wiersz.S("stan") == "odrzucone")
		{
			throw new Blad(403, "Wniosek odrzucony. Uzasadnienie: " + wiersz.S("powod"));
		}
		string text2 = wiersz.S("stan");
		if (!(text2 == "aktywne") && !(text2 == "oczekuje"))
		{
			throw new Blad(403, "Dostęp do tego konta jest zawieszony. Skontaktuj się z administratorem.");
		}
		return wiersz;
	}

	public string NowyWniosek(string s, JsonElement e, string imie, string nazw, string st, string prop, string hasz, string skad)
	{
		string text = Login(e);
		if (b.Jeden("SELECT count(*) n FROM konta WHERE sztab=? AND stan='oczekuje'", s).N("n") >= 200)
		{
			throw new Blad(429, "Za dużo oczekujących wniosków. Poproś administratora o ich rozpatrzenie.");
		}
		WolnyLogin(text);
		string text2 = e.T(e.Jest("org") ? "org" : "organizacja", 80);
		string text3 = Rdzen.Id();
		b.W("INSERT INTO konta(id,sztab,login,norma,imie,nazwisko,stopien,proponowane,organizacja,stan,haslo,utworzono) VALUES(?,?,?,?,?,?,?,?,?,?,?,?)", text3, s, text, Rdzen.Norma(text), imie, nazw, st, prop, text2, "oczekuje", hasz, Teraz);
		r.Hist(s, null, skad, text3, $"{st} {imie} {nazw}".Trim(), "oczekuje", "login " + text + ", proponuje: " + prop + ((text2 == "") ? "" : (", przynależność: " + text2)));
		return text3;
	}

	public object Przygotuj()
	{
		r.Hamuj("przygotuj", 30, 600);
		string text = Rdzen.Token();
		lock (zgody)
		{
			foreach (string item in zgody.Where((KeyValuePair<string, (long wygasa, bool ok)> x) =>
			{
				KeyValuePair<string, (long, bool)> keyValuePair = x;
				return keyValuePair.Value.Item1 < Teraz;
			}).Select((KeyValuePair<string, (long wygasa, bool ok)> x) =>
			{
				KeyValuePair<string, (long, bool)> keyValuePair = x;
				return keyValuePair.Key;
			}).ToList())
			{
				zgody.Remove(item);
			}
			zgody[text] = (Teraz + 600000, false);
		}
		return new
		{
			zgoda = text
		};
	}

	public object CzyZgoda(string n)
	{
		lock (zgody)
		{
			(long, bool) value;
			return new
			{
				ok = (zgody.TryGetValue(n, out value) && value.Item1 > Teraz && value.Item2)
			};
		}
	}

	public object Potwierdz(JsonElement e)
	{
		r.SprawdzKlucz(e.Tajne("klucz"));
		string key = e.Tajne("zgoda") ?? "";
		lock (zgody)
		{
			if (!zgody.TryGetValue(key, out (long, bool) value) || value.Item1 < Teraz)
			{
				throw new Blad(410, "To potwierdzenie wygasło. Zacznij od nowa.");
			}
			zgody[key] = (value.Item1, true);
		}
		r.NowyKlucz();
		return new
		{
			ok = true
		};
	}

	public void ZuzyjZgode(string n)
	{
		if (!Zgoda(n))
		{
			throw new Blad(403, "Ta czynność wymaga zgody administratora Windows.");
		}
		lock (zgody)
		{
			zgody.Remove(n);
		}
	}

	private bool Zgoda(string n)
	{
		lock (zgody)
		{
			(long, bool) value;
			return n != null && zgody.TryGetValue(n, out value) && value.Item2 && value.Item1 > Teraz;
		}
	}

	public object ZalozSztab(JsonElement e, Nadania nad)
	{
		r.Hamuj("sztab", 20, 600);
		string text = e.Tajne("zgoda");
		if (!Zgoda(text))
		{
			throw new Blad(403, "Najpierw potwierdź uprawnienia administratora Windows.");
		}
		string login = Login(e);
		Rdzen.SprawdzHaslo(e.Tajne("haslo"), e.Tajne("haslo2"));
		bool super = e.Jest("kluczsuper");
		Nadania.Zgoda zg = null;
		string nazwa;
		string imie;
		string nazw;
		string st;
		if (super)
		{
			nad.Otworz(e.Tajne("kluczsuper"), e.Tajne("haslosuper")).Dispose();
			nazwa = e.T("nazwa", 60, wymagane: true, "nazwa sztabu");
			imie = e.T("imie", 40, wymagane: true, "imię");
			nazw = e.T("nazwisko", 60, wymagane: true, "nazwisko");
			st = e.T("stopien", 40);
		}
		else
		{
			zg = nad.Sprawdz(e.Tajne("kod"));
			if (zg.Przedluza)
			{
				throw new Blad(400, "To jest kod przedłużenia. Użyj go w oknie „Przedłuż uprawnienia”.");
			}
			string sztab = zg.Sztab;
			string imie2 = zg.Imie;
			string nazwisko = zg.Nazwisko;
			string stopien = zg.Stopien;
			st = stopien;
			nazw = nazwisko;
			imie = imie2;
			nazwa = sztab;
		}
		string h = Rdzen.Haszuj(e.Tajne("haslo"));
		string sztab2 = b.Tx(() =>
		{
			if (super && b.Jeden("SELECT 1 x FROM sztaby WHERE glowny=1") != null)
			{
				throw new Blad(409, "Sztab główny już istnieje na tym komputerze. Zaloguj się.");
			}
			if (b.Jeden("SELECT 1 x FROM sztaby WHERE norma=?", Rdzen.Norma(nazwa)) != null)
			{
				throw new Blad(409, "Sztab o tej nazwie już istnieje na tym komputerze.");
			}
			if (zg != null)
			{
				nad.Zuzyj(zg);
			}
			WolnyLogin(login);
			string text2 = Rdzen.Id();
			string text3 = Rdzen.Id();
			b.W("INSERT INTO sztaby(id,nazwa,norma,utworzono,wazne,zgoda,glowny) VALUES(?,?,?,?,?,?,?)", text2, nazwa, Rdzen.Norma(nazwa), Teraz, zg?.Wazne, zg?.Nr, super);
			b.W("INSERT INTO konta(id,sztab,login,norma,imie,nazwisko,stopien,stanowisko,rola,stan,haslo,utworzono,decyzja,decyzjakto,decyzjaczas,super) VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)", text3, text2, login, Rdzen.Norma(login), imie, nazw, st, super ? "Dowódca sztabowy" : "Szef sztabu", "administrator", "aktywne", h, Teraz, "założyciel", super ? "klucz administratora głównego" : ("zgoda " + zg.Nr), Teraz, super);
			if (super)
			{
				nad.Zachowaj(e.Tajne("kluczsuper"));
			}
			r.Hist(text2, null, super ? "ustanowienie administratora głównego" : "utworzenie sztabu", text3, $"{st} {imie} {nazw}".Trim(), "wykonano", nazwa + ((zg != null) ? (", zgoda " + zg.Nr) : ""));
			return text2;
		});
		lock (zgody)
		{
			zgody.Remove(text);
		}
		r.Zmiana(sztab2);
		return new
		{
			ok = true,
			sztab = sztab2
		};
	}

	public object SztabNaMiejscu(Kto kto, JsonElement e)
	{
		if (!kto.Super)
		{
			throw new Blad(403, "Uprawnienia sztabom nadaje administrator główny.");
		}
		string nazwa = e.T("nazwa", 60, wymagane: true, "nazwa sztabu");
		string imie = e.T("imie", 40, wymagane: true, "imię");
		string nazw = e.T("nazwisko", 60, wymagane: true, "nazwisko");
		string st = e.T("stopien", 40);
		string login = Login(e);
		long? waz = Nadania.Do(e);
		return b.Tx(() =>
		{
			if (b.Jeden("SELECT 1 x FROM sztaby WHERE norma=?", Rdzen.Norma(nazwa)) != null)
			{
				throw new Blad(409, "Sztab o tej nazwie już istnieje na tym komputerze.");
			}
			WolnyLogin(login);
			string text = Rdzen.Id();
			string text2 = Rdzen.Id();
			b.W("INSERT INTO sztaby(id,nazwa,norma,utworzono,wazne,zgoda) VALUES(?,?,?,?,?,?)", text, nazwa, Rdzen.Norma(nazwa), Teraz, waz, "na miejscu");
			b.W("INSERT INTO konta(id,sztab,login,norma,imie,nazwisko,stopien,stanowisko,rola,stan,utworzono,decyzja,decyzjakto,decyzjaczas) VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,?)", text2, text, login, Rdzen.Norma(login), imie, nazw, st, "Szef sztabu", "administrator", "do aktywacji", Teraz, "utworzone", kto.Nazwa, Teraz);
			string[] array = new string[2] { text, kto.Sztab };
			foreach (string sztab in array)
			{
				r.Hist(sztab, kto, "nadanie uprawnień sztabu", text2, $"{st} {imie} {nazw}".Trim(), "wydano kod", nazwa);
			}
			r.Zmiana(kto.Sztab);
			return new
			{
				kod = r.NowyKod(text2, "aktywacja", 72),
				godziny = 72
			};
		});
	}

	public object SztabStan(Kto kto, string id, JsonElement e)
	{
		if (!kto.Super)
		{
			throw new Blad(403, "Uprawnienia sztabom nadaje administrator główny.");
		}
		return b.Tx(() =>
		{
			Wiersz wiersz = b.Jeden("SELECT * FROM sztaby WHERE id=?", id) ?? throw new Blad(404, "Nie ma takiego sztabu.");
			if (wiersz.N("glowny") == 1)
			{
				throw new Blad(409, "Sztabu głównego nie można wstrzymać.");
			}
			long? num = (e.Tak("wstrzymaj") ? new long?(1L) : Nadania.Do(e));
			b.W("UPDATE sztaby SET wazne=? WHERE id=?", num, id);
			if (e.Tak("wstrzymaj"))
			{
				b.W("DELETE FROM sesje WHERE konto IN(SELECT id FROM konta WHERE sztab=?)", id);
			}
			string[] array = new string[2] { id, kto.Sztab };
			foreach (string sztab in array)
			{
				r.Hist(sztab, kto, e.Tak("wstrzymaj") ? "wstrzymanie uprawnień sztabu" : "przywrócenie uprawnień sztabu", null, null, "wykonano", wiersz.S("nazwa"));
			}
			r.Zmiana(id);
			r.Zmiana(kto.Sztab);
			return new
			{
				ok = true
			};
		});
	}

	public object ListaAdminow(JsonElement e)
	{
		r.SprawdzKlucz(e.Tajne("klucz"));
		return b.Q("SELECT k.login, k.imie, k.nazwisko, s.nazwa sztab FROM konta k JOIN sztaby s ON s.id=k.sztab WHERE k.rola='administrator' AND k.stan IN('aktywne','zawieszone') ORDER BY s.nazwa, k.login");
	}

	public object Odzyskaj(JsonElement e)
	{
		r.SprawdzKlucz(e.Tajne("klucz"));
		string kod = b.Tx(() =>
		{
			Wiersz wiersz = b.Jeden("SELECT * FROM konta WHERE norma=? AND rola='administrator'", Rdzen.Norma(e.T("login", 40, wymagane: true))) ?? throw new Blad(404, "Nie ma takiego administratora.");
			if (wiersz.S("stan") == "zawieszone")
			{
				b.W("UPDATE konta SET stan='aktywne', wersja=wersja+1 WHERE id=?", wiersz.S("id"));
			}
			r.Hist(wiersz.S("sztab"), null, "odzyskanie administratora", wiersz.S("id"), Rdzen.Nazwa(wiersz), "wydano kod", "potwierdzone przez administratora Windows");
			r.Zmiana(wiersz.S("sztab"));
			return r.NowyKod(wiersz.S("id"), "reset", 1);
		});
		r.NowyKlucz();
		return new
		{
			kod = kod,
			godziny = 1
		};
	}

	private static string Login(JsonElement e)
	{
		string text = e.T("login", 32, wymagane: true, "login");
		if (!Regex.IsMatch(text, "^[\\p{L}\\p{Nd}][\\p{L}\\p{Nd}._-]{2,31}$"))
		{
			throw new Blad(400, "Login: od 3 do 32 znaków, litery, cyfry, kropka, myślnik, podkreślenie.");
		}
		return text;
	}

	private void WolnyLogin(string l)
	{
		if (b.Jeden("SELECT 1 x FROM konta WHERE norma=?", Rdzen.Norma(l)) != null)
		{
			throw new Blad(409, "Ten login jest zajęty. Wybierz inny.");
		}
	}

	public object Wniosek(JsonElement e, string zZaproszenia = null)
	{
		r.Hamuj("wniosek", 20, 600);
		string imie = e.T("imie", 40, wymagane: true, "imię");
		string nazw = e.T("nazwisko", 60, wymagane: true, "nazwisko");
		string st = e.T("stopien", 40);
		string prop = e.T("stanowisko", 60);
		string s = zZaproszenia ?? e.T("sztab", 40, wymagane: true, "sztab");
		Rdzen.SprawdzHaslo(e.Tajne("haslo"), e.Tajne("haslo2"));
		string h = Rdzen.Haszuj(e.Tajne("haslo"));
		return b.Tx(() =>
		{
			if (b.Jeden("SELECT 1 x FROM sztaby WHERE id=?", s) == null)
			{
				throw new Blad(404, "Nie ma takiego sztabu.");
			}
			string id = NowyWniosek(s, e, imie, nazw, st, prop, h, "wniosek o konto");
			r.Zmiana(s);
			return new
			{
				ok = true,
				id = id,
				komunikat = "Konto założone. Czeka na akceptację administratora."
			};
		});
	}

	public object Zaloguj(JsonElement e)
	{
		string text = Rdzen.Norma(e.T("login", 64));
		string klucz = "log:" + text;
		r.Hamuj("log", 60, 60);
		r.Hamuj(klucz, 5, 300);
		(string, string, string) tuple = Urzadzenie(e);
		string dev = tuple.Item1;
		string nazwa = tuple.Item2;
		string rodzaj = tuple.Item3;
		Wiersz k = b.Jeden("SELECT * FROM konta WHERE norma=?", text);
		if (!Rdzen.Zgodne(k?.S("haslo"), e.Tajne("haslo")))
		{
			if (k != null)
			{
				r.Hist(k.S("sztab"), null, "logowanie", k.S("id"), Rdzen.Nazwa(k), "błędne hasło");
			}
			throw new Blad(401, "Zły login lub hasło.");
		}
		r.Zwolnij(klucz);
		string text2 = k.S("stan");
		if (text2 == "oczekuje")
		{
			throw new Blad(403, "Konto czeka na akceptację administratora.", new
			{
				stan = text2
			});
		}
		if (text2 == "odrzucone")
		{
			throw new Blad(403, "Wniosek odrzucony. Uzasadnienie: " + k.S("powod"), new
			{
				stan = text2
			});
		}
		r.SprawdzWaznosc(k.S("sztab"));
		if (text2 != "aktywne")
		{
			throw new Blad(403, "Dostęp do tego konta jest zawieszony. Skontaktuj się z administratorem sztabu.", new
			{
				stan = text2
			});
		}
		string token = b.Tx(() =>
		{
			string result = r.NowaSesja(k.S("id"), dev, nazwa, rodzaj);
			r.Hist(k.S("sztab"), Autor(k), "logowanie", k.S("id"), Rdzen.Nazwa(k), "wykonano", nazwa);
			return result;
		});
		r.Zmiana(k.S("sztab"));
		return new { token };
	}

	private static Kto Autor(Wiersz k)
	{
		return new Kto(k.S("id"), k.S("sztab"), k.S("rola"), Rdzen.Nazwa(k), null, null, null, Super: false);
	}

	private static (string, string, string) Urzadzenie(JsonElement e)
	{
		string text = e.T("urzadzenie", 64);
		if (!Regex.IsMatch(text, "^[A-Za-z0-9_-]{8,64}$"))
		{
			throw new Blad(400, "Brak identyfikatora urządzenia.");
		}
		string text2 = e.T("nazwaurzadzenia", 60);
		return (text, (text2 != null && text2.Length > 0) ? text2 : "komputer", (e.T("rodzaj", 10) == "telefon") ? "telefon" : "windows");
	}

	public object Wyloguj(Kto k)
	{
		b.W("DELETE FROM sesje WHERE skrot=?", k.Sesja);
		r.Zmiana(k.Sztab);
		return new
		{
			ok = true
		};
	}

	public object Aktywuj(JsonElement e)
	{
		string l = Rdzen.Norma(e.T("login", 64, wymagane: true, "login"));
		r.Hamuj("akt:" + l, 5, 600);
		r.Hamuj("akt", 60, 600);
		Rdzen.SprawdzHaslo(e.Tajne("haslo"), e.Tajne("haslo2"));
		string h = Rdzen.Haszuj(e.Tajne("haslo"));
		return b.Tx(() =>
		{
			Wiersz wiersz = b.Jeden("SELECT * FROM konta WHERE norma=? AND stan IN('aktywne','do aktywacji')", l);
			Wiersz wiersz2 = ((wiersz == null) ? null : b.Jeden("SELECT * FROM kody WHERE konto=? AND skrot=?", wiersz.S("id"), Rdzen.Skrot(Rdzen.CzystyKod(e.Tajne("kod")))));
			if (wiersz2 == null)
			{
				throw new Blad(401, "Zły login lub kod.");
			}
			if (wiersz2["uzyto"] != null)
			{
				throw new Blad(410, "Ten kod został już użyty. Poproś administratora o nowy.");
			}
			if (wiersz2.N("wygasa") < Teraz)
			{
				throw new Blad(410, "Ten kod wygasł. Poproś administratora o nowy.");
			}
			b.W("UPDATE kody SET uzyto=? WHERE id=?", Teraz, wiersz2.S("id"));
			b.W("UPDATE konta SET haslo=?, stan='aktywne', wersja=wersja+1 WHERE id=?", h, wiersz.S("id"));
			b.W("DELETE FROM sesje WHERE konto=?", wiersz.S("id"));
			r.Hist(wiersz.S("sztab"), Autor(wiersz), (wiersz2.S("rodzaj") == "reset") ? "ustawienie nowego hasła" : "aktywacja konta", wiersz.S("id"), Rdzen.Nazwa(wiersz), "wykonano");
			r.Zmiana(wiersz.S("sztab"));
			r.Zwolnij("akt:" + l);
			r.Zwolnij("log:" + l);
			return new
			{
				ok = true
			};
		});
	}

	public object ZmienHaslo(Kto kto, JsonElement e)
	{
		r.Hamuj("zmiana:" + kto.Id, 5, 300);
		if (!Rdzen.Zgodne(b.Jeden("SELECT * FROM konta WHERE id=?", kto.Id).S("haslo"), e.Tajne("stare")))
		{
			throw new Blad(403, "Obecne hasło jest inne.");
		}
		Rdzen.SprawdzHaslo(e.Tajne("haslo"), e.Tajne("haslo2"));
		string h = Rdzen.Haszuj(e.Tajne("haslo"));
		return b.Tx(() =>
		{
			b.W("UPDATE konta SET haslo=? WHERE id=?", h, kto.Id);
			b.W("DELETE FROM sesje WHERE konto=? AND skrot<>?", kto.Id, kto.Sesja);
			r.Hist(kto.Sztab, kto, "zmiana hasła", kto.Id, kto.Nazwa, "wykonano");
			return new
			{
				ok = true
			};
		});
	}

	public object Foto(Kto kto, string id, JsonElement e)
	{
		if (id != kto.Id && !kto.Admin)
		{
			throw new Blad(403, "Zdjęcie może zmienić właściciel konta albo administrator.");
		}
		Wiersz k = Moje(kto, id);
		ChronSuper(kto, k);
		byte[] array = null;
		string text = e.Tajne("foto");
		if (text != null && text.Length > 0)
		{
			try
			{
				array = Convert.FromBase64String(text);
			}
			catch (FormatException)
			{
				throw new Blad(400, "To nie jest poprawne zdjęcie.");
			}
			if (array.Length > 400000 || array.Length < 100 || array[0] != byte.MaxValue || array[1] != 216)
			{
				throw new Blad(400, "Zdjęcie musi być plikiem JPEG do 400 KB.");
			}
		}
		b.W("UPDATE konta SET foto=?, fotowersja=fotowersja+1 WHERE id=?", array, id);
		r.Hist(kto.Sztab, kto, (array == null) ? "usunięcie zdjęcia" : "zmiana zdjęcia", id, Rdzen.Nazwa(k), "wykonano");
		r.Zmiana(kto.Sztab);
		return new
		{
			ok = true
		};
	}

	public byte[] DajFoto(Kto kto, string id)
	{
		return b.Jeden("SELECT foto FROM konta WHERE id=? AND sztab=?", id, kto.Sztab)?.B("foto") ?? throw new Blad(404, "Brak zdjęcia.");
	}

	private Wiersz Moje(Kto kto, string id)
	{
		return b.Jeden("SELECT * FROM konta WHERE id=? AND sztab=?", id, kto.Sztab) ?? throw new Blad(404, "Nie ma takiego konta w Twoim sztabie.");
	}

	private static void Tylko(bool ok, string kto = "administrator")
	{
		if (!ok)
		{
			throw new Blad(403, "Tę czynność wykonuje " + kto + ".");
		}
	}

	private string Jednostka(Kto kto, JsonElement e)
	{
		string text = e.T("jednostka", 40);
		if (text == "")
		{
			return null;
		}
		if (b.Jeden("SELECT 1 x FROM jednostki WHERE id=? AND sztab=?", text, kto.Sztab) == null)
		{
			throw new Blad(404, "Nie ma takiej formacji.");
		}
		return text;
	}

	private string NazwaJ(string id)
	{
		object obj;
		if (id != null)
		{
			obj = b.Jeden("SELECT nazwa FROM jednostki WHERE id=?", id)?.S("nazwa");
			if (obj == null)
			{
				return "?";
			}
		}
		else
		{
			obj = "Bez formacji";
		}
		return (string)obj;
	}

	// Superadministrator jest odrębnym uprawnieniem, a nie stanowiskiem.
	private static void ChronSuper(Kto kto, Wiersz cel)
	{
		if (cel.N("super") == 1 && !(kto.Super && kto.Admin))
		{
			throw new Blad(403, "Kontem superadministratora zarządza wyłącznie superadministrator.");
		}
	}

	public object SuperAdmin(Kto kto, string id, JsonElement e)
	{
		Tylko(kto.Super && kto.Admin, "superadministrator");
		if (id == kto.Id)
		{
			throw new Blad(409, "Nie zmieniaj własnego poziomu superadministratora.");
		}
		if (!e.TryGetProperty("wlacz", out JsonElement wybor) || (wybor.ValueKind != JsonValueKind.True && wybor.ValueKind != JsonValueKind.False))
		{
			throw new Blad(400, "Wybierz nadanie lub odebranie uprawnienia.");
		}
		bool wlacz = wybor.GetBoolean();
		r.Hamuj("superkonto:" + kto.Id, 6, 600);
		return b.Tx(() =>
		{
			Wiersz autor = Moje(kto, kto.Id);
			if (autor.N("super") != 1 || autor.S("rola") != "administrator" || autor.S("stan") != "aktywne")
			{
				throw new Blad(403, "Brak uprawnień superadministratora.");
			}
			if (!Rdzen.Zgodne(autor.S("haslo"), e.Tajne("haslo")))
			{
				throw new Blad(403, "Potwierdź swoje hasło.");
			}
			Wiersz cel = Moje(kto, id);
			if (wlacz == (cel.N("super") == 1))
			{
				return new { ok = true };
			}
			if (wlacz)
			{
				if (cel.S("rola") != "administrator" || cel.S("stan") != "aktywne")
				{
					throw new Blad(409, "Najpierw aktywuj konto administratora.");
				}
				if (b.Jeden("SELECT count(*) n FROM konta WHERE super=1").N("n") >= 2)
				{
					throw new Blad(409, "System ma już dwóch superadministratorów.");
				}
			}
			b.W("UPDATE konta SET super=?, wersja=wersja+1 WHERE id=?", wlacz ? 1 : 0, id);
			// Nie przenoś nowych uprawnień na wcześniejsze sesje ani stare kody resetu.
			b.W("DELETE FROM sesje WHERE konto=?", id);
			b.W("DELETE FROM kody WHERE konto=?", id);
			r.Hist(kto.Sztab, kto, wlacz ? "nadanie superadministratora" : "odebranie superadministratora", id, Rdzen.Nazwa(cel), "wykonano");
			r.Zmiana(kto.Sztab);
			return new { ok = true };
		});
	}

	private void PilnujAdmina(Wiersz k, string sztab)
	{
		if (k.N("super") == 1 && k.S("stan") == "aktywne" &&
			b.Jeden("SELECT count(*) n FROM konta WHERE super=1 AND stan='aktywne' AND rola='administrator'").N("n") <= 1)
		{
			throw new Blad(409, "Nie można wyłączyć ostatniego aktywnego superadministratora.");
		}
		if (k.S("rola") == "administrator" && k.S("stan") == "aktywne" && b.Jeden("SELECT count(*) n FROM konta WHERE sztab=? AND rola='administrator' AND stan='aktywne'", sztab).N("n") <= 1)
		{
			throw new Blad(409, "To ostatni aktywny administrator sztabu. Najpierw nadaj tę rolę innej osobie.");
		}
	}

	public object Decyzja(Kto kto, string id, JsonElement e)
	{
		Tylko(kto.Dowodzi, "administrator lub sztabowiec");
		string d = e.Z("decyzja", "decyzję", "akceptuj", "odrzuc");
		return b.Tx(() =>
		{
			Wiersz wiersz = Moje(kto, id);
			if (wiersz.S("stan") != "oczekuje")
			{
				throw new Blad(409, $"Ten wniosek jest już rozpatrzony: {wiersz.S("decyzja")}, {wiersz.S("decyzjakto")}.", new
				{
					stan = wiersz.S("stan"),
					decyzja = wiersz.S("decyzja"),
					kto = wiersz.S("decyzjakto"),
					czas = wiersz.N("decyzjaczas")
				});
			}
			if (d == "odrzuc")
			{
				string text = e.T("powod", 300, wymagane: true, "uzasadnienie");
				b.W("UPDATE konta SET stan='odrzucone', decyzja='odrzucony', decyzjakto=?, decyzjaczas=?, powod=?, wersja=wersja+1 WHERE id=?", kto.Nazwa, Teraz, text, id);
				r.Hist(kto.Sztab, kto, "odrzucenie wniosku", id, Rdzen.Nazwa(wiersz), "odrzucono", text);
			}
			else
			{
				string text2 = Jednostka(kto, e);
				string text3 = e.T("rola", 20);
				string text4 = ((text3 != null && text3.Length > 0) ? e.Z("rola", "rolę", Role) : "uczestnik");
				string text5 = e.T("stanowisko", 60);
				if (text4 != "uczestnik")
				{
					Tylko(kto.Admin);
				}
				if (text5 == "")
				{
					text5 = wiersz.S("proponowane");
				}
				b.W("UPDATE konta SET stan='aktywne', decyzja='zaakceptowany', decyzjakto=?, decyzjaczas=?, jednostka=?, rola=?, stanowisko=?, wersja=wersja+1 WHERE id=?", kto.Nazwa, Teraz, text2, text4, text5, id);
				r.Hist(kto.Sztab, kto, "akceptacja wniosku", id, Rdzen.Nazwa(wiersz), "zaakceptowano", $"{NazwaJ(text2)}, rola: {text4}, stanowisko: {text5}");
			}
			r.Zmiana(kto.Sztab);
			return new
			{
				ok = true
			};
		});
	}

	public object Utworz(Kto kto, JsonElement e)
	{
		Tylko(kto.Dowodzi, "administrator lub sztabowiec");
		string text = e.T("rola", 20);
		if ((text == null || text.Length != 0) && !(text == "uczestnik"))
		{
			Tylko(kto.Admin);
		}
		string imie = e.T("imie", 40, wymagane: true, "imię");
		string nazw = e.T("nazwisko", 60, wymagane: true, "nazwisko");
		string st = e.T("stopien", 40);
		string stan = e.T("stanowisko", 60);
		string login = Login(e);
		text = e.T("rola", 20);
		string rola = ((text != null && text.Length > 0) ? e.Z("rola", "rolę", Role) : "uczestnik");
		string hasz = null;
		if (e.Jest("haslo"))
		{
			Rdzen.SprawdzHaslo(e.Tajne("haslo"), e.Tajne("haslo"));
			hasz = Rdzen.Haszuj(e.Tajne("haslo"));
		}
		return b.Tx(() =>
		{
			WolnyLogin(login);
			string text2 = Rdzen.Id();
			string text3 = Jednostka(kto, e);
			b.W("INSERT INTO konta(id,sztab,login,norma,imie,nazwisko,stopien,stanowisko,rola,stan,jednostka,utworzono,decyzja,decyzjakto,decyzjaczas,haslo) VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)", text2, kto.Sztab, login, Rdzen.Norma(login), imie, nazw, st, stan, rola, (hasz == null) ? "do aktywacji" : "aktywne", text3, Teraz, "utworzone", kto.Nazwa, Teraz, hasz);
			r.Hist(kto.Sztab, kto, "utworzenie konta", text2, $"{st} {imie} {nazw}".Trim(), (hasz == null) ? "wydano kod" : "wykonano", "login " + login + ", rola: " + rola);
			r.Zmiana(kto.Sztab);
			return (hasz == null) ? ((object)new
			{
				id = text2,
				kod = r.NowyKod(text2, "aktywacja", 24),
				godziny = 24
			}) : ((object)new
			{
				id = text2
			});
		});
	}

	public object Zmien(Kto kto, string id, JsonElement e)
	{
		Tylko(kto.Dowodzi, "administrator lub sztabowiec");
		if (!kto.Admin && e.Jest("rola"))
		{
			throw new Blad(403, "Rolę zmienia administrator.");
		}
		return b.Tx(() =>
		{
			Wiersz wiersz = Moje(kto, id);
			ChronSuper(kto, wiersz);
			double? num = e.L("wersja");
			if (num.HasValue && (long)num.GetValueOrDefault() != wiersz.N("wersja"))
			{
				throw new Blad(409, "Ktoś zmienił to konto w międzyczasie. Sprawdź aktualne dane.");
			}
			List<string> list = new List<string>();
			if (e.Jest("jednostka"))
			{
				string text = Jednostka(kto, e);
				if (text != wiersz.S("jednostka"))
				{
					b.W("UPDATE konta SET jednostka=? WHERE id=?", text, id);
					list.Add("przydział: " + NazwaJ(text));
				}
			}
			if (e.Jest("rola"))
			{
				string text2 = e.Z("rola", "rolę", Role);
				if (text2 != wiersz.S("rola"))
				{
					if (wiersz.N("super") == 1)
					{
						throw new Blad(409, "Najpierw odbierz osobne uprawnienie superadministratora.");
					}
					if (text2 != "administrator")
					{
						PilnujAdmina(wiersz, kto.Sztab);
					}
					b.W("UPDATE konta SET rola=? WHERE id=?", text2, id);
					list.Add("rola: " + wiersz.S("rola") + " → " + text2);
				}
			}
			if (e.Jest("stanowisko"))
			{
				string text3 = e.T("stanowisko", 60);
				if (text3 != wiersz.S("stanowisko"))
				{
					b.W("UPDATE konta SET stanowisko=? WHERE id=?", text3, id);
					list.Add("stanowisko: " + text3);
				}
			}
			if (e.Jest("stopien"))
			{
				string text4 = e.T("stopien", 40);
				if (text4 != wiersz.S("stopien"))
				{
					b.W("UPDATE konta SET stopien=? WHERE id=?", text4, id);
					list.Add("stopień: " + text4);
				}
			}
			if (list.Count == 0)
			{
				return new
				{
					ok = true
				};
			}
			b.W("UPDATE konta SET wersja=wersja+1 WHERE id=?", id);
			r.Hist(kto.Sztab, kto, "zmiana konta", id, Rdzen.Nazwa(wiersz), "wykonano", string.Join(", ", list));
			r.Zmiana(kto.Sztab);
			return new
			{
				ok = true
			};
		});
	}

	public object Stan(Kto kto, string id, string co, JsonElement e)
	{
		Tylko(kto.Dowodzi, "administrator lub sztabowiec");
		return b.Tx(() =>
		{
			Wiersz wiersz = Moje(kto, id);
			ChronSuper(kto, wiersz);
			if (wiersz.S("rola") != "uczestnik")
			{
				Tylko(kto.Admin);
			}
			string text = wiersz.S("stan");
			object result = new
			{
				ok = true
			};
			switch (co)
			{
			case "zawies":
			{
				if (text != "aktywne")
				{
					throw new Blad(409, "To konto nie jest aktywne.");
				}
				PilnujAdmina(wiersz, kto.Sztab);
				b.W("UPDATE konta SET stan='zawieszone', powod=?, wersja=wersja+1 WHERE id=?", e.T("powod", 300), id);
				int value = b.W("DELETE FROM sesje WHERE konto=?", id);
				r.Hist(kto.Sztab, kto, "zawieszenie konta", id, Rdzen.Nazwa(wiersz), "wykonano", $"zakończone sesje: {value}");
				break;
			}
			case "przywroc":
				if (text != "zawieszone")
				{
					throw new Blad(409, "To konto nie jest zawieszone.");
				}
				b.W("UPDATE konta SET stan=?, powod=NULL, wersja=wersja+1 WHERE id=?", (wiersz.S("haslo") == null) ? "do aktywacji" : "aktywne", id);
				r.Hist(kto.Sztab, kto, "przywrócenie konta", id, Rdzen.Nazwa(wiersz), "wykonano");
				break;
			case "reset":
				if (!(text == "aktywne") && !(text == "do aktywacji"))
				{
					throw new Blad(409, "Kod można wydać tylko dla aktywnego konta.");
				}
				result = new
				{
					kod = r.NowyKod(id, (text == "aktywne") ? "reset" : "aktywacja", 24),
					godziny = 24
				};
				r.Hist(kto.Sztab, kto, (text == "aktywne") ? "reset hasła" : "nowy kod aktywacji", id, Rdzen.Nazwa(wiersz), "wydano kod");
				break;
			case "haslo":
				if (!(text == "aktywne") && !(text == "do aktywacji"))
				{
					throw new Blad(409, "Hasło można ustawić tylko dla aktywnego konta.");
				}
				Rdzen.SprawdzHaslo(e.Tajne("haslo"), e.Tajne("haslo"));
				b.W("UPDATE konta SET haslo=?, stan='aktywne', wersja=wersja+1 WHERE id=?", Rdzen.Haszuj(e.Tajne("haslo")), id);
				b.W("DELETE FROM sesje WHERE konto=? AND skrot<>?", id, kto.Sesja ?? "");
				r.Hist(kto.Sztab, kto, "nowe hasło od administratora", id, Rdzen.Nazwa(wiersz), "wykonano");
				break;
			case "usun":
				if (!(text == "odrzucone") && !(text == "do aktywacji"))
				{
					throw new Blad(409, "Usunąć można tylko odrzucony wniosek albo konto, którego nikt nie aktywował. Pozostałe konta zawieś.");
				}
				b.W("DELETE FROM konta WHERE id=?", id);
				r.Hist(kto.Sztab, kto, "usunięcie", id, Rdzen.Nazwa(wiersz), "wykonano", "login " + wiersz.S("login"));
				break;
			default:
				throw new Blad(404, "Nieznana czynność.");
			}
			r.Zmiana(kto.Sztab);
			return result;
		});
	}

	public object Urzadzenie(Kto kto, string konto, string urz, bool odlacz, JsonElement e)
	{
		Tylko(kto.Dowodzi, "administrator lub sztabowiec");
		return b.Tx(() =>
		{
			Wiersz k = Moje(kto, konto);
			ChronSuper(kto, k);
			Wiersz wiersz = b.Jeden("SELECT * FROM urzadzenia WHERE id=? AND konto=?", urz, konto) ?? throw new Blad(404, "Nie ma takiego urządzenia.");
			if (odlacz && urz == kto.Urzadzenie && konto == kto.Id)
			{
				throw new Blad(409, "To urządzenie, na którym teraz pracujesz. Użyj „Wyloguj”.");
			}
			if (odlacz)
			{
				b.W("UPDATE urzadzenia SET odlaczono=?, odlaczyl=?, powod=? WHERE id=? AND konto=?", Teraz, kto.Nazwa, e.T("powod", 200), urz, konto);
				b.W("DELETE FROM sesje WHERE konto=? AND urzadzenie=?", konto, urz);
			}
			else
			{
				b.W("UPDATE urzadzenia SET odlaczono=NULL, odlaczyl=NULL, powod=NULL WHERE id=? AND konto=?", urz, konto);
			}
			r.Hist(kto.Sztab, kto, odlacz ? "odłączenie urządzenia" : "ponowne dopuszczenie urządzenia", konto, Rdzen.Nazwa(k), "wykonano", wiersz.S("nazwa"));
			Wiersz wiersz2 = b.Jeden("SELECT id FROM operacje WHERE sztab=? AND stan<>'zakończona'", kto.Sztab);
			if (wiersz2 != null)
			{
				r.Dz(wiersz2.S("id"), "łączność", $"{(odlacz ? "Odłączono od operacji" : "Ponownie dopuszczono")} urządzenie „{wiersz.S("nazwa")}” ({Rdzen.Nazwa(k)})", kto.Nazwa);
			}
			r.Zmiana(kto.Sztab);
			return new
			{
				ok = true
			};
		});
	}
}
