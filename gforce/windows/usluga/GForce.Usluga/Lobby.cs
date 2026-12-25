using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace GForce.Usluga;

public sealed class Lobby(Rdzen r, Dowodzenie d)
{
	private readonly Baza b = r.B;

	private static readonly JsonSerializerOptions J = new JsonSerializerOptions(JsonSerializerDefaults.Web);

	private static long T => Rdzen.Teraz;

	private static void Dow(Kto k)
	{
		if (!k.Dowodzi)
		{
			throw new Blad(403, "Tę czynność wykonuje sztabowiec lub administrator.");
		}
	}

	private object Ok(Kto k, object o = null)
	{
		r.Zmiana(k.Sztab);
		return o ?? new
		{
			ok = true
		};
	}

	private static IEnumerable<JsonElement> Lista(JsonElement e, string n, int max)
	{
		JsonElement.ArrayEnumerator arrayEnumerator;
		if (!e.TryGetProperty(n, out var value) || value.ValueKind != JsonValueKind.Array)
		{
			arrayEnumerator = default;
		}
		else
		{
			if (value.GetArrayLength() > max)
			{
				throw new Blad(400, $"Scenariusz może mieć do {max} pozycji na liście.");
			}
			arrayEnumerator = value.EnumerateArray();
		}
		return arrayEnumerator;
	}

	private static int I(JsonElement e, string n, int min, int max, int dom)
	{
		return (int)Math.Clamp(e.L(n) ?? ((double)dom), min, max);
	}

	public object Zapisz(Kto k, string id, JsonElement e)
	{
		Dow(k);
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		if (e.TryGetProperty("rozkaz", out var value))
		{
			string[] rozkaz = Dowodzenie.Rozkaz;
			foreach (string text in rozkaz)
			{
				dictionary[text] = value.T(text, 3000, wymagane: false, null, wiele: true);
			}
		}
		string tytul = e.T("tytul", 60, wymagane: true, "tytuł scenariusza");
		string dane = JsonSerializer.Serialize(new
		{
			tytul = tytul,
			kryptonim = e.T("kryptonim", 40, wymagane: true, "kryptonim"),
			podtytul = e.T("podtytul", 100),
			limit = I(e, "limit", 5, 2880, 60),
			promien = I(e, "promien", 100, 100000, 1000),
			ludzie = e.T("ludzie", 80),
			trudnosc = e.T("trudnosc", 20),
			fabula = e.T("fabula", 4000, wymagane: true, "opis sytuacji", wiele: true),
			przygotowanie = e.T("przygotowanie", 4000, wymagane: false, null, wiele: true),
			rozkaz = dictionary,
			zadania = (from x in Lista(e, "zadania", 40)
				select new
				{
					tekst = x.T("tekst", 300, wymagane: true, "treść zadania"),
					pkt = I(x, "pkt", 0, 1000, 0)
				}).ToList(),
			wydarzenia = (from x in Lista(e, "wydarzenia", 40)
				select new
				{
					min = I(x, "min", 0, 2880, 0),
					tekst = x.T("tekst", 500, wymagane: true, "treść wydarzenia"),
					falszywe = x.Tak("falszywe")
				}).ToList(),
			punkty = (from x in Lista(e, "punkty", 60)
				select new
				{
					rodzaj = x.Z("rodzaj", "rodzaj punktu", Dowodzenie.Punkty),
					nazwa = x.T("nazwa", 60, wymagane: true, "nazwa punktu"),
					x = I(x, "x", -200000, 200000, 0),
					y = I(x, "y", -200000, 200000, 0)
				}).ToList(),
			obszary = (from x in Lista(e, "obszary", 40)
				select new
				{
					nazwa = x.T("nazwa", 60, wymagane: true, "nazwa obszaru"),
					rodzaj = x.Z("rodzaj", "rodzaj obszaru", "sektor", "zakaz"),
					k = Lista(x, "k", 400).Select((JsonElement v) =>
					{
						if (v.ValueKind != JsonValueKind.Number)
						{
							throw new Blad(400, "Błędny kształt obszaru.");
						}
						return (int)Math.Clamp(v.GetDouble(), -200000.0, 200000.0);
					}).ToList()
				} into x
				where x.k.Count >= 6 && x.k.Count % 2 == 0
				select x).ToList()
		}, J);
		return b.Tx(() =>
		{
			if (id == null)
			{
				if (b.Jeden("SELECT count(*) n FROM scenariusze WHERE sztab=?", k.Sztab).N("n") >= 100)
				{
					throw new Blad(409, "Osiągnięto limit 100 scenariuszy.");
				}
				id = Rdzen.Id();
				b.W("INSERT INTO scenariusze(id,sztab,dane,autor,zmiana) VALUES(?,?,?,?,?)", id, k.Sztab, dane, k.Nazwa, T);
				r.Hist(k.Sztab, k, "nowy scenariusz", null, tytul, "wykonano");
			}
			else if (b.W("UPDATE scenariusze SET dane=?, autor=?, zmiana=? WHERE id=? AND sztab=?", dane, k.Nazwa, T, id, k.Sztab) != 1)
			{
				throw new Blad(404, "Nie ma takiego scenariusza.");
			}
			return Ok(k, new { id });
		});
	}

	public object Usun(Kto k, string id)
	{
		Dow(k);
		if (b.W("DELETE FROM scenariusze WHERE id=? AND sztab=?", id, k.Sztab) != 1)
		{
			throw new Blad(404, "Nie ma takiego scenariusza.");
		}
		r.Hist(k.Sztab, k, "usunięcie scenariusza", null, id, "wykonano");
		return Ok(k);
	}

	private static bool Dla(string dk, string jedn)
	{
		if (!(dk == "wszyscy"))
		{
			return dk == "j:" + jedn;
		}
		return true;
	}

	public object Oglos(Kto k, string id, string co, JsonElement e)
	{
		return b.Tx(() =>
		{
			string text = (d.Biezaca(k.Sztab) ?? throw new Blad(409, "Najpierw załóż operację.")).S("id");
			if (id != null)
			{
				Wiersz wiersz = b.Jeden("SELECT * FROM ogloszenia WHERE id=? AND operacja=?", id, text) ?? throw new Blad(404, "Nie ma takiego ogłoszenia.");
				if (co == "usun")
				{
					Dow(k);
					b.W("DELETE FROM ogloszenia WHERE id=?", id);
					r.Dz(text, "ogłoszenie", "Usunięto: " + wiersz.S("tresc"), k.Nazwa);
					return Ok(k);
				}
				if (co != "odczyt")
				{
					throw new Blad(404, "Nieznana czynność.");
				}
				if (!Dla(wiersz.S("dokogo"), Moja(text, k)) && !k.Dowodzi)
				{
					throw new Blad(404, "Nie ma takiego ogłoszenia.");
				}
				b.W("INSERT OR IGNORE INTO odczyty(ogloszenie,konto,czas) VALUES(?,?,?)", id, k.Id, T);
				return Ok(k);
			}
			Dow(k);
			r.Hamuj("ogl:" + k.Id, 20, 60);
			string text2 = e.Z("rodzaj", "rodzaj ogłoszenia", "informacja", "ogłoszenie", "ważne");
			string text3 = e.T("tresc", 1000, wymagane: true, "treść ogłoszenia", wiele: true);
			string text4 = e.T("dokogo", 60);
			if (text4 != "wszyscy")
			{
				if (text4.StartsWith("j:"))
				{
					Baza baza = b;
					object[] array = new object[2];
					string text5 = text4;
					array[0] = text5.Substring(2, text5.Length - 2);
					array[1] = k.Sztab;
					if (baza.Jeden("SELECT 1 x FROM jednostki WHERE id=? AND sztab=?", array) != null)
					{
						goto IL_02ef;
					}
				}
				throw new Blad(400, "Wybierz, dla kogo jest ogłoszenie.");
			}
			goto IL_02ef;
			IL_02ef:
			id = Rdzen.Id();
			b.W("INSERT INTO ogloszenia(id,operacja,rodzaj,dokogo,tresc,autor,czas) VALUES(?,?,?,?,?,?,?)", id, text, text2, text4, text3, k.Id, T);
			r.Dz(text, "ogłoszenie", text2 + ": " + text3, k.Nazwa);
			return Ok(k, new { id });
		});
	}

	private string Moja(string op, Kto k)
	{
		return b.Jeden("SELECT jednostka FROM lobby WHERE operacja=? AND konto=?", op, k.Id)?.S("jednostka") ?? k.Jednostka;
	}

	public static object Widoczne(Baza b, string op, Kto k)
	{
		if (op == null)
		{
			return Array.Empty<object>();
		}
		string moja = b.Jeden("SELECT jednostka FROM lobby WHERE operacja=? AND konto=?", op, k.Id)?.S("jednostka") ?? k.Jednostka;
		return (from x in b.Q("SELECT * FROM ogloszenia WHERE operacja=? ORDER BY czas DESC LIMIT 50", op)
			where k.Dowodzi || Dla(x.S("dokogo"), moja)
			select x).Select((Wiersz x) =>
		{
			List<string> list = (from y in b.Q("SELECT konto FROM odczyty WHERE ogloszenie=?", x.S("id"))
				select y.S("konto")).ToList();
			return new
			{
				id = x.S("id"),
				rodzaj = x.S("rodzaj"),
				dokogo = x.S("dokogo"),
				tresc = x.S("tresc"),
				autor = x.S("autor"),
				czas = x.N("czas"),
				odczytane = list.Contains(k.Id),
				odczyty = (k.Dowodzi ? list : new List<string>())
			};
		}).ToList();
	}

	private Wiersz Plan(Kto k)
	{
		Wiersz wiersz = d.Biezaca(k.Sztab);
		if (wiersz == null || wiersz.S("stan") != "planowana")
		{
			throw new Blad(409, (wiersz == null) ? "Najpierw załóż operację albo wczytaj scenariusz." : "Operacja już trwa.");
		}
		return wiersz;
	}

	private Wiersz Otwarte(Kto k)
	{
		Wiersz wiersz = Plan(k);
		if (wiersz["lobby"] == null)
		{
			throw new Blad(409, "Lobby jest zamknięte.");
		}
		return wiersz;
	}

	private string Jedn(Kto k, JsonElement e)
	{
		string text = e.T("jednostka", 40);
		if (text == "")
		{
			return null;
		}
		return b.Jeden("SELECT id FROM jednostki WHERE id=? AND sztab=?", text, k.Sztab)?.S("id") ?? throw new Blad(404, "Nie ma takiej formacji.");
	}

	private void Wpis(Wiersz o, Kto k, string t)
	{
		r.Dz(o.S("id"), "lobby", t, k.Nazwa);
	}

	public object Rob(Kto k, string co, JsonElement e)
	{
		return b.Tx(() =>
		{
			switch (co)
			{
			case "otworz":
			{
				Dow(k);
				Wiersz wiersz4 = Plan(k);
				if (wiersz4["lobby"] != null)
				{
					throw new Blad(409, "Lobby jest już otwarte.");
				}
				b.W("UPDATE operacje SET lobby=? WHERE id=?", T, wiersz4.S("id"));
				Dopisz(wiersz4.S("id"), k.Id, b.Jeden("SELECT jednostka FROM konta WHERE id=?", k.Id).S("jednostka"));
				Wpis(wiersz4, k, "Otwarto lobby");
				return Ok(k);
			}
			case "zamknij":
			{
				Dow(k);
				Wiersz wiersz5 = Otwarte(k);
				b.W("UPDATE operacje SET lobby=NULL, odliczanie=NULL WHERE id=?", wiersz5.S("id"));
				b.W("DELETE FROM lobby WHERE operacja=?", wiersz5.S("id"));
				Wpis(wiersz5, k, "Zamknięto lobby");
				return Ok(k);
			}
			case "dolacz":
			{
				Wiersz wiersz7 = Otwarte(k);
				string j = b.Jeden("SELECT jednostka FROM konta WHERE id=?", k.Id).S("jednostka") ?? Jedn(k, e);
				bool flag = Osoba(wiersz7, k.Id) != null;
				Dopisz(wiersz7.S("id"), k.Id, j);
				if (!flag)
				{
					Wpis(wiersz7, k, "Dołącza do lobby: " + k.Nazwa);
				}
				return Ok(k);
			}
			case "wyjdz":
			{
				Wiersz wiersz6 = Otwarte(k);
				b.W("DELETE FROM lobby WHERE operacja=? AND konto=?", wiersz6.S("id"), k.Id);
				Stop(wiersz6);
				return Ok(k);
			}
			case "gotowy":
			{
				Wiersz wiersz8 = Otwarte(k);
				if (Osoba(wiersz8, k.Id) == null)
				{
					throw new Blad(409, "Najpierw dołącz do lobby.");
				}
				bool flag2 = e.Tak("gotowy");
				b.W("UPDATE lobby SET gotowy=? WHERE operacja=? AND konto=?", flag2 ? 1 : 0, wiersz8.S("id"), k.Id);
				if (!flag2)
				{
					Stop(wiersz8);
				}
				return Ok(k);
			}
			case "przydziel":
			{
				Dow(k);
				Wiersz wiersz3 = Otwarte(k);
				string text = e.T("konto", 40);
				if (Osoba(wiersz3, text) == null)
				{
					throw new Blad(404, "Tej osoby nie ma w lobby.");
				}
				b.W("UPDATE lobby SET jednostka=? WHERE operacja=? AND konto=?", Jedn(k, e), wiersz3.S("id"), text);
				return Ok(k);
			}
			case "wypros":
			{
				Dow(k);
				Wiersz wiersz2 = Otwarte(k);
				b.W("DELETE FROM lobby WHERE operacja=? AND konto=?", wiersz2.S("id"), e.T("konto", 40));
				return Ok(k);
			}
			case "odliczanie":
			{
				Dow(k);
				Wiersz wiersz = Otwarte(k);
				double? num = e.L("sekundy");
				if (!num.HasValue)
				{
					Stop(wiersz);
					return Ok(k);
				}
				double valueOrDefault = num.GetValueOrDefault();
				List<string> list = d.Braki(wiersz);
				if (list.Count > 0)
				{
					throw new Blad(409, "Operacja nie jest jeszcze gotowa: " + list[0], new
					{
						braki = list
					});
				}
				int num2 = (int)b.Jeden("SELECT count(*) n FROM lobby WHERE operacja=? AND gotowy=0", wiersz.S("id")).N("n");
				if (num2 > 0 && !e.Tak("mimo"))
				{
					throw new Blad(409, $"Nie wszyscy zgłosili gotowość. Brakuje: {num2}.", new
					{
						niegotowi = num2
					});
				}
				b.W("UPDATE operacje SET odliczanie=?, odliczakto=? WHERE id=?", T + (long)Math.Clamp(valueOrDefault, 5.0, 3600.0) * 1000, k.Id, wiersz.S("id"));
				Wpis(wiersz, k, $"Odliczanie do startu: {(int)Math.Clamp(valueOrDefault, 5.0, 3600.0)} s");
				return Ok(k);
			}
			default:
				throw new Blad(404, "Nieznana czynność.");
			}
		});
	}

	private Wiersz Osoba(Wiersz o, string id)
	{
		return b.Jeden("SELECT * FROM lobby WHERE operacja=? AND konto=?", o.S("id"), id);
	}

	private void Dopisz(string op, string konto, string j)
	{
		b.W("INSERT INTO lobby(operacja,konto,jednostka,gotowy,czas) VALUES(?,?,?,0,?) ON CONFLICT(operacja,konto) DO UPDATE SET jednostka=excluded.jednostka", op, konto, j, T);
	}

	private void Stop(Wiersz o)
	{
		b.W("UPDATE operacje SET odliczanie=NULL WHERE id=?", o.S("id"));
	}

	public void Tyknij()
	{
		foreach (Wiersz item in b.Q("SELECT id, odliczakto FROM operacje WHERE stan='planowana' AND odliczanie IS NOT NULL AND odliczanie<=?", T))
		{
			try
			{
				Wiersz wiersz = b.Jeden("SELECT * FROM konta WHERE id=? AND stan='aktywne' AND rola<>'uczestnik'", item.S("odliczakto"));
				if (wiersz == null)
				{
					throw new Blad(403, "brak dowódcy");
				}
				d.Rozpocznij(r.Jako(wiersz));
			}
			catch (Blad blad)
			{
				b.W("UPDATE operacje SET odliczanie=NULL WHERE id=?", item.S("id"));
				r.Dz(item.S("id"), "lobby", "Odliczanie przerwane: " + blad.Message, "serwer");
				r.Zmiana(b.Jeden("SELECT sztab FROM operacje WHERE id=?", item.S("id")).S("sztab"));
			}
		}
	}
}
