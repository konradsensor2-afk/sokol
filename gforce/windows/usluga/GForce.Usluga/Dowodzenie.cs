using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GForce.Usluga;

public sealed class Dowodzenie(Rdzen r)
{
	public sealed class Misja
	{
		public string Nazwa { get; set; }

		public int Limit { get; set; }

		public List<Zad> Zadania { get; set; } = new List<Zad>();

		public List<Wyd> Wydarzenia { get; set; } = new List<Wyd>();
	}

	public sealed class Zad
	{
		public string Id { get; set; }

		public string Tekst { get; set; }

		public int Pkt { get; set; }

		public string Stan { get; set; } = "otwarte";

		public string Kto { get; set; }

		public long Czas { get; set; }
	}

	public sealed class Wyd
	{
		public int Min { get; set; }

		public string Tekst { get; set; }

		public bool Falszywe { get; set; }

		public long Podano { get; set; }
	}

	private readonly Baza b = r.B;

	public static readonly string[] Szczeble = new string[6] { "sztab", "sekcja", "druzyna", "pluton", "kompania", "batalion" };

	public static readonly string[] Typy = new string[12]
	{
		"dowodzenie", "poszukiwawcza", "piechota", "rozpoznanie", "medyczna", "inzynieryjna", "lacznosc", "logistyka", "k9", "bsp",
		"porzadkowa", "ratownicza"
	};

	private static readonly string[] Gotowosc = new string[4] { "zielony", "zolty", "czerwony", "czarny" };

	private static readonly string[] Zadania = new string[7] { "gotowość", "w drodze", "na pozycji", "działa", "odwód", "odpoczynek", "powrót" };

	public static readonly string[] Punkty = new string[14]
	{
		"sd", "zbiorka", "medyczny", "ladowisko", "zaopatrzenie", "obserwacja", "kontrolny", "ostatni", "zagrozenie", "punkt",
		"slad", "k9", "przeszkoda", "sluzba"
	};

	private static readonly string[] Rodzaje = new string[6] { "poszukiwanie osoby", "ratownictwo", "zabezpieczenie", "klęska żywiołowa", "ćwiczenie", "inna" };

	public static readonly string[] Rozkaz = new string[16]
	{
		"sytuacja", "osoba", "silywlasne", "zadanie", "zamiar", "wykonanie", "koordynacja", "zabezpieczenie", "medyczne", "dowodzenie",
		"lacznosc", "pierwotna", "zapasowa", "awaryjna", "ostateczna", "sygnaly"
	};

	private static readonly JsonSerializerOptions JM = new JsonSerializerOptions(JsonSerializerDefaults.Web);

	private static readonly Dictionary<string, string[]> Formularze = new Dictionary<string, string[]>
	{
		["SITREP"] = new string[4] { "sytuacja", "dzialania", "potrzeby", "zamiar" },
		["SALUTE"] = new string[6] { "ile", "dzialanie", "miejsce", "kto", "czas", "wyposazenie" },
		["MEDEVAC"] = new string[9] { "l1", "l2", "l3", "l4", "l5", "l6", "l7", "l8", "l9" },
		["LOGSTAT"] = new string[6] { "woda", "zywnosc", "paliwo", "baterie", "medyczne", "potrzeby" }
	};

	private static long T => Rdzen.Teraz;

	private static void Dow(Kto k)
	{
		if (!k.Dowodzi)
		{
			throw new Blad(403, "Tę czynność wykonuje sztabowiec lub administrator.");
		}
	}

	private Wiersz Jedn(Kto k, string id)
	{
		return b.Jeden("SELECT * FROM jednostki WHERE id=? AND sztab=?", id, k.Sztab) ?? throw new Blad(404, "Nie ma takiej formacji.");
	}

	public Wiersz Biezaca(string sztab)
	{
		return b.Jeden("SELECT * FROM operacje WHERE sztab=? AND stan<>'zakończona'", sztab);
	}

	private Wiersz Trwa(Kto k, bool planowana = false)
	{
		Wiersz wiersz = Biezaca(k.Sztab);
		if (wiersz == null || (!planowana && wiersz.S("stan") != "trwa"))
		{
			throw new Blad(409, "Najpierw załóż i rozpocznij operację.");
		}
		return wiersz;
	}

	private object Ok(Kto k, object o = null)
	{
		r.Zmiana(k.Sztab);
		return o ?? new
		{
			ok = true
		};
	}

	private static string DTG(long t)
	{
		return DateTimeOffset.FromUnixTimeMilliseconds(t).ToLocalTime().ToString("dd.MM.yyyy HH:mm");
	}

	public static string Kod(string rodzaj, long numer)
	{
		return $"{((rodzaj == "komunikat") ? "KOMUNIKAT" : rodzaj)} {numer:000}";
	}

	public static string Rodz(string k)
	{
		return k switch
		{
			"OPORD" => "Rozkaz operacyjny", 
			"FRAGO" => "Rozkaz", 
			"WARNO" => "Zapowiedź", 
			"SITREP" => "Sytuacja", 
			"SALUTE" => "Obserwacja", 
			"MEDEVAC" => "Ewakuacja medyczna", 
			"LOGSTAT" => "Zaopatrzenie", 
			"RAPORT" => "Raport", 
			"NFC" => "Znacznik NFC", 
			"komunikat" => "Komunikat", 
			_ => k, 
		};
	}

	public object ZapiszJednostke(Kto k, string id, JsonElement e)
	{
		Dow(k);
		return b.Tx(() =>
		{
			Wiersz wiersz = ((id == null) ? null : Jedn(k, id));
			string text = (e.Jest("nad") ? e.T("nad", 40) : wiersz?.S("nad"));
			if (text == "")
			{
				text = null;
			}
			string text2 = e.T("nazwa", 60, wymagane: true, "nazwa formacji");
			string text3 = e.T("znak", 20);
			string text4 = (e.Jest("kolor") ? e.T("kolor", 7).ToUpperInvariant() : (wiersz?.S("kolor") ?? "#7FE04A"));
			string text5 = wiersz?.S("szczebel") ?? "druzyna";
			string text6 = wiersz?.S("typ") ?? "poszukiwawcza";
			string text7 = e.T("dowodca", 40);
			int num = (int)Math.Clamp(e.L("etat").GetValueOrDefault(), 0.0, 5000.0);
			if (!Regex.IsMatch(text4, "^#[0-9A-F]{6}$"))
			{
				throw new Blad(400, "Wybierz kolor formacji.");
			}
			if (b.Jeden("SELECT 1 x FROM jednostki WHERE sztab=? AND nazwa=? COLLATE NOCASE AND id<>?", k.Sztab, text2, id ?? "") != null)
			{
				throw new Blad(409, "Formacja o tej nazwie już istnieje.");
			}
			if (text7 != "" && b.Jeden("SELECT 1 x FROM konta WHERE id=? AND sztab=?", text7, k.Sztab) == null)
			{
				throw new Blad(404, "Nie ma takiej osoby.");
			}
			for (string text8 = text; text8 != null; text8 = Jedn(k, text8).S("nad"))
			{
				if (text8 == id)
				{
					throw new Blad(409, "Formacja nie może podlegać sama sobie.");
				}
			}
			if (id == null)
			{
				if (b.Jeden("SELECT count(*) n FROM jednostki WHERE sztab=?", k.Sztab).N("n") >= 300)
				{
					throw new Blad(409, "Osiągnięto limit 300 formacji.");
				}
				id = Rdzen.Id();
				b.W("INSERT INTO jednostki(id,sztab,nad,nazwa,znak,szczebel,typ,dowodca,etat,stan,kolej,zmiana,kolor) VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?)", id, k.Sztab, text, text2, text3, text5, text6, (text7 == "") ? null : text7, num, num, (int)b.Jeden("SELECT count(*) n FROM jednostki WHERE sztab=?", k.Sztab).N("n"), T, text4);
				r.Hist(k.Sztab, k, "utworzenie formacji", null, text2, "wykonano");
			}
			else
			{
				if (text != null)
				{
					Jedn(k, text);
				}
				b.W("UPDATE jednostki SET nad=?, nazwa=?, znak=?, kolor=?, dowodca=?, etat=?, zmiana=? WHERE id=?", text, text2, text3, text4, (text7 == "") ? null : text7, num, T, id);
				r.Hist(k.Sztab, k, "zmiana formacji", null, text2, "wykonano");
			}
			return Ok(k, new { id });
		});
	}

	public object UsunJednostke(Kto k, string id)
	{
		Dow(k);
		return b.Tx(() =>
		{
			Wiersz wiersz = Jedn(k, id);
			b.W("UPDATE jednostki SET nad=? WHERE nad=?", wiersz.S("nad"), id);
			b.W("UPDATE konta SET jednostka=NULL WHERE jednostka=?", id);
			b.W("UPDATE obszary SET jednostka=NULL WHERE jednostka=?", id);
			b.W("DELETE FROM jednostki WHERE id=?", id);
			r.Hist(k.Sztab, k, "usunięcie formacji", null, wiersz.S("nazwa"), "wykonano");
			return Ok(k);
		});
	}

	public object StanJednostki(Kto k, string id, JsonElement e)
	{
		if (!k.Dowodzi && k.Jednostka != id)
		{
			throw new Blad(403, "Stan zmienia dowódca albo członek tej formacji.");
		}
		return b.Tx(() =>
		{
			Wiersz w = Jedn(k, id);
			List<string> op = new List<string>();
			U("gotowosc", "gotowość", Gotowosc);
			U("zadanie", "stan zadania", Zadania);
			U("woda", "woda", Gotowosc);
			U("zywnosc", "żywność", Gotowosc);
			U("paliwo", "paliwo", Gotowosc);
			U("baterie", "baterie", Gotowosc);
			U("medyczne", "środki medyczne", Gotowosc);
			double? num = e.L("stan");
			if (num.HasValue)
			{
				int num2 = (int)Math.Clamp(num.GetValueOrDefault(), 0.0, 5000.0);
				if (num2 != w.N("stan"))
				{
					b.W("UPDATE jednostki SET stan=? WHERE id=?", num2, id);
					op.Add($"stan osobowy: {num2} z {w.N("etat")}");
				}
			}
			if (e.Jest("uwagi"))
			{
				string text = e.T("uwagi", 300);
				if (text != w.S("uwagi"))
				{
					b.W("UPDATE jednostki SET uwagi=? WHERE id=?", text, id);
					op.Add("uwagi: " + text);
				}
			}
			if (op.Count == 0)
			{
				return new
				{
					ok = true
				};
			}
			b.W("UPDATE jednostki SET zmiana=? WHERE id=?", T, id);
			Wiersz wiersz = Biezaca(k.Sztab);
			if (wiersz != null)
			{
				r.Dz(wiersz.S("id"), "jednostka", w.S("nazwa") + ": " + string.Join(", ", op), k.Nazwa, w.D("lat"), w.D("lon"));
			}
			return Ok(k);
			void U(string pole, string opis, string[] z)
			{
				if (e.Jest(pole))
				{
					string text2 = e.Z(pole, opis, z);
					if (!(text2 == w.S(pole)))
					{
						b.W("UPDATE jednostki SET " + pole + "=? WHERE id=?", text2, id);
						op.Add(opis + ": " + text2.Replace("zolty", "żółty"));
					}
				}
			}
		});
	}

	public object Polozenie(Kto k, string id, JsonElement e)
	{
		Dow(k);
		Wiersz o = Trwa(k, planowana: true);
		return b.Tx(() =>
		{
			Wiersz wiersz = Jedn(k, id);
			if (e.Tak("usun"))
			{
				b.W("UPDATE jednostki SET lat=NULL, lon=NULL, zmiana=? WHERE id=?", T, id);
				return Ok(k);
			}
			var (num, num2) = e.Wsp();
			b.W("UPDATE jednostki SET lat=?, lon=?, zmiana=? WHERE id=?", num, num2, T, id);
			r.Dz(o.S("id"), "rozstawienie", wiersz.S("nazwa") + ": nowe położenie", k.Nazwa, num, num2);
			return Ok(k);
		});
	}

	public object ZapiszOperacje(Kto k, JsonElement e)
	{
		Dow(k);
		return b.Tx(() =>
		{
			Wiersz wiersz = Biezaca(k.Sztab);
			string text = e.T("kryptonim", 40, wymagane: true, "kryptonim operacji");
			string text2 = e.Z("rodzaj", "rodzaj operacji", Rodzaje);
			string text3 = e.T("miejsce", 80);
			int num = (int)Math.Clamp(e.L("promien") ?? 2000.0, 100.0, 100000.0);
			double? num2 = null;
			double? num3 = null;
			if (e.Jest("lat"))
			{
				(double, double) tuple = e.Wsp();
				double? num4 = tuple.Item1;
				double? num5 = tuple.Item2;
				num2 = num4;
				num3 = num5;
			}
			Dictionary<string, string> dictionary = new Dictionary<string, string>();
			if (e.TryGetProperty("rozkaz", out var value))
			{
				string[] rozkaz = Rozkaz;
				foreach (string text4 in rozkaz)
				{
					dictionary[text4] = value.T(text4, 3000, wymagane: false, null, wiele: true);
				}
			}
			string text5 = JsonSerializer.Serialize(dictionary);
			string text6 = CzytajMisje(e);
			if (wiersz == null)
			{
				string text7 = Rdzen.Id();
				b.W("INSERT INTO operacje(id,sztab,kryptonim,rodzaj,stan,miejsce,lat,lon,promien,rozkaz,misja,utworzono,autor) VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?)", text7, k.Sztab, text, text2, "planowana", text3, num2, num3, num, text5, text6, T, k.Nazwa);
				b.W("UPDATE jednostki SET lat=NULL, lon=NULL, zadanie='gotowość' WHERE sztab=?", k.Sztab);
				r.Dz(text7, "operacja", "Założono operację " + text, k.Nazwa, num2, num3);
				r.Hist(k.Sztab, k, "założenie operacji", null, text, "wykonano");
				return Ok(k, new
				{
					id = text7
				});
			}
			b.W("UPDATE operacje SET kryptonim=?, rodzaj=?, miejsce=?, lat=?, lon=?, promien=?, rozkaz=? WHERE id=?", text, text2, text3, num2, num3, num, text5, wiersz.S("id"));
			if (text6 != null && wiersz.S("stan") == "planowana")
			{
				b.W("UPDATE operacje SET misja=? WHERE id=?", text6, wiersz.S("id"));
			}
			if (wiersz.S("stan") == "trwa")
			{
				r.Dz(wiersz.S("id"), "operacja", "Zmieniono dane operacji lub rozkaz operacyjny", k.Nazwa, num2, num3);
			}
			return Ok(k, new
			{
				id = wiersz.S("id")
			});
		});
	}

	private static string CzytajMisje(JsonElement e)
	{
		if (!e.TryGetProperty("misja", out var m) || m.ValueKind != JsonValueKind.Object)
		{
			return null;
		}
		Misja misja = new Misja
		{
			Nazwa = m.T("nazwa", 60, wymagane: true, "nazwa misji"),
			Limit = (int)Math.Clamp(m.L("limit") ?? 60.0, 5.0, 2880.0)
		};
		foreach (JsonElement item in Lista("zadania"))
		{
			misja.Zadania.Add(new Zad
			{
				Id = Rdzen.Id(),
				Tekst = item.T("tekst", 300, wymagane: true, "treść zadania"),
				Pkt = (int)Math.Clamp(item.L("pkt").GetValueOrDefault(), 0.0, 1000.0)
			});
		}
		foreach (JsonElement item2 in Lista("wydarzenia"))
		{
			misja.Wydarzenia.Add(new Wyd
			{
				Min = (int)Math.Clamp(item2.L("min").GetValueOrDefault(), 0.0, 2880.0),
				Tekst = item2.T("tekst", 500, wymagane: true, "treść wydarzenia"),
				Falszywe = item2.Tak("falszywe")
			});
		}
		misja.Wydarzenia.Sort((Wyd a, Wyd b) => a.Min.CompareTo(b.Min));
		return JsonSerializer.Serialize(misja, JM);
		IEnumerable<JsonElement> Lista(string n)
		{
			JsonElement.ArrayEnumerator arrayEnumerator;
			if (!m.TryGetProperty(n, out var value) || value.ValueKind != JsonValueKind.Array)
			{
				arrayEnumerator = default;
			}
			else
			{
				if (value.GetArrayLength() > 40)
				{
					throw new Blad(400, "Misja może mieć do 40 pozycji.");
				}
				arrayEnumerator = value.EnumerateArray();
			}
			return arrayEnumerator;
		}
	}

	private void Zegar(Wiersz o)
	{
		string text = o?.S("misja");
		if (text == null || o.S("stan") != "trwa")
		{
			return;
		}
		Misja misja = JsonSerializer.Deserialize<Misja>(text, JM);
		double min = (double)(T - o.N("start")) / 60000.0;
		bool flag = false;
		foreach (Wyd item in misja.Wydarzenia.Where((Wyd w) => w.Podano == 0L && (double)w.Min <= min))
		{
			item.Podano = T;
			flag = true;
			r.Dz(o.S("id"), "wydarzenie", item.Tekst, "kierownik ćwiczenia");
		}
		if (flag)
		{
			o["misja"] = JsonSerializer.Serialize(misja, JM);
			b.W("UPDATE operacje SET misja=? WHERE id=?", o["misja"], o.S("id"));
			r.Zmiana(o.S("sztab"));
		}
	}

	public void Tyknij()
	{
		foreach (Wiersz o in b.Q("SELECT * FROM operacje WHERE stan='trwa' AND misja IS NOT NULL"))
		{
			b.Tx(() =>
			{
				Zegar(b.Jeden("SELECT * FROM operacje WHERE id=?", o.S("id")));
				return 0;
			});
		}
	}

	public object Zadanie(Kto k, JsonElement e)
	{
		Dow(k);
		string st = e.Z("stan", "stan zadania", "otwarte", "wykonane", "niewykonane");
		string id = e.T("id", 40);
		return b.Tx(() =>
		{
			Wiersz wiersz = Trwa(k);
			Misja misja = JsonSerializer.Deserialize<Misja>(wiersz.S("misja") ?? throw new Blad(409, "Ta operacja nie jest misją."), JM);
			Zad zad = misja.Zadania.Find((Zad x) => x.Id == id) ?? throw new Blad(404, "Nie ma takiego zadania.");
			zad.Stan = st;
			zad.Kto = k.Nazwa;
			zad.Czas = T;
			b.W("UPDATE operacje SET misja=? WHERE id=?", JsonSerializer.Serialize(misja, JM), wiersz.S("id"));
			r.Dz(wiersz.S("id"), "misja", $"Zadanie {st}: {zad.Tekst} ({zad.Pkt} pkt)", k.Nazwa);
			return Ok(k);
		});
	}

	private static Wiersz DlaUczestnika(Wiersz o)
	{
		string text = o?.S("misja");
		if (text == null)
		{
			return o;
		}
		Misja misja = JsonSerializer.Deserialize<Misja>(text, JM);
		misja.Wydarzenia = (from w in misja.Wydarzenia
			where w.Podano > 0
			select new Wyd
			{
				Min = w.Min,
				Tekst = w.Tekst,
				Podano = w.Podano
			}).ToList();
		o["misja"] = JsonSerializer.Serialize(misja, JM);
		return o;
	}

	public List<string> Braki(Wiersz o)
	{
		List<string> list = new List<string>();
		string text = o.S("id");
		JsonElement e;
		using (JsonDocument jsonDocument = JsonDocument.Parse(o.S("rozkaz")))
		{
			e = jsonDocument.RootElement.Clone();
		}
		if (!o.D("lat").HasValue)
		{
			list.Add("Wpisz współrzędne rejonu operacji.");
		}
		if (e.T("zadanie", 3000, wymagane: false, null, wiele: true).Length < 10)
		{
			list.Add("Napisz zadanie w rozkazie operacyjnym (kto, co, gdzie, kiedy, po co).");
		}
		if (e.T("pierwotna", 3000, wymagane: false, null, wiele: true) == "")
		{
			list.Add("Podaj podstawowy środek łączności.");
		}
		if (b.Jeden("SELECT 1 x FROM punkty WHERE operacja=? AND rodzaj='sd'", text) == null)
		{
			list.Add("Ustaw na mapie stanowisko dowodzenia.");
		}
		if (b.Jeden("SELECT 1 x FROM punkty WHERE operacja=? AND rodzaj='zbiorka'", text) == null)
		{
			list.Add("Ustaw na mapie punkt zbiórki.");
		}
		if (b.Jeden("SELECT 1 x FROM jednostki WHERE sztab=? AND lat IS NOT NULL", o.S("sztab")) == null)
		{
			list.Add("Rozstaw co najmniej jedną formację.");
		}
		return list;
	}

	public object Rozpocznij(Kto k)
	{
		Dow(k);
		return b.Tx(() =>
		{
			Wiersz wiersz = Trwa(k, planowana: true);
			if (wiersz.S("stan") == "trwa")
			{
				throw new Blad(409, "Ta operacja już trwa.");
			}
			List<string> list = Braki(wiersz);
			if (list.Count > 0)
			{
				throw new Blad(409, "Nie można jeszcze rozpocząć operacji.", new
				{
					braki = list
				});
			}
			b.W("UPDATE operacje SET stan='trwa', start=?, odliczanie=NULL WHERE id=?", T, wiersz.S("id"));
			foreach (Wiersz item in b.Q("SELECT l.konto, l.jednostka FROM lobby l JOIN konta k ON k.id=l.konto WHERE l.operacja=? AND l.jednostka IS NOT NULL AND coalesce(k.jednostka,'')<>l.jednostka", wiersz.S("id")))
			{
				if (b.W("UPDATE konta SET jednostka=?, wersja=wersja+1 WHERE id=? AND EXISTS(SELECT 1 FROM jednostki WHERE id=?)", item.S("jednostka"), item.S("konto"), item.S("jednostka")) == 1)
				{
					r.Hist(k.Sztab, k, "przydział z lobby", item.S("konto"), Rdzen.Nazwa(b.Jeden("SELECT * FROM konta WHERE id=?", item.S("konto"))), "wykonano", b.Jeden("SELECT nazwa FROM jednostki WHERE id=?", item.S("jednostka")).S("nazwa"));
				}
			}
			r.Dz(wiersz.S("id"), "operacja", "Rozpoczęto operację " + wiersz.S("kryptonim"), k.Nazwa, wiersz.D("lat"), wiersz.D("lon"));
			r.Hist(k.Sztab, k, "rozpoczęcie operacji", null, wiersz.S("kryptonim"), "wykonano");
			return Ok(k);
		});
	}

	public object Zakoncz(Kto k)
	{
		Dow(k);
		return b.Tx(() =>
		{
			Wiersz wiersz = Trwa(k, planowana: true);
			if (wiersz.S("stan") == "planowana" && b.Jeden("SELECT 1 x FROM rozkazy WHERE operacja=?", wiersz.S("id")) == null)
			{
				b.W("DELETE FROM operacje WHERE id=?", wiersz.S("id"));
				r.Hist(k.Sztab, k, "porzucenie planu operacji", null, wiersz.S("kryptonim"), "wykonano");
				return Ok(k);
			}
			r.Dz(wiersz.S("id"), "operacja", "Zakończono operację " + wiersz.S("kryptonim"), k.Nazwa);
			b.W("UPDATE operacje SET stan='zakończona', koniec=? WHERE id=?", T, wiersz.S("id"));
			b.W("UPDATE jednostki SET zadanie='gotowość', lat=NULL, lon=NULL WHERE sztab=?", k.Sztab);
			r.Hist(k.Sztab, k, "zakończenie operacji", null, wiersz.S("kryptonim"), "wykonano");
			return Ok(k);
		});
	}

	public object Punkt(Kto k, JsonElement e)
	{
		Dow(k);
		Wiersz o = Trwa(k, planowana: true);
		(double, double) tuple = e.Wsp();
		double a = tuple.Item1;
		double l = tuple.Item2;
		string rodz = e.Z("rodzaj", "rodzaj punktu", Punkty);
		string n = e.T("nazwa", 40, wymagane: true, "nazwa punktu");
		return b.Tx(() =>
		{
			if (b.Jeden("SELECT count(*) n FROM punkty WHERE operacja=?", o.S("id")).N("n") >= 300)
			{
				throw new Blad(409, "Osiągnięto limit 300 punktów.");
			}
			if (rodz == "sd")
			{
				b.W("DELETE FROM punkty WHERE operacja=? AND rodzaj='sd'", o.S("id"));
			}
			string text = Rdzen.Id();
			b.W("INSERT INTO punkty(id,operacja,rodzaj,nazwa,lat,lon,czas) VALUES(?,?,?,?,?,?,?)", text, o.S("id"), rodz, n, a, l, T);
			r.Dz(o.S("id"), "rozstawienie", "Punkt: " + n, k.Nazwa, a, l);
			return Ok(k, new
			{
				id = text
			});
		});
	}

	public object UsunPunkt(Kto k, string id)
	{
		Dow(k);
		Wiersz o = Trwa(k, planowana: true);
		return b.Tx(() =>
		{
			Wiersz wiersz = b.Jeden("SELECT * FROM punkty WHERE id=? AND operacja=?", id, o.S("id")) ?? throw new Blad(404, "Nie ma takiego punktu.");
			b.W("DELETE FROM punkty WHERE id=?", id);
			r.Dz(o.S("id"), "rozstawienie", "Usunięto punkt: " + wiersz.S("nazwa"), k.Nazwa);
			return Ok(k);
		});
	}

	public object Obszar(Kto k, JsonElement e)
	{
		Dow(k);
		Wiersz o = Trwa(k, planowana: true);
		string n = e.T("nazwa", 40, wymagane: true, "nazwa obszaru");
		string rodz = e.Z("rodzaj", "rodzaj obszaru", "sektor", "zakaz");
		string j = e.T("jednostka", 40);
		if (j != "")
		{
			Jedn(k, j);
		}
		bool flag = !e.TryGetProperty("ksztalt", out var value) || value.ValueKind != JsonValueKind.Array;
		if (!flag)
		{
			int arrayLength = value.GetArrayLength();
			flag = ((arrayLength < 3 || arrayLength > 200) ? true : false);
		}
		if (flag)
		{
			throw new Blad(400, "Obszar wymaga od 3 do 200 punktów.");
		}
		double[][] pts = (from x in value.EnumerateArray()
			select x.Wsp() into x
			select new double[2] { x.lat, x.lon }).ToArray();
		return b.Tx(() =>
		{
			string text = Rdzen.Id();
			b.W("INSERT INTO obszary(id,operacja,nazwa,rodzaj,ksztalt,jednostka,czas) VALUES(?,?,?,?,?,?,?)", text, o.S("id"), n, rodz, JsonSerializer.Serialize(pts), (j == "") ? null : j, T);
			r.Dz(o.S("id"), "rozstawienie", ((rodz == "sektor") ? "Sektor" : "Strefa zakazana") + ": " + n, k.Nazwa, pts.Average((double[] p) => p[0]), pts.Average((double[] p) => p[1]));
			return Ok(k, new
			{
				id = text
			});
		});
	}

	public object ZmienObszar(Kto k, string id, JsonElement e)
	{
		Dow(k);
		Wiersz o = Trwa(k, planowana: true);
		return b.Tx(() =>
		{
			Wiersz wiersz = b.Jeden("SELECT * FROM obszary WHERE id=? AND operacja=?", id, o.S("id")) ?? throw new Blad(404, "Nie ma takiego obszaru.");
			if (e.Tak("usun"))
			{
				b.W("DELETE FROM obszary WHERE id=?", id);
				r.Dz(o.S("id"), "rozstawienie", "Usunięto obszar: " + wiersz.S("nazwa"), k.Nazwa);
				return Ok(k);
			}
			string text = e.T("jednostka", 40);
			string text2 = ((text == "") ? "bez przydziału" : Jedn(k, text).S("nazwa"));
			b.W("UPDATE obszary SET jednostka=? WHERE id=?", (text == "") ? null : text, id);
			r.Dz(o.S("id"), "rozstawienie", wiersz.S("nazwa") + ": " + text2, k.Nazwa);
			return Ok(k);
		});
	}

	private HashSet<string> Podlegle(string sztab, string id)
	{
		List<Wiersz> list = b.Q("SELECT id, nad FROM jednostki WHERE sztab=?", sztab);
		HashSet<string> hashSet = new HashSet<string> { id };
		bool flag = true;
		while (flag)
		{
			flag = false;
			foreach (Wiersz item in list)
			{
				string text = item.S("nad");
				if (text != null && hashSet.Contains(text) && hashSet.Add(item.S("id")))
				{
					flag = true;
				}
			}
		}
		return hashSet;
	}

	public bool DlaMnie(string dokogo, string konto, string jedn, string sztab)
	{
		if (!(dokogo == "wszyscy") && !(dokogo == "k:" + konto))
		{
			if (dokogo.StartsWith("j:") && jedn != null)
			{
				return Podlegle(sztab, dokogo.Substring(2, dokogo.Length - 2)).Contains(jedn);
			}
			return false;
		}
		return true;
	}

	private string Adresat(Kto k, string d)
	{
		if (d == "wszyscy")
		{
			return "wszyscy";
		}
		if (d.StartsWith("j:"))
		{
			return Jedn(k, d.Substring(2, d.Length - 2)).S("nazwa");
		}
		if (d.StartsWith("k:"))
		{
			Baza baza = b;
			object[] array = new object[2];
			array[0] = d.Substring(2, d.Length - 2);
			array[1] = k.Sztab;
			Wiersz wiersz = baza.Jeden("SELECT * FROM konta WHERE id=? AND sztab=? AND stan='aktywne'", array);
			if (wiersz != null)
			{
				return Rdzen.Nazwa(wiersz);
			}
		}
		throw new Blad(400, "Wybierz, dla kogo jest rozkaz.");
	}

	public object NowyRozkaz(Kto k, JsonElement e)
	{
		Dow(k);
		Wiersz o = Trwa(k);
		string rodz = e.Z("rodzaj", "rodzaj rozkazu", "WARNO", "OPORD", "FRAGO", "komunikat");
		string pil = e.Z("pilnosc", "pilność", "rutynowy", "pilny", "natychmiast");
		string d = e.T("dokogo", 60);
		string tr = e.T("tresc", 2000, wymagane: true, "treść rozkazu", wiele: true);
		string ob = e.T("obszar", 40);
		string mi = e.T("miejsce", 80);
		double? rla = null;
		double? rlo = null;
		if (e.Jest("lat"))
		{
			(double, double) tuple = e.Wsp();
			rla = tuple.Item1;
			rlo = tuple.Item2;
		}
		return b.Tx(() =>
		{
			string value = Adresat(k, d);
			if (ob != "" && b.Jeden("SELECT 1 x FROM obszary WHERE id=? AND operacja=?", ob, o.S("id")) == null)
			{
				throw new Blad(404, "Nie ma takiego obszaru.");
			}
			string text = Rdzen.Id();
			long num = b.Jeden("SELECT coalesce(max(numer),0)+1 n FROM rozkazy WHERE operacja=?", o.S("id")).N("n");
			b.W("INSERT INTO rozkazy(id,operacja,numer,rodzaj,pilnosc,dokogo,tresc,obszar,autor,czas,lat,lon,miejsce) VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?)", text, o.S("id"), num, rodz, pil, d, tr, (ob == "") ? null : ob, k.Id, T, rla, rlo, mi);
			foreach (Wiersz item in b.Q("SELECT id, jednostka FROM konta WHERE sztab=? AND stan='aktywne' AND id<>?", k.Sztab, k.Id))
			{
				if (DlaMnie(d, item.S("id"), item.S("jednostka"), k.Sztab))
				{
					b.W("INSERT INTO odpowiedzi(rozkaz,konto,stan,czas) VALUES(?,?,?,?)", text, item.S("id"), "wysłany", T);
				}
			}
			Radio.Rozkaz(k.Sztab, d, $"ROZKAZ {Kod(rodz, num)} dla: {value}. {tr}" + ((rla.HasValue && rlo.HasValue) ? FormattableString.Invariant($" [{rla.Value:0.00000}, {rlo.Value:0.00000}]") : ""));
			r.Dz(o.S("id"), "rozkaz", $"{Kod(rodz, num)} dla: {value}. {((tr.Length > 90) ? (tr.Substring(0, 90) + "…") : tr).Replace('\n', ' ')}", k.Nazwa, rla, rlo);
			return Ok(k, new
			{
				id = text,
				numer = num
			});
		});
	}

	public RadioSztabu Radio;

	private Wiersz Rozk(Kto k, string id)
	{
		return b.Jeden("SELECT r.* FROM rozkazy r JOIN operacje o ON o.id=r.operacja WHERE r.id=? AND o.sztab=?", id, k.Sztab) ?? throw new Blad(404, "Nie ma takiego rozkazu.");
	}

	public object Odwolaj(Kto k, string id)
	{
		Dow(k);
		return b.Tx(() =>
		{
			Wiersz wiersz = Rozk(k, id);
			if (wiersz["odwolany"] != null)
			{
				throw new Blad(409, "Ten rozkaz jest już odwołany.");
			}
			b.W("UPDATE rozkazy SET odwolany=? WHERE id=?", T, id);
			Radio.Rozkaz(k.Sztab, wiersz.S("dokogo"), "ODWOŁANO rozkaz " + Kod(wiersz.S("rodzaj"), wiersz.N("numer")));
			r.Dz(wiersz.S("operacja"), "rozkaz", "Odwołano: " + Kod(wiersz.S("rodzaj"), wiersz.N("numer")), k.Nazwa);
			return Ok(k);
		});
	}

	public object Odpowiedz(Kto k, string id, JsonElement e)
	{
		string st = e.Z("stan", "odpowiedź", "przyjęty", "w toku", "wykonany", "odmowa");
		string p = e.T("powod", 300);
		string za = e.T("konto", 40);
		return b.Tx(() =>
		{
			Wiersz wiersz = Rozk(k, id);
			if (wiersz["odwolany"] != null)
			{
				throw new Blad(409, "Ten rozkaz został odwołany.");
			}
			string text = k.Id;
			string autor = k.Nazwa;
			if (za != "" && za != k.Id)
			{
				Dow(k);
				Wiersz k2 = b.Jeden("SELECT * FROM konta WHERE id=? AND sztab=?", za, k.Sztab) ?? throw new Blad(404, "Nie ma takiej osoby.");
				text = za;
				autor = Rdzen.Nazwa(k2) + " (przez radio)";
			}
			if (b.W("UPDATE odpowiedzi SET stan=?, powod=?, czas=? WHERE rozkaz=? AND konto=?", st, p, T, id, text) == 0)
			{
				throw new Blad(403, "Ten rozkaz nie jest skierowany do tej osoby.");
			}
			r.Dz(wiersz.S("operacja"), "rozkaz", Kod(wiersz.S("rodzaj"), wiersz.N("numer")) + ": " + ((st == "odmowa") ? ("nie może wykonać" + ((p == "") ? "" : (", " + p))) : st), autor);
			return Ok(k);
		});
	}

	public object Napisz(Kto k, JsonElement e)
	{
		Wiersz wiersz = Trwa(k, planowana: true);
		string text = e.T("kanal", 60);
		string text2 = e.T("tresc", 1000, wymagane: true, "treść", wiele: true);
		r.Hamuj("wiad:" + k.Id, 40, 60);
		if (text == "sztab")
		{
			Dow(k);
		}
		else if (!(text == "lobby"))
		{
			if (text.StartsWith("k:"))
			{
				string text3 = text;
				if (text3.Substring(2, text3.Length - 2) != k.Id)
				{
					Dow(k);
				}
				Baza baza = b;
				object[] array = new object[2];
				text3 = text;
				array[0] = text3.Substring(2, text3.Length - 2);
				array[1] = k.Sztab;
				if (baza.Jeden("SELECT 1 x FROM konta WHERE id=? AND sztab=?", array) == null)
				{
					throw new Blad(404, "Nie ma takiej osoby.");
				}
			}
			else if (text.StartsWith("j:"))
			{
				string text4 = text;
				Jedn(k, text4.Substring(2, text4.Length - 2));
				if (!k.Dowodzi)
				{
					string jednostka = k.Jednostka;
					text4 = text;
					if (jednostka != text4.Substring(2, text4.Length - 2))
					{
						throw new Blad(403, "To nie jest kanał Twojej jednostki.");
					}
				}
			}
			else if (text != "wszyscy")
			{
				throw new Blad(400, "Wybierz kanał.");
			}
		}
		b.W("INSERT INTO wiadomosci(id,operacja,kanal,autor,tresc,czas) VALUES(?,?,?,?,?,?)", Rdzen.Id(), wiersz.S("id"), text, k.Id, text2, T);
		return Ok(k);
	}

	public object Melduj(Kto k, JsonElement e)
	{
		Wiersz o = Trwa(k);
		string rodz = e.Z("rodzaj", "rodzaj meldunku", Formularze.Keys.ToArray());
		if (!e.TryGetProperty("pola", out var z))
		{
			throw new Blad(400, "Wypełnij meldunek.");
		}
		Dictionary<string, string> pola = Formularze[rodz].ToDictionary((string x) => x, (string x) => z.T(x, 600, wymagane: false, null, wiele: true));
		if (pola.Values.All((string x) => x == ""))
		{
			throw new Blad(400, "Wypełnij co najmniej jedno pole meldunku.");
		}
		double? a = null;
		double? l = null;
		if (e.Jest("lat"))
		{
			(double, double) tuple = e.Wsp();
			double? num = tuple.Item1;
			double? num2 = tuple.Item2;
			a = num;
			l = num2;
		}
		string j = e.T("jednostka", 40);
		if (j == "")
		{
			j = k.Jednostka;
		}
		if (j != null)
		{
			Jedn(k, j);
		}
		return b.Tx(() =>
		{
			long num3 = b.Jeden("SELECT coalesce(max(numer),0)+1 n FROM meldunki WHERE operacja=?", o.S("id")).N("n");
			string text = Rdzen.Id();
			b.W("INSERT INTO meldunki(id,operacja,numer,rodzaj,pola,lat,lon,autor,jednostka,czas) VALUES(?,?,?,?,?,?,?,?,?,?)", text, o.S("id"), num3, rodz, JsonSerializer.Serialize(pola), a, l, k.Id, j, T);
			r.Dz(o.S("id"), (rodz == "MEDEVAC") ? "alarm" : "meldunek", Kod(rodz, num3) + ": " + pola.Values.First((string x) => x != ""), k.Nazwa, a, l);
			return Ok(k, new
			{
				id = text,
				numer = num3
			});
		});
	}

	public object Przyjmij(Kto k, string id)
	{
		Dow(k);
		return b.Tx(() =>
		{
			Wiersz wiersz = b.Jeden("SELECT m.* FROM meldunki m JOIN operacje o ON o.id=m.operacja WHERE m.id=? AND o.sztab=?", id, k.Sztab) ?? throw new Blad(404, "Nie ma takiego meldunku.");
			if (wiersz["przyjeto"] != null)
			{
				throw new Blad(409, "Ten meldunek jest już przyjęty.");
			}
			b.W("UPDATE meldunki SET przyjal=?, przyjeto=? WHERE id=?", k.Nazwa, T, id);
			r.Dz(wiersz.S("operacja"), "meldunek", "Przyjęto: " + Kod(wiersz.S("rodzaj"), wiersz.N("numer")), k.Nazwa);
			return Ok(k);
		});
	}

	public object Wpis(Kto k, JsonElement e)
	{
		Dow(k);
		Wiersz wiersz = Trwa(k, planowana: true);
		r.Dz(wiersz.S("id"), "wpis", e.T("tekst", 500, wymagane: true, "treść wpisu"), k.Nazwa);
		return Ok(k);
	}

	public object Dane(Kto k)
	{
		Wiersz sztab = b.Jeden("SELECT id, nazwa, wazne, glowny FROM sztaby WHERE id=?", k.Sztab);
		Wiersz ja = b.Jeden("SELECT id,login,imie,nazwisko,stopien,stanowisko,rola,stan,jednostka,fotowersja,foto IS NOT NULL mafoto,super,EXISTS(SELECT 1 FROM dwa WHERE konto=konta.id AND wlaczono IS NOT NULL) dwa,decyzjakto,decyzjaczas FROM konta WHERE id=?", k.Id);
		Wiersz wiersz = Biezaca(k.Sztab);
		bool d = k.Dowodzi;
		if (!d && wiersz != null && wiersz.S("stan") == "planowana" && wiersz["lobby"] == null)
		{
			wiersz = null;
		}
		string text = wiersz?.S("id");
		List<Wiersz> list = ((text != null && wiersz.S("stan") == "planowana") ? b.Q("SELECT konto, jednostka, gotowy, czas FROM lobby WHERE operacja=? ORDER BY czas", text) : new List<Wiersz>());
		if (text != null)
		{
			foreach (Wiersz item in b.Q("SELECT id, dokogo FROM rozkazy WHERE operacja=? AND odwolany IS NULL AND autor<>?", text, k.Id))
			{
				if (DlaMnie(item.S("dokogo"), k.Id, k.Jednostka, k.Sztab) && b.W("INSERT OR IGNORE INTO odpowiedzi(rozkaz,konto,stan,czas) VALUES(?,?,?,?)", item.S("id"), k.Id, "dostarczony", T) + b.W("UPDATE odpowiedzi SET stan='dostarczony', czas=? WHERE rozkaz=? AND konto=? AND stan='wysłany'", T, item.S("id"), k.Id) > 0)
				{
					r.Zmiana(k.Sztab);
				}
			}
		}
		List<Wiersz> jednostki;
		if (d)
		{
			jednostki = b.Q("SELECT * FROM jednostki WHERE sztab=? ORDER BY kolej, nazwa", k.Sztab);
		}
		else if (wiersz != null && wiersz.S("stan") == "planowana")
		{
			jednostki = b.Q("SELECT id, nad, nazwa, znak, szczebel, typ, etat, gotowosc, zadanie FROM jednostki WHERE sztab=? ORDER BY kolej, nazwa", k.Sztab);
		}
		else
		{
			jednostki = ((k.Jednostka == null) ? new List<Wiersz>() : b.Q("SELECT * FROM jednostki WHERE id=?", k.Jednostka));
		}
		List<Wiersz> list2 = ((text == null) ? new List<Wiersz>() : b.Q(d ? "SELECT r.* FROM rozkazy r WHERE operacja=? ORDER BY numer DESC" : ("SELECT r.* FROM rozkazy r JOIN odpowiedzi x ON x.rozkaz=r.id AND x.konto='" + k.Id + "' WHERE operacja=? ORDER BY numer DESC"), text));
		HashSet<string> autorzy = new HashSet<string>(list2.Select((Wiersz x) => x.S("autor")));
		List<Wiersz> list3 = ((text == null) ? new List<Wiersz>() : b.Q("SELECT * FROM (SELECT rowid rid, * FROM wiadomosci WHERE operacja=? ORDER BY czas DESC, rowid DESC LIMIT 300) ORDER BY czas, rid", text).Where((Wiersz x) =>
		{
			bool flag = d;
			if (!flag)
			{
				string text2 = x.S("kanal");
				flag = ((text2 == "wszyscy" || text2 == "lobby") ? true : false);
			}
			return flag || x.S("kanal") == "k:" + k.Id || x.S("kanal") == "j:" + k.Jednostka;
		}).ToList());
		foreach (Wiersz item2 in list3)
		{
			autorzy.Add(item2.S("autor"));
		}
		foreach (Wiersz item3 in list)
		{
			autorzy.Add(item3.S("konto"));
		}
		if (text != null)
		{
			foreach (Wiersz item4 in b.Q("SELECT DISTINCT autor FROM ogloszenia WHERE operacja=?", text))
			{
				autorzy.Add(item4.S("autor"));
			}
		}
		List<Wiersz> list4 = b.Q("SELECT id,login,imie,nazwisko,stopien,stanowisko,proponowane,organizacja,rola,stan,jednostka,fotowersja,foto IS NOT NULL mafoto,super,EXISTS(SELECT 1 FROM dwa WHERE konto=konta.id AND wlaczono IS NOT NULL) dwa,wersja,utworzono,decyzja,decyzjakto,decyzjaczas,powod FROM konta WHERE sztab=? ORDER BY nazwisko, imie", k.Sztab);
		return new
		{
			wersja = r.Wersja(k.Sztab),
			czas = T,
			sztab = sztab,
			ja = ja,
			konta = (d ? list4 : list4.Where((Wiersz x) => x.S("id") == k.Id || autorzy.Contains(x.S("id"))).Select((Wiersz x) =>
			{
				Wiersz wiersz2 = new Wiersz();
				string[] array = new string[9] { "id", "imie", "nazwisko", "stopien", "stanowisko", "rola", "stan", "fotowersja", "mafoto" };
				foreach (string key in array)
				{
					wiersz2[key] = x[key];
				}
				if (x.S("id") == k.Id)
				{
					wiersz2["jednostka"] = x["jednostka"];
				}
				return wiersz2;
			}).ToList()),
			urzadzenia = (d ? b.Q("SELECT u.*, (u.rodzaj='telefon') + (SELECT count(*) FROM sesje s WHERE s.urzadzenie=u.id AND s.konto=u.konto AND s.wygasa>?) sesje FROM urzadzenia u JOIN konta k ON k.id=u.konto WHERE k.sztab=? ORDER BY u.ostatnio DESC", T, k.Sztab) : new List<Wiersz>()),
			lobby = list,
			ogloszenia = Lobby.Widoczne(b, text, k),
			scenariusze = (d ? b.Q("SELECT * FROM scenariusze WHERE sztab=? ORDER BY zmiana DESC", k.Sztab) : new List<Wiersz>()),
			jednostki = jednostki,
			operacja = (d ? wiersz : DlaUczestnika(wiersz)),
			braki = ((((wiersz != null) & d) && wiersz.S("stan") == "planowana") ? Braki(wiersz) : new List<string>()),
			punkty = ((text == null) ? new List<Wiersz>() : b.Q("SELECT * FROM punkty WHERE operacja=? ORDER BY czas", text)),
			obszary = ((text == null) ? new List<Wiersz>() : b.Q("SELECT * FROM obszary WHERE operacja=? ORDER BY czas", text)),
			rozkazy = list2,
			odpowiedzi = ((text == null) ? new List<Wiersz>() : b.Q(d ? "SELECT x.* FROM odpowiedzi x JOIN rozkazy r ON r.id=x.rozkaz WHERE r.operacja=?" : ("SELECT x.* FROM odpowiedzi x JOIN rozkazy r ON r.id=x.rozkaz WHERE r.operacja=? AND x.konto='" + k.Id + "'"), text)),
			wiadomosci = list3,
			meldunki = ((text == null) ? new List<Wiersz>() : (from x in b.Q("SELECT * FROM meldunki WHERE operacja=? ORDER BY numer DESC", text)
				where d || x.S("autor") == k.Id
				select x).ToList()),
			dziennik = (((text != null) & d) ? b.Q("SELECT * FROM (SELECT * FROM dziennik WHERE operacja=? ORDER BY id DESC LIMIT 500) ORDER BY id", text) : new List<Wiersz>()),
			historia = (k.Admin ? b.Q("SELECT * FROM historia WHERE sztab=? ORDER BY id DESC LIMIT 300", k.Sztab) : new List<Wiersz>()),
			archiwum = (d ? b.Q("SELECT id,kryptonim,rodzaj,miejsce,start,koniec,misja FROM operacje WHERE sztab=? AND stan='zakończona' ORDER BY koniec DESC LIMIT 50", k.Sztab) : new List<Wiersz>()),
			sztaby = (k.Super ? b.Q("SELECT s.id, s.nazwa, s.utworzono, s.wazne, s.zgoda, s.glowny, (SELECT count(*) FROM konta k WHERE k.sztab=s.id AND k.stan='aktywne') osoby FROM sztaby s ORDER BY s.glowny DESC, s.nazwa") : new List<Wiersz>()),
			nadania = (k.Super ? b.Q("SELECT * FROM nadania ORDER BY wydano DESC LIMIT 300") : new List<Wiersz>())
		};
	}
}
