using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace GForce.Usluga;

public sealed class Telefony(Rdzen r, Dowodzenie d, Siec siec, string dane, Konta konta)
{
	private sealed record Tel(Wiersz W, Wiersz Konto, string St)
	{
		public string Id => W.S("id");

		public string Sztab => W.S("sztab");

		public string Jedn => Konto?.S("jednostka");

		public string Nazwa
		{
			get
			{
				if (Konto != null)
				{
					return Rdzen.Nazwa(Konto);
				}
				return W.S("znak");
			}
		}
	}

	private sealed class Kam
	{
		public bool Wlaczona;

		public byte[] Klatka;

		public int Obrot;

		public long Czas;

		public long Oglada;

		public long Prosba;

		public long Odmowa;

		public int Nr;
	}

	private readonly Baza b = r.B;

	private static readonly JsonSerializerOptions J = new JsonSerializerOptions(JsonSerializerDefaults.Web);

	private const string Alfabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

	private readonly ConcurrentDictionary<string, long> wersjaPoz = new ConcurrentDictionary<string, long>();

	private readonly ConcurrentDictionary<string, long> uzg = new ConcurrentDictionary<string, long>();

	private readonly ConcurrentDictionary<string, Kam> kamery = new ConcurrentDictionary<string, Kam>();

	private static long T => Rdzen.Teraz;

	private string KatPlikow => Path.Combine(dane, "pliki");

	private object Ok(Kto k, object o = null)
	{
		r.Zmiana(k.Sztab);
		return o ?? new
		{
			ok = true
		};
	}

	private static void Dow(Kto k)
	{
		if (!k.Dowodzi)
		{
			throw new Blad(403, "Telefonami zarządza administrator lub sztabowiec.");
		}
	}

	private static JsonElement El(object o)
	{
		return JsonSerializer.SerializeToElement(o, o.GetType(), J);
	}

	public object Zapros(Kto k, JsonElement e)
	{
		Dow(k);
		if (siec.Certyfikat == null)
		{
			throw new Blad(409, "Serwer nie przyjmuje połączeń z sieci. Uruchom instalator i wybierz „Serwer główny”.");
		}
		r.Hamuj("zapros:" + k.Id, 20, 600);
		int num = (int)Math.Clamp(e.L("dni") ?? 7.0, 1.0, 365.0);
		int num2 = (int)Math.Clamp(e.L("max").GetValueOrDefault(), 0.0, 1000.0);
		string text = RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 12);
		b.W("INSERT INTO zaproszenia(id,sztab,skrot,nazwa,czas,wygasa,uzyto,max,autor) VALUES(?,?,?,?,?,?,0,?,?)", Rdzen.Id(), k.Sztab, Rdzen.Skrot(text), e.T("nazwa", 60), T, T + (long)num * 86400000L, num2, k.Nazwa);
		r.Hist(k.Sztab, k, "zaproszenie dla telefonów", null, e.T("nazwa", 60), "wykonano", $"ważne {num} dni");
		return Ok(k, new
		{
			kod = Kod(text),
			wygasa = T + (long)num * 86400000L
		});
	}

	private string Kod(string k)
	{
		return "SGF1." + Siec.B64(JsonSerializer.SerializeToUtf8Bytes(new
		{
			a = from u in siec.Wszystkie()
				select new { u },
			p = siec.Odcisk,
			k = k
		}));
	}

	public object UsunZaproszenie(Kto k, string id)
	{
		Dow(k);
		if (b.W("UPDATE zaproszenia SET odwolane=? WHERE id=? AND sztab=?", T, id, k.Sztab) != 1)
		{
			throw new Blad(404, "Nie ma takiego zaproszenia.");
		}
		return Ok(k);
	}

	public Wiersz Zaproszenie(string kod, string ip)
	{
		r.Hamuj("kodzapr:" + ip, 12, 600);
		Wiersz wiersz = b.Jeden("SELECT * FROM zaproszenia WHERE skrot=?", Rdzen.Skrot((kod ?? "").Trim()));
		if (wiersz == null || wiersz["odwolane"] != null)
		{
			throw new Blad(403, "Ten kod zaproszenia nie jest już ważny. Poproś sztab o nowy.");
		}
		if (wiersz.N("wygasa") < T)
		{
			throw new Blad(403, "Kod zaproszenia wygasł. Poproś sztab o nowy.");
		}
		if (wiersz.N("max") > 0 && wiersz.N("uzyto") >= wiersz.N("max"))
		{
			throw new Blad(403, "Kod zaproszenia został wykorzystany. Poproś sztab o nowy.");
		}
		r.SprawdzWaznosc(wiersz.S("sztab"));
		return wiersz;
	}

	private object Dolacz(JsonElement e, string ip)
	{
		Wiersz z = null;
		string text = e.T("code", 40);
		string sz;
		if (text != null && text.Length > 0)
		{
			z = Zaproszenie(text, ip);
			sz = z.S("sztab");
		}
		else
		{
			WolnoBezKodu(ip);
			sz = konta.Domyslny;
		}
		bool zHaslem = e.Jest("login");
		string hasz = null;
		if (zHaslem)
		{
			Rdzen.SprawdzHaslo(e.Tajne("haslo"), e.Tajne("haslo"));
			hasz = Rdzen.Haszuj(e.Tajne("haslo"));
		}
		string call = e.T("call", 30, wymagane: true, "kryptonim");
		string name = e.T("name", 100, wymagane: true, "imię i nazwisko");
		string rank = e.T("rank", 40);
		string func = e.T("func", 60);
		string model = e.T("model", 80);
		string[] cz = name.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
		string klucz = Rdzen.Token();
		string id = Rdzen.Id() + Rdzen.Id().Substring(0, 4);
		string konto = Rdzen.Id();
		b.Tx(() =>
		{
			if (b.Jeden("SELECT count(*) n FROM konta WHERE sztab=? AND stan='oczekuje'", sz).N("n") >= 200)
			{
				throw new Blad(429, "Za dużo oczekujących zgłoszeń.");
			}
			string text2 = "tel-" + id.Substring(0, 10);
			string text3 = ((cz[0].Length > 40) ? cz[0].Substring(0, 40) : cz[0]);
			string text4 = ((cz.Length <= 1) ? "" : ((cz[1].Length > 60) ? cz[1].Substring(0, 60) : cz[1]));
			if (zHaslem)
			{
				konto = konta.NowyWniosek(sz, e, text3, text4, rank, func, hasz, "wniosek o konto z telefonu");
			}
			else
			{
				b.W("INSERT INTO konta(id,sztab,login,norma,imie,nazwisko,stopien,proponowane,stan,utworzono) VALUES(?,?,?,?,?,?,?,?,?,?)", konto, sz, text2, Rdzen.Norma(text2), text3, text4, rank, func, "oczekuje", T);
			}
			b.W("INSERT INTO telefony(id,sztab,konto,klucz,znak,funkcja,model,czas) VALUES(?,?,?,?,?,?,?,?)", id, sz, konto, Rdzen.Skrot(klucz), call, func, model, T);
			b.W("INSERT INTO urzadzenia(id,konto,nazwa,rodzaj,pierwszy,ostatnio) VALUES(?,?,?,?,?,?)", id, konto, ((model == "") ? "Telefon" : model) + ", " + call, "telefon", T, T);
			if (z != null)
			{
				b.W("UPDATE zaproszenia SET uzyto=uzyto+1 WHERE id=?", z.S("id"));
			}
			if (!zHaslem)
			{
				r.Hist(sz, null, "wniosek z telefonu", konto, (rank + " " + name).Trim(), "oczekuje", call + ", " + func);
			}
			return 0;
		});
		r.Zmiana(sz);
		return new
		{
			id = id,
			key = klucz
		};
	}

	public void WolnoBezKodu(string ip)
	{
		r.Hamuj("wnlok:" + ip, 12, 600);
		if (!siec.U.Wnioski || !IPAddress.TryParse(ip, out IPAddress address) || !Siec.Prywatny(address))
		{
			throw new Blad(403, "Ten sztab przyjmuje nowe konta tylko z kodem QR od dowódcy.");
		}
	}

	public object Zaloguj(JsonElement e, string ip)
	{
		r.Hamuj("tellog:" + ip, 30, 600);
		Wiersz k = konta.Osoba(e.T("login", 64), e.Tajne("haslo"));
		r.SprawdzWaznosc(k.S("sztab"));
		string model = e.T("model", 80);
		string id = Rdzen.Id() + Rdzen.Id().Substring(0, 4);
		string klucz = Rdzen.Token();
		string sz = k.S("sztab");
		bool ocz = k.S("stan") == "oczekuje";
		b.Tx(() =>
		{
			Wiersz wiersz = b.Jeden("SELECT * FROM telefony WHERE konto=? ORDER BY czas DESC LIMIT 1", k.S("id"));
			foreach (Wiersz item in b.Q("SELECT id FROM telefony WHERE konto=? AND (zgoda=0 OR ?=1)", k.S("id"), ocz))
			{
				b.W("DELETE FROM urzadzenia WHERE id=? AND konto=?", item.S("id"), k.S("id"));
				b.W("DELETE FROM telefony WHERE id=?", item.S("id"));
			}
			object obj = wiersz?.S("znak");
			if (obj == null)
			{
				string text = k.S("nazwisko");
				obj = ((text != null && text.Length > 0) ? text.ToUpper() : k.S("login"));
			}
			string text2 = (string)obj;
			if (text2.Length > 30)
			{
				text2 = text2.Substring(0, 30);
			}
			b.W("INSERT INTO telefony(id,sztab,konto,klucz,znak,funkcja,model,czas,zgoda) VALUES(?,?,?,?,?,?,?,?,?)", id, sz, k.S("id"), Rdzen.Skrot(klucz), text2, wiersz?.S("funkcja") ?? k.S("stanowisko"), model, T, ocz);
			b.W("INSERT INTO urzadzenia(id,konto,nazwa,rodzaj,pierwszy,ostatnio) VALUES(?,?,?,?,?,?)", id, k.S("id"), ((model == "") ? "Telefon" : model) + ", " + text2, "telefon", T, T);
			r.Hist(sz, null, "nowy telefon", k.S("id"), Rdzen.Nazwa(k), "oczekuje", model);
			return 0;
		});
		r.Zmiana(sz);
		return new
		{
			id = id,
			key = klucz
		};
	}

	public object Zgoda(Kto k, string id, JsonElement e)
	{
		if (!k.Dowodzi)
		{
			throw new Blad(403, "Telefon dopuszcza administrator lub sztabowiec.");
		}
		return b.Tx(() =>
		{
			Wiersz wiersz = b.Jeden("SELECT * FROM telefony WHERE id=? AND sztab=?", id, k.Sztab) ?? throw new Blad(404, "Nie ma takiego telefonu.");
			Wiersz wiersz2 = b.Jeden("SELECT * FROM konta WHERE id=?", wiersz.S("konto"));
			if (wiersz2.S("rola") != "uczestnik" && !k.Admin)
			{
				throw new Blad(403, "Telefon tej osoby dopuszcza administrator.");
			}
			if (wiersz.N("zgoda") == 1)
			{
				throw new Blad(409, "Ten telefon jest już dopuszczony.");
			}
			if (e.Tak("tak"))
			{
				b.W("UPDATE urzadzenia SET odlaczono=?, odlaczyl=?, powod='zastąpiony nowym telefonem' WHERE konto=? AND rodzaj='telefon' AND id<>? AND odlaczono IS NULL", T, k.Nazwa, wiersz.S("konto"), id);
				b.W("UPDATE telefony SET zgoda=1 WHERE id=?", id);
			}
			else
			{
				b.W("DELETE FROM urzadzenia WHERE id=? AND konto=?", id, wiersz.S("konto"));
				b.W("DELETE FROM telefony WHERE id=?", id);
			}
			r.Hist(k.Sztab, k, e.Tak("tak") ? "dopuszczenie telefonu" : "odmowa dla telefonu", wiersz.S("konto"), Rdzen.Nazwa(wiersz2), "wykonano", wiersz.S("model"));
			return Ok(k);
		});
	}

	public object Polacz(Kto k, string konto, JsonElement e)
	{
		if (!k.Admin)
		{
			throw new Blad(403, "Decyzję podejmuje administrator.");
		}
		return b.Tx(() =>
		{
			if (b.Jeden("SELECT * FROM konta WHERE id=? AND sztab=? AND stan='oczekuje' AND haslo IS NULL", konto, k.Sztab) == null)
			{
				throw new Blad(404, "Nie ma takiego zgłoszenia z telefonu.");
			}
			Wiersz wiersz = b.Jeden("SELECT * FROM konta WHERE id=? AND sztab=? AND stan='aktywne'", e.T("z", 40), k.Sztab) ?? throw new Blad(404, "Wybierz aktywne konto tej osoby.");
			if (wiersz.S("id") == konto)
			{
				throw new Blad(400, "Wybierz inne konto.");
			}
			b.W("UPDATE telefony SET konto=? WHERE konto=?", wiersz.S("id"), konto);
			b.W("UPDATE urzadzenia SET konto=? WHERE konto=?", wiersz.S("id"), konto);
			b.W("DELETE FROM konta WHERE id=?", konto);
			r.Hist(k.Sztab, k, "telefon dopisany do konta", wiersz.S("id"), Rdzen.Nazwa(wiersz), "wykonano");
			return Ok(k);
		});
	}

	private Tel Kto(string naglowek)
	{
		string[] array = ((naglowek ?? "").StartsWith("Bearer ") ? naglowek.Substring(7, naglowek.Length - 7).Split('.', 2) : Array.Empty<string>());
		string[] array2 = array;
		if (array2.Length != 2)
		{
			return null;
		}
		Wiersz wiersz = b.Jeden("SELECT * FROM telefony WHERE id=?", array2[0]);
		if (wiersz == null || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(wiersz.S("klucz")), Encoding.ASCII.GetBytes(Rdzen.Skrot(array2[1]))))
		{
			return null;
		}
		return Stan(wiersz);
	}

	private Tel Stan(Wiersz w)
	{
		Wiersz wiersz = b.Jeden("SELECT id,sztab,imie,nazwisko,stopien,rola,stan,jednostka,super FROM konta WHERE id=?", w.S("konto"));
		Wiersz wiersz2 = b.Jeden("SELECT odlaczono FROM urzadzenia WHERE id=? AND konto=?", w.S("id"), w.S("konto"));
		string text;
		if (wiersz == null || wiersz2 == null || wiersz2["odlaczono"] != null)
		{
			text = "off";
		}
		else
		{
			string text2 = wiersz.S("stan");
			if (text2 == "oczekuje")
			{
				text = "czeka";
			}
			else
			{
				text = ((!(text2 == "aktywne")) ? "off" : "ok");
			}
		}
		string text3 = text;
		if (text3 == "ok" && w.N("zgoda") == 0L)
		{
			text3 = "czeka";
		}
		if (text3 == "ok")
		{
			try
			{
				r.SprawdzWaznosc(wiersz.S("sztab"));
			}
			catch (Blad)
			{
				text3 = "off";
			}
		}
		return new Tel(w, wiersz, text3);
	}

	private long Pv(string sztab)
	{
		return wersjaPoz.GetOrAdd(sztab, (string _) => T);
	}

	private void Dodaj(string op, string id, string autor, string nazwa, string dk, string typ, object tresc, long t = 0L)
	{
		b.W("INSERT OR IGNORE INTO zdarzenia(id,operacja,autor,nazwa,dk,typ,tresc,t,at) VALUES(?,?,?,?,?,?,?,?,?)", id, op, autor, nazwa, dk, typ, (tresc is string text) ? text : JsonSerializer.Serialize(tresc, tresc.GetType(), J), (t == 0L) ? T : t, T);
	}

	private static string Skr(string s)
	{
		return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(s))).Substring(0, 12);
	}

	private void Uzgodnij(Wiersz o)
	{
		string op = o.S("id");
		long num = r.Wersja(o.S("sztab"));
		if (uzg.TryGetValue(op, out var value) && value == num)
		{
			return;
		}
		b.Tx((Func<int>)(() =>
		{
			List<Wiersz> source = b.Q("SELECT id, typ, dk, tresc FROM zdarzenia WHERE operacja=?", op);
			Dictionary<string, Wiersz> ma = source.ToDictionary((Wiersz wiersz2) => wiersz2.S("id"));
			Dictionary<string, Wiersz> naz = b.Q("SELECT * FROM konta WHERE sztab=?", o.S("sztab")).ToDictionary((Wiersz wiersz2) => wiersz2.S("id"));
			List<Wiersz> source2 = b.Q("SELECT id, konto FROM telefony WHERE sztab=?", o.S("sztab"));
			List<Wiersz> list = b.Q("SELECT * FROM obszary WHERE operacja=?", op);
			if (o.S("stan") == "trwa")
			{
				if (Brak(op + ".trwa"))
				{
					Dodaj(op, op + ".trwa", "HQ", "Sztab", "wszyscy", "act", new
					{
						st = "trwa",
						text = "operacja rozpoczęta"
					}, 0L);
				}
			}
			else if (o["lobby"] is long value2 && Brak($"{op}.lob{value2}"))
			{
				Dodaj(op, $"{op}.lob{value2}", "HQ", "Sztab", "wszyscy", "act", new
				{
					st = "pauza",
					text = "lobby otwarte, czekamy na start"
				}, 0L);
			}
			string text = Scenariusz(o);
			string text2 = op + ".sc" + Skr(text);
			if (text.Length > 20 && source.LastOrDefault((Wiersz wiersz2) => wiersz2.S("typ") == "scen")?.S("id") != text2 && Brak(text2))
			{
				Dodaj(op, text2, "HQ", N(null), "wszyscy", "scen", text, 0L);
			}
			foreach (Wiersz x in b.Q("SELECT * FROM rozkazy WHERE operacja=? ORDER BY numer", op))
			{
				if (Brak(x.S("id")))
				{
					Wiersz wiersz = list.Find((Wiersz y) => y.S("id") == x.S("obszar"));
					(double, double)? tuple = ((wiersz == null) ? (((double, double)?)null) : new (double, double)?(Srodek(wiersz.S("ksztalt"))));
					string text3 = x.S("tresc");
					string text4 = text3.Split('\n')[0];
					int num2 = text4.IndexOf(". ");
					string text5 = ((num2 > 5 && num2 < 60) ? text4.Substring(0, num2) : ((text4.Length > 60) ? (text4.Substring(0, 57).TrimEnd() + "…") : text4.TrimEnd('.')));
					Dodaj(op, x.S("id"), "HQ:" + x.S("autor"), N(x.S("autor")), x.S("dokogo"), "order", new
					{
						title = text5,
						text = ((text5.TrimEnd('…') == text3.TrimEnd('.')) ? Dowodzenie.Kod(x.S("rodzaj"), x.N("numer")) : (text3 + "\n" + Dowodzenie.Kod(x.S("rodzaj"), x.N("numer")))),
						prio = ((x.S("pilnosc") == "rutynowy") ? "zwykły" : "pilny"),
						place = (wiersz?.S("nazwa") ?? ((x.S("miejsce") == "") ? null : x.S("miejsce"))),
						la = (tuple.HasValue ? new double?(tuple.GetValueOrDefault().Item1) : x.D("lat")),
						lo = (tuple.HasValue ? new double?(tuple.GetValueOrDefault().Item2) : x.D("lon")),
						foto = ((naz.TryGetValue(x.S("autor") ?? "", out var value3) && value3["foto"] != null) ? $"os{value3.S("id")}v{value3.N("fotowersja")}" : null),
						fun = value3?.S("stanowisko")
					}, x.N("czas"));
				}
				if (x["odwolany"] != null && Brak(x.S("id") + ".off"))
				{
					Dodaj(op, x.S("id") + ".off", "HQ", "Sztab", x.S("dokogo"), "order.off", new
					{
						@ref = x.S("id")
					}, 0L);
				}
			}
			foreach (Wiersz x2 in b.Q("SELECT x.* FROM odpowiedzi x JOIN rozkazy r ON r.id=x.rozkaz WHERE r.operacja=? AND x.stan IN ('przyjęty','w toku','wykonany','odmowa')", op))
			{
				foreach (Wiersz t in source2.Where((Wiersz wiersz2) => wiersz2.S("konto") == x2.S("konto")))
				{
					string st = Do(x2.S("stan"));
					if (!source.Any((Wiersz z) => z.S("typ") == "order.st" && z.S("tresc").Contains(x2.S("rozkaz")) && z.S("tresc").Contains("\"st\":\"" + st + "\"") && z.S("dk") == "D:" + t.S("id")))
					{
						string text6 = $"{x2.S("rozkaz")}.{t.S("id").Substring(0, 8)}.{st}";
						if (Brak(text6))
						{
							Dodaj(op, text6, "D:" + t.S("id"), N(x2.S("konto")), "D:" + t.S("id"), "order.st", new
							{
								@ref = x2.S("rozkaz"),
								st = st,
								text = x2.S("powod")
							}, x2.N("czas"));
						}
					}
				}
			}
			foreach (Wiersz item in b.Q("SELECT * FROM wiadomosci WHERE operacja=? ORDER BY czas", op))
			{
				if (Brak(item.S("id")) && item.S("kanal") != "sztab")
				{
					string text7 = item.S("dod");
					Dictionary<string, JsonElement> dictionary = ((text7 != null) ? JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(text7) : new Dictionary<string, JsonElement>());
					dictionary["text"] = El(item.S("tresc"));
					string text8 = item.S("kanal");
					if (!(text8 == "k:" + item.S("autor")))
					{
						Dodaj(op, item.S("id"), "HQ:" + item.S("autor"), N(item.S("autor")), text8, "msg", dictionary, item.N("czas"));
					}
				}
			}
			foreach (Wiersz item2 in b.Q("SELECT * FROM ogloszenia WHERE operacja=? ORDER BY czas", op))
			{
				if (Brak(item2.S("id")))
				{
					Dodaj(op, item2.S("id"), "HQ:" + item2.S("autor"), N(item2.S("autor")), (item2.S("dokogo") == "wszyscy") ? "lobby" : item2.S("dokogo"), "msg", new
					{
						text = ((item2.S("rodzaj") == "ważne") ? "WAŻNE: " : "") + item2.S("tresc")
					}, item2.N("czas"));
				}
			}
			List<Wiersz> list2 = b.Q("SELECT * FROM punkty WHERE operacja=?", op);
			foreach (Wiersz item3 in list2)
			{
				if (Brak(item3.S("id")))
				{
					Dodaj(op, item3.S("id"), "HQ", "Sztab", "wszyscy", "point", new
					{
						n = item3.S("nazwa"),
						k = PktDo(item3.S("rodzaj")),
						la = item3.D("lat"),
						lo = item3.D("lon")
					}, item3.N("czas"));
				}
			}
			foreach (Wiersz item4 in list)
			{
				if (Brak(item4.S("id")))
				{
					using JsonDocument jsonDocument = JsonDocument.Parse(item4.S("ksztalt"));
					Dodaj(op, item4.S("id"), "HQ", "Sztab", "wszyscy", "area", new
					{
						n = item4.S("nazwa"),
						k = ((item4.S("rodzaj") == "zakaz") ? "zakaz" : "sektor"),
						pts = jsonDocument.RootElement.Clone()
					}, item4.N("czas"));
				}
			}
			HashSet<string> zyje = (from wiersz2 in list2.Concat(list)
				select wiersz2.S("id")).ToHashSet();
			foreach (Wiersz item5 in source.Where((Wiersz wiersz2) =>
			{
				string text9 = wiersz2.S("typ");
				return (text9 == "point" || text9 == "area") && !zyje.Contains(wiersz2.S("id"));
			}))
			{
				if (Brak(item5.S("id") + ".del"))
				{
					Dodaj(op, item5.S("id") + ".del", "HQ", "Sztab", "wszyscy", "map.del", new
					{
						@ref = item5.S("id")
					}, 0L);
				}
			}
			foreach (Wiersz item6 in b.Q("SELECT * FROM alarmy WHERE operacja=?", op))
			{
				if (Brak(item6.S("id")))
				{
					Dodaj(op, item6.S("id"), "HQ", item6.S("nazwa"), "wszyscy", "alarm", new
					{
						text = item6.S("tresc"),
						la = item6.D("lat"),
						lo = item6.D("lon")
					}, item6.N("czas"));
				}
				if (item6["potwierdzono"] != null && Brak(item6.S("id") + ".ack"))
				{
					Dodaj(op, item6.S("id") + ".ack", "HQ", item6.S("potwierdzil"), "wszyscy", "alarm.ack", new
					{
						@ref = item6.S("id")
					}, 0L);
				}
				if (item6["odwolano"] != null && Brak(item6.S("id") + ".off"))
				{
					Dodaj(op, item6.S("id") + ".off", "HQ", "Sztab", "wszyscy", "alarm.off", new
					{
						@ref = item6.S("id")
					}, 0L);
				}
			}
			return 0;
			bool Brak(string key)
			{
				return !ma.ContainsKey(key);
			}
			string N(string text9)
			{
				if (!naz.TryGetValue(text9 ?? "", out var value4))
				{
					return "Sztab";
				}
				return Rdzen.Nazwa(value4);
			}
		}));
		uzg[op] = num;
	}

	private static (double, double) Srodek(string ksztalt)
	{
		List<double[]> source = JsonSerializer.Deserialize<List<double[]>>(ksztalt);
		return (Math.Round(source.Average((double[] q) => q[0]), 6), Math.Round(source.Average((double[] q) => q[1]), 6));
	}

	private static string Do(string st)
	{
		return st switch
		{
			"przyjęty" => "ok", 
			"w toku" => "work", 
			"wykonany" => "done", 
			"odmowa" => "no", 
			_ => "read", 
		};
	}

	private static string PktDo(string r)
	{
		switch (r)
		{
		case "zbiorka":
			return "zbiorka";
		case "medyczny":
			return "medyk";
		case "ostatni":
		case "slad":
			return "slad";
		case "k9":
			return "k9";
		case "sluzba":
			return "sluzba";
		case "przeszkoda":
		case "zagrozenie":
			return "przeszkoda";
		default:
			return "punkt";
		}
	}

	private static string PktZ(string k)
	{
		return k switch
		{
			"zbiorka" => "zbiorka", 
			"medyk" => "medyczny", 
			"slad" => "slad", 
			"k9" => "k9", 
			"przeszkoda" => "przeszkoda", 
			_ => "punkt", 
		};
	}

	private static string Scenariusz(Wiersz o)
	{
		JsonDocument q = JsonDocument.Parse(o.S("rozkaz"));
		try
		{
			string text = null;
			string text2 = "";
			string text3 = "";
			string text4 = o.S("misja");
			if (text4 != null)
			{
				using JsonDocument jsonDocument = JsonDocument.Parse(text4);
				text = jsonDocument.RootElement.T("nazwa", 60);
				text3 = $"Limit: {jsonDocument.RootElement.L("limit")} minut.";
				text2 = string.Join("\n", jsonDocument.RootElement.GetProperty("zadania").EnumerateArray().Select((JsonElement z, int i) => $"{i + 1}. {z.T("tekst", 300)} ({z.L("pkt")} pkt)"));
			}
			return JsonSerializer.Serialize(new
			{
				title = (text ?? o.S("kryptonim")),
				goal = Ra(new string[2]
				{
					W("zadanie"),
					W("zamiar")
				}),
				sit = Ra(new string[3]
				{
					W("sytuacja"),
					W("osoba"),
					W("silywlasne")
				}),
				tasks = Ra(new string[3]
				{
					W("wykonanie"),
					text2,
					W("koordynacja")
				}),
				time = Ra(new string[2]
				{
					o.S("miejsce"),
					text3
				}),
				comm = Ra(new string[3]
				{
					string.Join("\n", new string[4]
					{
						L("Podstawowa", "pierwotna"),
						L("Zapasowa", "zapasowa"),
						L("Awaryjna", "awaryjna"),
						L("Ostateczna", "ostateczna")
					}.Where((string x) => x != "")),
					W("dowodzenie"),
					W("sygnaly")
				}),
				safe = Ra(new string[3]
				{
					W("medyczne"),
					W("zabezpieczenie"),
					(o.S("rodzaj") == "ćwiczenie") ? "To jest ćwiczenie. Hasło STOP ĆWICZENIE natychmiast przerywa grę. Prawdziwy wypadek: TO NIE ĆWICZENIE i numer 112." : ""
				})
			}, J);
		}
		finally
		{
			if (q != null)
			{
				((IDisposable)q).Dispose();
			}
		}
		string L(string e, string n)
		{
			string text5 = W(n);
			if (text5 == null || text5.Length <= 0)
			{
				return "";
			}
			return e + ": " + text5;
		}
		static string Ra(params string[] x)
		{
			string text5 = string.Join("\n\n", x.Where((string y) => y.Trim() != ""));
			if (!(text5 == ""))
			{
				return text5;
			}
			return null;
		}
		string W(string n)
		{
			return q.RootElement.T(n, 3000, wymagane: false, null, wiele: true);
		}
	}

	private string Adresat(Wiersz e, Tel t)
	{
		string text = e.S("dk");
		if (e.S("autor") == "D:" + t.Id)
		{
			switch (text)
			{
			case "sztab":
				return "HQ";
			case "wszyscy":
				return "ALL";
			case "lobby":
				return "LOBBY";
			default:
				if (text.StartsWith("j:"))
				{
					string text2 = text;
					return "T:" + text2.Substring(2, text2.Length - 2);
				}
				return text;
			}
		}
		switch (text)
		{
		case "wszyscy":
			return "ALL";
		case "lobby":
			return "LOBBY";
		case "sztab":
			return null;
		default:
			if (text == "D:" + t.Id)
			{
				return text;
			}
			if (text == "k:" + t.Konto.S("id"))
			{
				return "D:" + t.Id;
			}
			if (text.StartsWith("j:"))
			{
				if (!d.DlaMnie(text, t.Konto.S("id"), t.Jedn, t.Sztab))
				{
					return null;
				}
				return "T:" + t.Jedn;
			}
			return null;
		}
	}

	public async Task<(int, object)> Sync(HttpRequest q, CancellationToken ct)
	{
		Tel t = Kto(q.Headers.Authorization);
		if (t == null)
		{
			return (401, new
			{
				st = "brak"
			});
		}
		string act = q.Query["act"];
		long.TryParse(q.Query["n"], out var n);
		long.TryParse(q.Query["rv"], out var rv);
		long.TryParse(q.Query["pv"], out var pv);
		bool fg = q.Query["fg"] == "1";
		// vv podaje dopiero aplikacja, która zna gogle VR; starsze telefony działają bez zmian
		if (!long.TryParse(q.Query["vv"], out var vv))
		{
			vv = -1L;
		}
		long kon = T + 45000;
		long wer = -1L;
		string pierwszy = t.St;
		b.W("UPDATE urzadzenia SET ostatnio=? WHERE id=?", T, t.Id);
		while (true)
		{
			if (!siec.Czynny)
			{
				throw new Blad(503, "Ten serwer przekazał prowadzenie.");
			}
			bool koniec = T >= kon;
			Task sygnal = r.Sygnal;
			long num = r.Wersja(t.Sztab);
			long num2 = Pv(t.Sztab);
			if (((num != wer) | koniec) || (fg && num2 > pv))
			{
				wer = num;
				t = Stan(b.Jeden("SELECT * FROM telefony WHERE id=?", t.Id) ?? t.W);
				object obj = await Task.Run(() => Odp(t, act, n, rv, pv, koniec, fg, vv));
				if (obj != null)
				{
					return (200, obj);
				}
				if (t.St != "ok" && t.St != pierwszy)
				{
					break;
				}
			}
			ct.ThrowIfCancellationRequested();
			await Task.WhenAny(sygnal, Task.Delay(fg ? 350 : 700, ct));
		}
		return (200, new
		{
			st = t.St
		});
	}

	private object Odp(Tel t, string act, long n, long rv, long pv, bool koniec, bool fg, long vv)
	{
		if (t.St != "ok")
		{
			if (!koniec && !(t.St == "off"))
			{
				return null;
			}
			return new
			{
				st = t.St
			};
		}
		b.W("UPDATE urzadzenia SET ostatnio=? WHERE id=?", T, t.Id);
		Wiersz wiersz = d.Biezaca(t.Sztab);
		if (wiersz != null && wiersz.S("stan") == "planowana" && wiersz["lobby"] == null)
		{
			wiersz = null;
		}
		Wiersz wiersz2 = b.Jeden("SELECT nazwa FROM sztaby WHERE id=?", t.Sztab);
		string text = wiersz?.S("id") ?? ("0-" + t.Sztab);
		string name = wiersz?.S("kryptonim") ?? wiersz2.S("nazwa");
		bool flag = act != text;
		if (flag)
		{
			n = 0L;
		}
		List<object> list = new List<object>();
		long num = n;
		if (wiersz == null)
		{
			if (flag)
			{
				list.Add(new
				{
					n = 1,
					id = text + ".k",
					by = "HQ",
					nm = "Sztab",
					at = T,
					t = T,
					type = "act",
					to = "ALL",
					p = new
					{
						st = "koniec",
						text = ""
					}
				});
				num = 1L;
			}
		}
		else
		{
			Uzgodnij(wiersz);
			foreach (Wiersz item in b.Q("SELECT * FROM zdarzenia WHERE operacja=? AND n>? ORDER BY n LIMIT 1500", text, n))
			{
				num = item.N("n");
				string text2 = Adresat(item, t);
				if (text2 != null)
				{
					using JsonDocument jsonDocument = JsonDocument.Parse(item.S("tresc"));
					list.Add(new
					{
						n = num,
						id = item.S("id"),
						by = item.S("autor"),
						nm = item.S("nazwa"),
						at = item.N("at"),
						t = item.N("t"),
						type = item.S("typ"),
						to = text2,
						p = jsonDocument.RootElement.Clone()
					});
				}
			}
		}
		List<Wiersz> source = b.Q("SELECT t.*, k.imie, k.nazwisko, k.stopien, k.jednostka, k.stanowisko FROM telefony t JOIN konta k ON k.id=t.konto JOIN urzadzenia u ON u.id=t.id AND u.konto=t.konto WHERE t.sztab=? AND k.stan='aktywne' AND t.zgoda=1 AND u.odlaczono IS NULL ORDER BY t.znak", t.Sztab);
		List<Wiersz> source2 = b.Q("SELECT id, nazwa, kolor FROM jednostki WHERE sztab=? ORDER BY kolej, nazwa", t.Sztab);
		var list2 = source.Select((Wiersz x) =>
		{
			string id = x.S("id");
			string call = x.S("znak");
			string name2 = Naz(x);
			string rank = x.S("stopien");
			string text3 = x.S("stanowisko");
			return new
			{
				id = id,
				call = call,
				name = name2,
				rank = rank,
				func = ((text3 != null && text3.Length > 0) ? text3 : x.S("funkcja")),
				team = (x.S("jednostka") ?? "")
			};
		}).ToList();
		var list3 = source2.Select((Wiersz x, int i) => new
		{
			id = x.S("id"),
			name = x.S("nazwa"),
			color = x.S("kolor")
		}).ToList();
		var list4 = (from url in siec.Wszystkie()
			select new { url }).ToList();
		long num2 = BitConverter.ToInt64(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
		{
			mates = list2,
			teams = list3,
			adr = list4,
			me = t.Jedn
		}, J))) & 0xFFFFFFFFFFFFL;
		long num3 = Pv(t.Sztab);
		bool flag2 = num3 > pv && (fg | koniec | flag);
		(long v, object o) gogle = vv < 0 ? (-1L, null) : Vr.DlaTelefonu(t.Id, t.Sztab);
		if (!((flag || list.Count > 0 || num2 != rv || (flag2 & fg) || gogle.v != vv) | koniec))
		{
			return null;
		}
		var value = list2.Find(x => x.id == t.Id);
		Kam kam = Kamera(t.Id);
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		dictionary["st"] = "ok";
		dictionary["reset"] = flag;
		dictionary["ev"] = list;
		dictionary["act"] = new
		{
			id = text,
			name = name,
			place = (b.Jeden("SELECT miejsce FROM operacje WHERE id=?", text)?.S("miejsce") ?? "")
		};
		dictionary["n"] = num;
		dictionary["rv"] = num2;
		dictionary["pv"] = (flag2 ? num3 : pv);
		dictionary["me"] = value;
		dictionary["now"] = T;
		dictionary["cam"] = kam.Wlaczona;
		if (Aplikacja.Opis() is { } apk)
		{
			dictionary["apk"] = apk;
		}
		if (gogle.o != null)
		{
			dictionary["vr"] = gogle.o;
		}
		Dictionary<string, object> dictionary2 = dictionary;
		if (num2 != rv)
		{
			dictionary2["mates"] = list2;
			dictionary2["teams"] = list3;
			dictionary2["addrs"] = list4;
		}
		if (flag2)
		{
			dictionary2["pos"] = from x in source
				where x.N("woperacji") == 1 && x["lat"] != null && x.S("id") != t.Id
				select new
				{
					d = x.S("id"),
					t = x.N("pozczas"),
					la = x.D("lat"),
					lo = x.D("lon"),
					acc = x.D("dokl"),
					hd = x.D("kurs"),
					sp = x.D("predk"),
					bat = x.N("bateria")
				};
		}
		return dictionary2;
		static string Naz(Wiersz w)
		{
			return (w.S("imie") + " " + w.S("nazwisko")).Trim();
		}
	}

	public (int, object) Przyjmij(HttpRequest q, JsonElement e)
	{
		Tel t = Kto(q.Headers.Authorization);
		if (t == null || t.St != "ok")
		{
			return (401, new
			{
				err = "Brak dostępu.",
				st = (t?.St ?? "brak")
			});
		}
		r.Hamuj("tel:" + t.Id, 400, 60);
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		Wiersz o = d.Biezaca(t.Sztab);
		if (o != null && o.S("stan") == "planowana" && o["lobby"] == null)
		{
			o = null;
		}
		if (o != null)
		{
			Uzgodnij(o);
		}
		int num = 0;
		if (e.TryGetProperty("ev", out var value) && value.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement x in value.EnumerateArray().Take(100))
			{
				string id = x.T("id", 40);
				if (id.Length < 8 || !id.All(char.IsAsciiLetterOrDigit))
				{
					dictionary[id] = "Zły numer wpisu.";
					continue;
				}
				try
				{
					if (b.Jeden("SELECT 1 x FROM zdarzenia WHERE id=?", id) == null)
					{
						dictionary[id] = b.Tx(() => Jedno(t, o, id, x));
					}
					else
					{
						dictionary[id] = "";
					}
				}
				catch (Blad blad)
				{
					dictionary[id] = blad.Message;
				}
				num++;
			}
		}
		if (e.TryGetProperty("pos", out var value2) && value2.ValueKind == JsonValueKind.Array && value2.GetArrayLength() > 0)
		{
			Pozycje(t, o, value2);
		}
		if (num > 0)
		{
			r.Zmiana(t.Sztab);
		}
		return (200, new
		{
			res = dictionary
		});
	}

	private void Pozycje(Tel t, Wiersz o, JsonElement ps)
	{
		if (o == null || b.Jeden("SELECT woperacji FROM telefony WHERE id=?", t.Id).N("woperacji") != 1)
		{
			return;
		}
		b.Tx(() =>
		{
			Wiersz wiersz = null;
			foreach (JsonElement item in ps.EnumerateArray().Take(500))
			{
				double? num = item.L("la");
				if (num.HasValue)
				{
					double valueOrDefault = num.GetValueOrDefault();
					num = item.L("lo");
					if (num.HasValue)
					{
						double valueOrDefault2 = num.GetValueOrDefault();
						if (!(Math.Abs(valueOrDefault) > 85.0) && !(Math.Abs(valueOrDefault2) > 180.0))
						{
							long num2 = (long)(item.L("t") ?? ((double)T));
							if (num2 > T + 60000)
							{
								num2 = T;
							}
							wiersz = new Wiersz
							{
								["la"] = valueOrDefault,
								["lo"] = valueOrDefault2,
								["t"] = num2,
								["acc"] = item.L("acc").GetValueOrDefault(),
								["alt"] = item.L("alt").GetValueOrDefault(),
								["sp"] = item.L("sp").GetValueOrDefault(),
								["hd"] = item.L("hd") ?? (-1.0),
								["bat"] = (long)(item.L("bat") ?? (-1.0))
							};
							b.W("INSERT OR IGNORE INTO slady(operacja,telefon,t,lat,lon) VALUES(?,?,?,?,?)", o.S("id"), t.Id, num2, valueOrDefault, valueOrDefault2);
						}
					}
				}
			}
			if (wiersz != null)
			{
				b.W("UPDATE telefony SET lat=?,lon=?,dokl=?,wys=?,predk=?,kurs=?,bateria=?,pozczas=? WHERE id=? AND coalesce(pozczas,0)<=?", wiersz["la"], wiersz["lo"], wiersz["acc"], wiersz["alt"], wiersz["sp"], wiersz["hd"], wiersz["bat"], wiersz["t"], t.Id, wiersz["t"]);
			}
			return 0;
		});
		wersjaPoz[t.Sztab] = Math.Max(T, Pv(t.Sztab) + 1);
	}

	private string Jedno(Tel t, Wiersz o, string id, JsonElement x)
	{
		string text = x.T("type", 20);
		string text2 = x.T("to", 60);
		JsonElement e = ((x.TryGetProperty("p", out var value) && value.ValueKind == JsonValueKind.Object) ? value : El(new { }));
		long czas = Math.Min((long)(x.L("t") ?? ((double)T)), T);
		Kto kto = r.Jako(t.Konto);
		if (text == "share")
		{
			return "";
		}
		NfcSztabu.WynikOdczytu nfc = null;
		if (text == "nfc")
		{
			nfc = NfcSztabu.Odczyt(b, kto, id, e, czas);
			// W lobby odczyt również zostaje w rejestrze; ponowna dostawa nie dubluje go.
			if (!nfc.Nowy || o == null || b.Jeden("SELECT woperacji FROM telefony WHERE id=?", t.Id).N("woperacji") != 1) return "";
		}
		if (o == null)
		{
			if (!(text == "op") && !(text == "cam"))
			{
				return "Nie ma teraz operacji. Poczekaj na następną.";
			}
			return "";
		}
		string op = o.S("id");
		double? la = null;
		double? lo = null;
		double? num = e.L("la");
		if (num.HasValue)
		{
			double valueOrDefault = num.GetValueOrDefault();
			num = e.L("lo");
			if (num.HasValue)
			{
				double valueOrDefault2 = num.GetValueOrDefault();
				if (Math.Abs(valueOrDefault) <= 85.0 && Math.Abs(valueOrDefault2) <= 180.0)
				{
					num = valueOrDefault;
					double? num2 = valueOrDefault2;
					lo = num2;
					la = num;
				}
			}
		}
		string text3 = e.T("file", 40);
		if (text3 != "" && b.Jeden("SELECT 1 x FROM pliki WHERE id=? AND sztab=?", text3, t.Sztab) == null)
		{
			return "plik";
		}
		string text4;
		if (text2 == "ALL")
		{
			text4 = "wszyscy";
		}
		else if (text2 == "LOBBY")
		{
			text4 = "lobby";
		}
		else
		{
			text4 = (text2.StartsWith("T:") ? ("j:" + t.Jedn) : "sztab");
		}
		string text5 = e.T("ref", 60);
		switch (text)
		{
		case "order.st":
		{
			string text14;
			string stan;
			switch (e.T("st", 10))
			{
			case "ok":
				text14 = "przyjęty";
				goto IL_04bd;
			case "work":
				text14 = "w toku";
				goto IL_04bd;
			case "done":
				text14 = "wykonany";
				goto IL_04bd;
			case "no":
				text14 = "odmowa";
				goto IL_04bd;
			default:
				throw new Blad(400, "Nieznany stan rozkazu.");
			case "read":
				break;
				IL_04bd:
				stan = text14;
				d.Odpowiedz(kto, text5, El(new
				{
					stan = stan,
					powod = e.T("text", 300, wymagane: false, null, wiele: true)
				}));
				if (text3 != "")
				{
					Wiad("k:" + kto.Id, "Zdjęcie do rozkazu", new
					{
						kind = "foto",
						file = text3,
						la = la,
						lo = lo
					});
				}
				break;
			}
			break;
		}
		case "msg":
		{
			if (text2.StartsWith("T:") && t.Jedn == null)
			{
				return "Nie masz jeszcze formacji. Napisz do sztabu.";
			}
			string kind = e.T("kind", 10);
			string text6 = e.T("text", 1000, wymagane: false, null, wiele: true);
			if (text6 == "" && text3 == "")
			{
				return "Pusta wiadomość.";
			}
			string kanal = ((text4 == "sztab") ? ("k:" + kto.Id) : text4);
			object dod;
			if (text3 != "")
			{
				dod = new
				{
					kind = kind,
					file = text3,
					sec = e.L("sec"),
					la = la,
					lo = lo
				};
			}
			else
			{
				dod = (la.HasValue ? new { la, lo } : null);
			}
			Wiad(kanal, text6, dod);
			break;
		}
		case "point":
		{
			if (!la.HasValue)
			{
				return "Brak współrzędnych punktu.";
			}
			if (b.Jeden("SELECT count(*) n FROM punkty WHERE operacja=?", op).N("n") >= 500)
			{
				return "Za dużo punktów na mapie.";
			}
			string text9 = e.T("n", 60, wymagane: true, "nazwa punktu");
			b.W("INSERT INTO punkty(id,operacja,rodzaj,nazwa,lat,lon,czas,autor) VALUES(?,?,?,?,?,?,?,?)", id, op, PktZ(e.T("k", 20)), text9, la, lo, czas, kto.Nazwa);
			Dz("rozstawienie", "Punkt z telefonu: " + text9);
			break;
		}
		case "area.st":
		{
			string text11 = e.Z("st", "stan sektora", "wolny", "wtoku", "gotowy");
			if (b.W("UPDATE obszary SET stan=?, stankto=? WHERE id=? AND operacja=?", text11, kto.Nazwa, text5, op) != 1)
			{
				return "Nie ma już tego sektora.";
			}
			string text12 = b.Jeden("SELECT nazwa FROM obszary WHERE id=?", text5).S("nazwa");
			string text13;
			if (text11 == "gotowy")
			{
				text13 = "przeszukany";
			}
			else
			{
				text13 = ((text11 == "wtoku") ? "w toku" : "wolny");
			}
			Dz("rozstawienie", "Sektor " + text12 + ": " + text13);
			break;
		}
		case "alarm":
		{
			string text10 = e.T("text", 300, wymagane: false, null, wiele: true);
			b.W("INSERT INTO alarmy(id,operacja,konto,nazwa,tresc,lat,lon,czas) VALUES(?,?,?,?,?,?,?,?)", id, op, kto.Id, t.W.S("znak") + ", " + kto.Nazwa, (text10 == "") ? "Potrzebna pomoc!" : text10, la, lo, czas);
			Dz("ALARM", "SOS: " + text10);
			Log.Pisz("ALARM z telefonu " + t.W.S("znak"));
			break;
		}
		case "nfc":
			Meld("NFC", new Dictionary<string, string>
			{
				["znacznik"] = nfc.Uid,
				["tresc"] = e.T("text", 200, wymagane: false, null, wiele: true),
				["stan"] = nfc.Stan,
				["nazwa"] = nfc.Nazwa
			}, (nfc.Uid + " " + nfc.Stan + " " + nfc.Nazwa).Trim());
			break;
		case "sitrep":
		{
			double? num3 = e.L("crew");
			object obj;
			if (num3.HasValue)
			{
				double valueOrDefault3 = num3.GetValueOrDefault();
				obj = $"Sprawnych osób: {valueOrDefault3:F0}. ";
			}
			else
			{
				obj = "";
			}
			string text7 = (string)obj;
			Dictionary<string, string> dictionary = new Dictionary<string, string> { ["sytuacja"] = e.T("text", 600, wymagane: true, "opis sytuacji", wiele: true) };
			string text8 = e.T("eq", 40);
			dictionary["dzialania"] = text7 + ((text8 != null && text8.Length > 0) ? ("Sprzęt: " + text8 + ".") : "");
			dictionary["potrzeby"] = e.T("need", 600, wymagane: false, null, wiele: true);
			Meld("SITREP", dictionary, Skroc(e.T("text", 600)));
			break;
		}
		case "report":
		{
			Dictionary<string, string> dictionary2 = new Dictionary<string, string>
			{
				["przebieg"] = e.T("run", 3000, wymagane: true, "przebieg misji", wiele: true),
				["problemy"] = e.T("prob", 1000, wymagane: false, null, wiele: true),
				["wnioski"] = e.T("concl", 1000, wymagane: false, null, wiele: true)
			};
			double? num4 = e.L("crew");
			dictionary2["osoby"] = ((!num4.HasValue) ? "" : num4.GetValueOrDefault().ToString("F0"));
			Meld("RAPORT", dictionary2, Skroc(e.T("run", 3000, wymagane: false, null, wiele: true)));
			break;
		}
		case "op":
		{
			bool flag = e.Tak("in");
			b.W("UPDATE telefony SET woperacji=? WHERE id=?", flag ? 1 : 0, t.Id);
			if (o.S("stan") == "planowana")
			{
				if (flag)
				{
					b.W("INSERT INTO lobby(operacja,konto,jednostka,gotowy,czas) VALUES(?,?,?,1,?) ON CONFLICT(operacja,konto) DO UPDATE SET gotowy=1", op, kto.Id, t.Jedn, T);
				}
				else
				{
					b.W("DELETE FROM lobby WHERE operacja=? AND konto=?", op, kto.Id);
				}
			}
			Dz("lobby", flag ? "Dołącza do operacji z telefonu" : "Wraca do lobby");
			wersjaPoz[t.Sztab] = Math.Max(T, Pv(t.Sztab) + 1);
			break;
		}
		case "scen.ok":
			Dz("lobby", "Zapoznał się ze scenariuszem");
			break;
		case "cam":
		{
			Kam kam = Kamera(t.Id);
			kam.Wlaczona = e.Tak("on") || e.L("on").GetValueOrDefault() == 1.0;
			kam.Prosba = 0L;
			if (!kam.Wlaczona)
			{
				kam.Klatka = null;
			}
			Dz("kamera", kam.Wlaczona ? "Kamera telefonu włączona" : "Kamera telefonu wyłączona");
			break;
		}
		case "cam.no":
			Kamera(t.Id).Prosba = 0L;
			Kamera(t.Id).Odmowa = T;
			Dz("kamera", "Odmowa podglądu z kamery");
			break;
		default:
			return "Sztab nie zna tego rodzaju wpisu.";
		case "alarm.ack":
			break;
		}
		Dodaj(op, id, "D:" + t.Id, t.W.S("znak"), text4, text, e.GetRawText(), czas);
		return "";
		void Dz(string rodz, string tr)
		{
			r.Dz(op, rodz, tr, kto.Nazwa, la, lo);
		}
		void Meld(string rodz, Dictionary<string, string> pola, string opis)
		{
			long num5 = b.Jeden("SELECT coalesce(max(numer),0)+1 n FROM meldunki WHERE operacja=?", op).N("n");
			b.W("INSERT INTO meldunki(id,operacja,numer,rodzaj,pola,lat,lon,autor,jednostka,czas) VALUES(?,?,?,?,?,?,?,?,?,?)", id, op, num5, rodz, JsonSerializer.Serialize(pola.Where((KeyValuePair<string, string> z) =>
			{
				string value2 = z.Value;
				return value2 != null && value2.Length > 0;
			}).ToDictionary(), J), la, lo, kto.Id, kto.Jednostka, czas);
			Dz("meldunek", Dowodzenie.Kod(rodz, num5) + ": " + opis);
		}
		void Wiad(string text15, string tr, object obj2)
		{
			b.W("INSERT INTO wiadomosci(id,operacja,kanal,autor,tresc,czas,dod) VALUES(?,?,?,?,?,?,?)", id, op, text15, kto.Id, tr, czas, (obj2 == null) ? null : JsonSerializer.Serialize(obj2, obj2.GetType(), J));
		}
	}

	private static string Skroc(string s)
	{
		if (s.Length <= 90)
		{
			return s;
		}
		return s.Substring(0, 90) + "…";
	}

	public void Wymagaj(HttpRequest q)
	{
		Tel tel = Kto(q.Headers.Authorization);
		if ((object)tel == null || !(tel.St == "ok"))
		{
			throw new Blad(401, "Brak dostępu.");
		}
	}

	public (int, object) Plik(HttpRequest q, string id, byte[] tresc)
	{
		Tel tel = Kto(q.Headers.Authorization);
		if (tel == null || tel.St != "ok")
		{
			return (401, new
			{
				err = "Brak dostępu.",
				st = "brak"
			});
		}
		int length = id.Length;
		if (length < 8 || length > 40 || false || !id.All(char.IsAsciiLetterOrDigit))
		{
			return (400, new
			{
				err = "Zły numer pliku."
			});
		}
		if (tresc == null)
		{
			byte[] array = DajPlik(tel.Sztab, id);
			if (array == null)
			{
				return (404, new
				{
					err = "Nie ma pliku."
				});
			}
			return (200, array);
		}
		r.Hamuj("plik:" + tel.Id, 60, 600);
		string text;
		if (tresc.Length > 12 && tresc[0] == byte.MaxValue && tresc[1] == 216)
		{
			text = "jpg";
		}
		else
		{
			text = ((tresc.Length > 12 && Encoding.ASCII.GetString(tresc, 4, 4) == "ftyp") ? "m4a" : null);
		}
		if (text == null)
		{
			return (415, new
			{
				err = "Sztab przyjmuje zdjęcia JPEG i nagrania głosu."
			});
		}
		if (b.Jeden("SELECT 1 x FROM pliki WHERE id=?", id) != null)
		{
			return (200, new
			{
				ok = true
			});
		}
		if (b.Jeden("SELECT coalesce(sum(rozmiar),0) n FROM pliki WHERE sztab=?", tel.Sztab).N("n") > 20000000000L)
		{
			return (413, new
			{
				err = "W sztabie skończyło się miejsce na pliki."
			});
		}
		Directory.CreateDirectory(KatPlikow);
		string text2 = Path.Combine(KatPlikow, id);
		File.WriteAllBytes(text2 + ".tmp", tresc);
		File.Move(text2 + ".tmp", text2, overwrite: true);
		b.W("INSERT INTO pliki(id,sztab,operacja,telefon,typ,rozmiar,czas) VALUES(?,?,?,?,?,?,?)", id, tel.Sztab, d.Biezaca(tel.Sztab)?.S("id"), tel.Id, text, tresc.Length, T);
		return (200, new
		{
			ok = true
		});
	}

	public byte[] DajPlik(string sztab, string id)
	{
		if (id.StartsWith("os"))
		{
			int num = id.IndexOf('v');
			if (num > 2)
			{
				return b.Jeden("SELECT foto FROM konta WHERE id=? AND sztab=?", id.Substring(2, num - 2), sztab)?.B("foto");
			}
		}
		if (b.Jeden("SELECT 1 x FROM pliki WHERE id=? AND sztab=?", id, sztab) == null)
		{
			return null;
		}
		string path = Path.Combine(KatPlikow, id);
		if (!File.Exists(path))
		{
			return null;
		}
		return File.ReadAllBytes(path);
	}

	private Kam Kamera(string id)
	{
		return kamery.GetOrAdd(id, (string _) => new Kam());
	}

	public (int, object) Klatka(HttpRequest q, byte[] jpg)
	{
		Tel tel = Kto(q.Headers.Authorization);
		if (tel == null || tel.St != "ok")
		{
			return (401, new
			{
				on = false
			});
		}
		Kam kam = Kamera(tel.Id);
		if (!kam.Wlaczona)
		{
			return (200, new
			{
				on = false,
				w = false
			});
		}
		if (jpg.Length < 100 || jpg[0] != byte.MaxValue || jpg[1] != 216)
		{
			return (415, new
			{
				on = true,
				w = false
			});
		}
		kam.Klatka = jpg;
		kam.Czas = T;
		int.TryParse(q.Query["r"], out kam.Obrot);
		kam.Nr++;
		return (200, new
		{
			on = true,
			w = (T - kam.Oglada < 6000)
		});
	}

	private Wiersz Moj(Kto k, string id)
	{
		return b.Jeden("SELECT * FROM telefony WHERE id=? AND sztab=?", id, k.Sztab) ?? throw new Blad(404, "Nie ma takiego telefonu.");
	}

	public object DajKlatke(Kto k, string id, int od)
	{
		Dow(k);
		Moj(k, id);
		Kam kam = Kamera(id);
		kam.Oglada = T;
		if (kam.Klatka == null || kam.Nr == od)
		{
			return new
			{
				nr = kam.Nr,
				wlaczona = kam.Wlaczona
			};
		}
		return new
		{
			nr = kam.Nr,
			wlaczona = kam.Wlaczona,
			obrot = kam.Obrot,
			czas = kam.Czas,
			foto = Convert.ToBase64String(kam.Klatka)
		};
	}

	public object KameraRozkaz(Kto k, string id, string co)
	{
		Dow(k);
		Wiersz wiersz = Moj(k, id);
		Wiersz wiersz2 = d.Biezaca(k.Sztab) ?? throw new Blad(409, "Nie ma operacji.");
		Kam kam = Kamera(id);
		if (co == "prosba")
		{
			kam.Prosba = T;
			Dodaj(wiersz2.S("id"), Rdzen.Id() + "c", "HQ:" + k.Id, k.Nazwa, "D:" + id, "cam.req", new { }, 0L);
		}
		else
		{
			kam.Wlaczona = false;
			kam.Prosba = 0L;
			kam.Klatka = null;
			Dodaj(wiersz2.S("id"), Rdzen.Id() + "c", "HQ:" + k.Id, k.Nazwa, "D:" + id, "cam.end", new { }, 0L);
		}
		r.Dz(wiersz2.S("id"), "kamera", ((co == "prosba") ? "Prośba o obraz: " : "Koniec podglądu: ") + wiersz.S("znak"), k.Nazwa);
		return Ok(k);
	}

	public RadioSztabu Radio;

	public Vr Vr;

	/// <summary>Kto pyta z gogli. Uprawnienia są takie, jak konta zalogowanego w telefonie, a nie operatora przy komputerze.</summary>
	public (string id, string znak, string model, Kto kto) DlaVr(HttpRequest q)
	{
		Tel t = Kto(q.Headers.Authorization);
		if (t == null || t.St != "ok")
		{
			throw new Blad(401, "Brak dostępu.", new { stan = "koniec" });
		}
		return (t.Id, t.W.S("znak"), t.W.S("model"), r.Jako(t.Konto));
	}

	public object Alarm(Kto k, string id, string co, JsonElement e)
	{
		if (id != null)
		{
			// SOS z radia: odpowiedź dla nadawcy, a gdy nie ma operacji, alarmu nie ma też w bazie
			Dow(k);
			Wiersz al = b.Jeden("SELECT a.konto FROM alarmy a JOIN operacje o ON o.id=a.operacja WHERE a.id=? AND o.sztab=?", id, k.Sztab);
			if (Radio.Potwierdz(k.Sztab, id, al?.S("konto"), k.Nazwa) && al == null)
			{
				return Ok(k);
			}
		}
		return b.Tx(() =>
		{
			Dow(k);
			Wiersz wiersz = d.Biezaca(k.Sztab) ?? throw new Blad(409, "Nie ma operacji.");
			if (id == null)
			{
				string text = Rdzen.Id();
				double? num = null;
				double? num2 = null;
				if (e.Jest("lat"))
				{
					(double, double) tuple = e.Wsp();
					double? num3 = tuple.Item1;
					double? num4 = tuple.Item2;
					num = num3;
					num2 = num4;
				}
				b.W("INSERT INTO alarmy(id,operacja,konto,nazwa,tresc,lat,lon,czas,potwierdzil,potwierdzono) VALUES(?,?,?,?,?,?,?,?,?,?)", text, wiersz.S("id"), k.Id, k.Nazwa, e.T("tresc", 300, wymagane: true, "treść alarmu", wiele: true), num, num2, T, k.Nazwa, T);
				r.Dz(wiersz.S("id"), "ALARM", "Alarm ze sztabu: " + e.T("tresc", 300), k.Nazwa, num, num2);
				return Ok(k, new
				{
					id = text
				});
			}
			Wiersz wiersz2 = b.Jeden("SELECT * FROM alarmy WHERE id=? AND operacja=?", id, wiersz.S("id")) ?? throw new Blad(404, "Nie ma takiego alarmu.");
			if (co == "odwolaj")
			{
				b.W("UPDATE alarmy SET odwolano=?, potwierdzil=coalesce(potwierdzil,?), potwierdzono=coalesce(potwierdzono,?) WHERE id=?", T, k.Nazwa, T, id);
			}
			else
			{
				b.W("UPDATE alarmy SET potwierdzil=?, potwierdzono=? WHERE id=? AND potwierdzono IS NULL", k.Nazwa, T, id);
			}
			r.Dz(wiersz.S("id"), "ALARM", ((co == "odwolaj") ? "Odwołano alarm: " : "Potwierdzono alarm: ") + wiersz2.S("nazwa"), k.Nazwa);
			return Ok(k);
		});
	}

	public Dictionary<string, object> DlaSztabu(Kto k, Wiersz o)
	{
		string text = o?.S("id");
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		dictionary["wersjapoz"] = Pv(k.Sztab);
		dictionary["alarmy"] = ((text == null) ? ((object)Array.Empty<object>()) : ((object)b.Q("SELECT * FROM alarmy WHERE operacja=? ORDER BY czas DESC LIMIT 50", text)));
		Dictionary<string, object> dictionary2 = dictionary;
		if (!k.Dowodzi)
		{
			return dictionary2;
		}
		dictionary2["alarmy"] = Radio.Alarmy(k.Sztab, (dictionary["alarmy"] as List<Wiersz>) ?? new List<Wiersz>());
		dictionary2["telefony"] = Lista(k.Sztab);
		dictionary2["zaproszenia"] = b.Q("SELECT id,nazwa,czas,wygasa,uzyto,max,autor,odwolane FROM zaproszenia WHERE sztab=? AND odwolane IS NULL AND wygasa>? ORDER BY czas DESC", k.Sztab, T);
		dictionary2["przeczytali"] = ((text == null) ? new List<string>() : (from x in b.Q("SELECT DISTINCT t.konto FROM zdarzenia z JOIN telefony t ON 'D:'||t.id=z.autor WHERE z.operacja=? AND z.typ='scen.ok'", text)
			select x.S("konto")).ToList());
		return dictionary2;
	}

	private List<object> Lista(string sztab)
	{
		return ((IEnumerable<Wiersz>)b.Q("SELECT t.id,t.konto,t.znak,t.funkcja,t.model,t.lat,t.lon,t.dokl,t.wys,t.predk,t.kurs,t.bateria,t.pozczas,t.woperacji,t.zgoda,u.ostatnio,u.odlaczono FROM telefony t JOIN urzadzenia u ON u.id=t.id AND u.konto=t.konto WHERE t.sztab=? ORDER BY t.znak", sztab)).Select((Func<Wiersz, object>)((Wiersz x) =>
		{
			Kam kam = Kamera(x.S("id"));
			x["kamera"] = (kam.Wlaczona ? "wlaczona" : ((kam.Prosba > 0 && T - kam.Prosba < 120000) ? "prosba" : ((kam.Odmowa > 0 && T - kam.Odmowa < 60000) ? "odmowa" : "")));
			return x;
		})).ToList();
	}

	public object Pozycje(Kto k, long od, JsonElement e)
	{
		Dow(k);
		long num = Pv(k.Sztab);
		if (num != od)
		{
			return new
			{
				v = num,
				telefony = Lista(k.Sztab)
			};
		}
		return new
		{
			v = num
		};
	}

	public object Slady(Kto k)
	{
		Dow(k);
		Wiersz wiersz = d.Biezaca(k.Sztab);
		if (wiersz != null)
		{
			return (from x in b.Q("SELECT telefon, t, lat, lon FROM slady WHERE operacja=? AND t>? ORDER BY telefon, t", wiersz.S("id"), T - 21600000)
				group x by x.S("telefon")).ToDictionary((IGrouping<string, Wiersz> g) => g.Key, (IGrouping<string, Wiersz> g) =>
			{
				List<Wiersz> l = g.ToList();
				int s = Math.Max(1, l.Count / 400);
				return (from x in l.Where((Wiersz _, int i) => i % s == 0 || i == l.Count - 1)
					select new double?[2]
					{
						x.D("lat"),
						x.D("lon")
					}).ToList();
			});
		}
		return new { };
	}

	public object Dolaczanie(JsonElement e, string ip)
	{
		return Dolacz(e, ip);
	}

	public void Koniec(string sztab)
	{
		b.W("UPDATE telefony SET woperacji=0, lat=NULL, lon=NULL WHERE sztab=?", sztab);
		foreach (Wiersz item in b.Q("SELECT id FROM telefony WHERE sztab=?", sztab))
		{
			if (kamery.TryGetValue(item.S("id"), out var value))
			{
				value.Wlaczona = false;
				value.Klatka = null;
			}
		}
		wersjaPoz[sztab] = Math.Max(T, Pv(sztab) + 1);
	}
}
