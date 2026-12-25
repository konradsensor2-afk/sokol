using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace GForce.Usluga;

public sealed class Sluzby(Rdzen r, Dowodzenie d, Siec siec, string dane)
{
	private readonly Baza b = r.B;

	private static readonly JsonSerializerOptions J = new JsonSerializerOptions(JsonSerializerDefaults.Web);

	private static readonly string[] Rodzaje = new string[6] { "policja", "straz", "pogotowie", "wojsko", "gopr", "inna" };

	private static readonly string[] Typy = new string[4] { "pozycja", "punkt", "meldunek", "prosba" };

	private static readonly string[] Punkty = new string[9] { "punkt", "slad", "ostatni", "zagrozenie", "przeszkoda", "medyczny", "zbiorka", "kontrolny", "ladowisko" };

	private static readonly Dictionary<string, string> Pliki = new Dictionary<string, string>
	{
		["sluzba.js"] = "application/javascript; charset=utf-8",
		["wspolne.js"] = "application/javascript; charset=utf-8",
		["leaflet.js"] = "application/javascript; charset=utf-8",
		["sluzba.css"] = "text/css; charset=utf-8",
		["leaflet.css"] = "text/css; charset=utf-8",
		["fonts.css"] = "text/css; charset=utf-8",
		["barlow-semi-condensed-latin-500-normal.woff2"] = "font/woff2",
		["barlow-semi-condensed-latin-600-normal.woff2"] = "font/woff2",
		["barlow-semi-condensed-latin-700-normal.woff2"] = "font/woff2",
		["barlow-semi-condensed-latin-ext-500-normal.woff2"] = "font/woff2",
		["barlow-semi-condensed-latin-ext-600-normal.woff2"] = "font/woff2",
		["barlow-semi-condensed-latin-ext-700-normal.woff2"] = "font/woff2"
	};

	private static long T => Rdzen.Teraz;

	private static void Dow(Kto k)
	{
		if (!k.Dowodzi)
		{
			throw new Blad(403, "Służbami zarządza administrator lub sztabowiec.");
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

	public object Utworz(Kto k, JsonElement e)
	{
		Dow(k);
		if (siec.Certyfikat == null)
		{
			throw new Blad(409, "Serwer nie przyjmuje połączeń z sieci. Uruchom instalator i wybierz „Serwer główny”.");
		}
		r.Hamuj("sluzba:" + k.Id, 20, 600);
		string text = e.T("nazwa", 40, wymagane: true, "nazwa służby");
		string text2 = e.Z("rodzaj", "rodzaj służby", Rodzaje);
		int num = (int)Math.Clamp(e.L("dni") ?? 1.0, 1.0, 60.0);
		if (b.Jeden("SELECT count(*) n FROM sluzby WHERE sztab=? AND odwolane IS NULL AND wygasa>?", k.Sztab, T).N("n") >= 30)
		{
			throw new Blad(409, "Osiągnięto limit 30 czynnych linków.");
		}
		string text3 = Rdzen.Token();
		string text4 = Rdzen.Id();
		b.W("INSERT INTO sluzby(id,sztab,nazwa,rodzaj,skrot,czas,wygasa,autor,ludzie) VALUES(?,?,?,?,?,?,?,?,?)", text4, k.Sztab, text, text2, Rdzen.Skrot(text3), T, T + (long)num * 86400000L, k.Nazwa, e.Tak("ludzie") ? 1 : 0);
		r.Hist(k.Sztab, k, "link dla służby", null, text, "wykonano", $"ważny {num} dni");
		return Ok(k, new
		{
			id = text4,
			linki = Linki(text3),
			wygasa = T + (long)num * 86400000L
		});
	}

	public object Odnow(Kto k, string id)
	{
		Dow(k);
		string text = Rdzen.Token();
		if (b.W("UPDATE sluzby SET skrot=? WHERE id=? AND sztab=? AND odwolane IS NULL", Rdzen.Skrot(text), id, k.Sztab) != 1)
		{
			throw new Blad(404, "Nie ma takiego linku.");
		}
		return Ok(k, new
		{
			id = id,
			linki = Linki(text),
			wygasa = b.Jeden("SELECT wygasa FROM sluzby WHERE id=?", id).N("wygasa")
		});
	}

	private List<string> Linki(string tok)
	{
		return siec.Adresy().Select((string a) =>
		{
			string text;
			if (!a.EndsWith(":443"))
			{
				text = a;
			}
			else
			{
				text = a.Substring(0, a.Length - 4);
			}
			return text + "/s/#" + tok;
		}).ToList();
	}

	public object Odwolaj(Kto k, string id)
	{
		Dow(k);
		Wiersz wiersz = b.Jeden("SELECT nazwa FROM sluzby WHERE id=? AND sztab=? AND odwolane IS NULL", id, k.Sztab) ?? throw new Blad(404, "Nie ma takiego linku.");
		b.W("UPDATE sluzby SET odwolane=? WHERE id=?", T, id);
		r.Hist(k.Sztab, k, "wyłączenie linku służby", null, wiersz.S("nazwa"), "wykonano");
		return Ok(k);
	}

	public object Decyzja(Kto k, string id, string co, JsonElement e)
	{
		Dow(k);
		return b.Tx(() =>
		{
			Wiersz wiersz = b.Jeden("SELECT z.*, s.nazwa sluzbanazwa FROM zgloszenia z JOIN operacje o ON o.id=z.operacja JOIN sluzby s ON s.id=z.sluzba WHERE z.id=? AND o.sztab=? AND o.stan<>'zakończona'", id, k.Sztab) ?? throw new Blad(404, "Nie ma takiego zgłoszenia.");
			if (wiersz.S("stan") != "czeka")
			{
				throw new Blad(409, "Ktoś już rozpatrzył to zgłoszenie.");
			}
			string text = wiersz.S("operacja");
			string text2 = wiersz.S("sluzbanazwa");
			string text3 = e.T("uwagi", 300);
			if (co == "odrzuc")
			{
				b.W("UPDATE zgloszenia SET stan='odrzucone', kto=?, kiedy=?, uwagi=? WHERE id=?", k.Nazwa, T, text3, id);
				r.Dz(text, "służba", "Odrzucono zgłoszenie, " + text2 + ": " + Opis(wiersz), k.Nazwa, wiersz.D("lat"), wiersz.D("lon"));
				return Ok(k);
			}
			string text4 = e.T("dokogo", 60);
			if (text4 == "")
			{
				text4 = "wszyscy";
			}
			string text5 = e.T("tresc", 2000, wymagane: false, null, wiele: true);
			if (text5 == "")
			{
				text5 = wiersz.S("tresc") ?? "";
			}
			string text6 = wiersz.S("typ");
			string text7 = wiersz.S("nazwa");
			double? num = wiersz.D("lat");
			double? num2 = wiersz.D("lon");
			string text8 = null;
			if (num.HasValue && text6 != "prosba")
			{
				if (text6 == "pozycja")
				{
					foreach (Wiersz item in b.Q("SELECT id, punkt FROM zgloszenia WHERE operacja=? AND sluzba=? AND typ='pozycja' AND nazwa=? AND punkt IS NOT NULL", text, wiersz.S("sluzba"), text7))
					{
						b.W("DELETE FROM punkty WHERE id=?", item.S("punkt"));
						b.W("UPDATE zgloszenia SET punkt=NULL WHERE id=?", item.S("id"));
					}
				}
				if (b.Jeden("SELECT count(*) n FROM punkty WHERE operacja=?", text).N("n") >= 500)
				{
					throw new Blad(409, "Za dużo punktów na mapie. Usuń niepotrzebne.");
				}
				text8 = Rdzen.Id();
				string text9 = ((text6 == "punkt") ? (text7 + " (" + text2 + ")") : ((!(text6 == "pozycja")) ? (text2 + ": " + ((text7 != "") ? text7 : Skr(text5, 30))) : ((text7 == "" || text7 == text2) ? text2 : (text2 + ": " + text7))));
				b.W("INSERT INTO punkty(id,operacja,rodzaj,nazwa,lat,lon,czas,autor) VALUES(?,?,?,?,?,?,?,?)", text8, text, (text6 == "punkt") ? wiersz.S("rodzaj") : "sluzba", text9, num, num2, T, text2);
			}
			if (text6 == "prosba")
			{
				d.NowyRozkaz(k, JsonSerializer.SerializeToElement(new
				{
					rodzaj = "FRAGO",
					pilnosc = ((wiersz.N("pilne") == 1) ? "pilny" : "rutynowy"),
					dokogo = text4,
					tresc = ((text5 == "") ? text7 : text5),
					obszar = "",
					lat = num,
					lon = num2,
					miejsce = (num.HasValue ? (text2 + ": " + ((text7 != "") ? text7 : "wskazane miejsce")) : "")
				}, J));
			}
			else if (text6 == "meldunek" || wiersz["plik"] != null || (text5 != "" && text6 != "pozycja"))
			{
				string text10 = $"{text2.ToUpper()}{((wiersz.N("pilne") == 1) ? ", PILNE" : "")}: {((text7 != "" && !text5.StartsWith(text7)) ? (text7 + ". ") : "")}{text5}".Trim();
				string text11 = wiersz.S("plik");
				object obj = ((text11 != null) ? ((object)new
				{
					kind = "foto",
					file = text11,
					la = num,
					lo = num2
				}) : ((object)(num.HasValue ? new
				{
					la = num,
					lo = num2
				} : null)));
				b.W("INSERT INTO wiadomosci(id,operacja,kanal,autor,tresc,czas,dod) VALUES(?,?,?,?,?,?,?)", Rdzen.Id(), text, text4, k.Id, text10, T, (obj == null) ? null : JsonSerializer.Serialize(obj, obj.GetType(), J));
			}
			b.W("UPDATE zgloszenia SET stan='przyjęte', kto=?, kiedy=?, uwagi=?, punkt=? WHERE id=?", k.Nazwa, T, text3, text8, id);
			r.Dz(text, "służba", "Przyjęto zgłoszenie, " + text2 + ": " + Opis(wiersz), k.Nazwa, num, num2);
			return Ok(k);
		});
	}

	private static string Skr(string s, int n)
	{
		if ((s = (s ?? "").Replace('\n', ' ')).Length > n)
		{
			return s.Substring(0, n - 1).TrimEnd() + "…";
		}
		return s;
	}

	private static string Opis(Wiersz z)
	{
		return Skr((z.S("nazwa") + ((z.S("nazwa") != "" && z.S("tresc") != "") ? ". " : "") + z.S("tresc")).Trim(), 90);
	}

	public Dictionary<string, object> DlaSztabu(Kto k, Wiersz o)
	{
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		if (!k.Dowodzi)
		{
			return dictionary;
		}
		dictionary["sluzby"] = b.Q("SELECT id,nazwa,rodzaj,czas,wygasa,autor,ludzie,ostatnio FROM sluzby WHERE sztab=? AND odwolane IS NULL AND wygasa>? ORDER BY nazwa", k.Sztab, T);
		dictionary["zgloszenia"] = ((o == null) ? new List<Wiersz>() : b.Q("SELECT z.*, s.nazwa sluzbanazwa, s.rodzaj sluzbarodzaj FROM zgloszenia z JOIN sluzby s ON s.id=z.sluzba WHERE z.operacja=? AND z.stan<>'wycofane' ORDER BY z.stan='czeka' DESC, z.czas DESC LIMIT 200", o.S("id")));
		return dictionary;
	}

	private Wiersz Ja(HttpRequest q, string ip)
	{
		string text = q.Headers.Authorization.ToString();
		object obj;
		if (text.StartsWith("Bearer "))
		{
			int length = text.Length;
			if (length > 30 && length < 100)
			{
				Baza baza = b;
				object[] array = new object[1];
				string text2 = text;
				array[0] = Rdzen.Skrot(text2.Substring(7, text2.Length - 7));
				obj = baza.Jeden("SELECT * FROM sluzby WHERE skrot=?", array);
				goto IL_006d;
			}
		}
		obj = null;
		goto IL_006d;
		IL_006d:
		Wiersz wiersz = (Wiersz)obj;
		if (wiersz == null || wiersz["odwolane"] != null || wiersz.N("wygasa") < T)
		{
			r.Hamuj("zlylink:" + ip, 60, 600);
			throw new Blad(401, (wiersz == null) ? "Ten link jest nieprawidłowy. Poproś sztab o nowy." : "Ten link już nie działa. Poproś sztab o nowy.");
		}
		r.SprawdzWaznosc(wiersz.S("sztab"));
		if (T - wiersz.N("ostatnio") > 20000)
		{
			b.W("UPDATE sluzby SET ostatnio=? WHERE id=?", T, wiersz.S("id"));
			r.Zmiana(wiersz.S("sztab"));
		}
		return wiersz;
	}

	private Wiersz Op(Wiersz s)
	{
		Wiersz wiersz = d.Biezaca(s.S("sztab"));
		if (wiersz == null || !(wiersz.S("stan") == "planowana") || wiersz["lobby"] != null)
		{
			return wiersz;
		}
		return null;
	}

	public async Task Obsluz(HttpContext c, string[] p, string ip)
	{
		HttpRequest q = c.Request;
		if (!siec.Czynny)
		{
			throw new Blad(503, "Ten serwer teraz nie prowadzi.");
		}
		c.Response.Headers["X-Content-Type-Options"] = "nosniff";
		c.Response.Headers["Referrer-Policy"] = "no-referrer";
		c.Response.Headers["X-Frame-Options"] = "DENY";
		string text = ((p.Length > 1) ? p[1] : "");
		if (text != "api")
		{
			if (q.Method != "GET")
			{
				throw new Blad(404, "Nie ma takiego adresu.");
			}
			if (text == "" && !q.Path.Value.EndsWith('/'))
			{
				c.Response.Redirect("/s/");
				return;
			}
			string text2 = ((text == "") ? "sluzba.html" : text);
			if (text != "" && !Pliki.ContainsKey(text))
			{
				throw new Blad(404, "Nie ma takiego adresu.");
			}
			using Stream s = typeof(Sluzby).Assembly.GetManifestResourceStream("www/" + text2) ?? throw new Blad(404, "Nie ma takiego adresu.");
			c.Response.ContentType = ((text == "") ? "text/html; charset=utf-8" : Pliki[text]);
			c.Response.Headers.CacheControl = ((text.EndsWith("woff2") || text.StartsWith("leaflet")) ? "max-age=86400" : "no-cache");
			c.Response.Headers["Content-Security-Policy"] = "default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob: https://mapy.geoportal.gov.pl https://tile.openstreetmap.org; font-src 'self' data:; connect-src 'self' https://services.gugik.gov.pl https://nominatim.openstreetmap.org; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
			await s.CopyToAsync(c.Response.Body);
			return;
		}
		Wiersz ja = Ja(q, ip);
		string text3 = ((p.Length > 2) ? p[2] : "");
		object obj;
		switch (q.Method + " " + text3)
		{
		case "GET stan":
			obj = await Task.Run(() => Stan(ja, q.Query["v"]));
			break;
		case "GET plik":
		{
			string text4 = ((p.Length > 3) ? p[3] : "");
			if (b.Jeden("SELECT 1 x FROM zgloszenia WHERE plik=? AND sluzba=?", text4, ja.S("id")) == null)
			{
				throw new Blad(404, "Nie ma pliku.");
			}
			byte[] array = await File.ReadAllBytesAsync(Path.Combine(dane, "pliki", text4));
			c.Response.ContentType = "image/jpeg";
			await c.Response.Body.WriteAsync(array);
			return;
		}
		case "POST zglos":
		{
			JsonElement e2 = await Json(c, 20000L);
			obj = await Task.Run(() => Zglos(ja, e2));
			break;
		}
		case "POST wycofaj":
		{
			JsonElement e = await Json(c, 2000L);
			if (b.W("UPDATE zgloszenia SET stan='wycofane', kiedy=? WHERE id=? AND sluzba=? AND stan='czeka'", T, e.T("id", 40), ja.S("id")) != 1)
			{
				throw new Blad(409, "Sztab już rozpatrzył to zgłoszenie.");
			}
			r.Zmiana(ja.S("sztab"));
			obj = new
			{
				ok = true
			};
			break;
		}
		case "POST foto":
		{
			Wiersz ja2 = ja;
			obj = Foto(ja2, await Cialo(c, 4000000L));
			break;
		}
		default:
			throw new Blad(404, "Nie ma takiego adresu.");
		}
		c.Response.ContentType = "application/json; charset=utf-8";
		await c.Response.Body.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(obj, obj.GetType(), J));
	}

	private static async Task<byte[]> Cialo(HttpContext c, long max)
	{
		c.Features.Get<IHttpMaxRequestBodySizeFeature>().MaxRequestBodySize = max;
		using MemoryStream m = new MemoryStream();
		await c.Request.Body.CopyToAsync(m);
		return m.ToArray();
	}

	private static async Task<JsonElement> Json(HttpContext c, long max)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse((ReadOnlyMemory<byte>)(await Cialo(c, max)), default(JsonDocumentOptions));
			if (jsonDocument.RootElement.ValueKind != JsonValueKind.Object)
			{
				throw new Blad(400, "Błędne żądanie.");
			}
			return jsonDocument.RootElement.Clone();
		}
		catch (JsonException)
		{
			throw new Blad(400, "Błędne żądanie.");
		}
	}

	private object Foto(Wiersz ja, byte[] f)
	{
		r.Hamuj("slfoto:" + ja.S("id"), 30, 600);
		if (f.Length < 200 || f[0] != byte.MaxValue || f[1] != 216)
		{
			throw new Blad(415, "Sztab przyjmuje zdjęcia JPEG.");
		}
		if (b.Jeden("SELECT coalesce(sum(rozmiar),0) n FROM pliki WHERE sztab=?", ja.S("sztab")).N("n") > 20000000000L)
		{
			throw new Blad(413, "W sztabie skończyło się miejsce na pliki.");
		}
		string text = Rdzen.Id() + Rdzen.Id();
		string text2 = Path.Combine(dane, "pliki");
		Directory.CreateDirectory(text2);
		File.WriteAllBytes(Path.Combine(text2, text), f);
		b.W("INSERT INTO pliki(id,sztab,operacja,telefon,typ,rozmiar,czas) VALUES(?,?,?,?,?,?,?)", text, ja.S("sztab"), Op(ja)?.S("id"), "sl:" + ja.S("id"), "jpg", f.Length, T);
		return new
		{
			id = text
		};
	}

	private object Zglos(Wiersz ja, JsonElement e)
	{
		r.Hamuj("slzgl:" + ja.S("id"), 60, 300);
		string typ = e.Z("typ", "rodzaj zgłoszenia", Typy);
		string osoba = e.T("osoba", 80, wymagane: true, "kto zgłasza");
		string nazwa = e.T("nazwa", 50);
		string tresc = e.T("tresc", 1000, wymagane: false, null, wiele: true);
		string rodz = ((typ == "punkt") ? e.Z("rodzaj", "rodzaj punktu", Punkty) : "");
		double? la = null;
		double? lo = null;
		if (e.Jest("lat"))
		{
			(double lat, double lon) tuple = e.Wsp();
			double item = tuple.lat;
			double item2 = tuple.lon;
			la = Math.Round(item, 6);
			lo = Math.Round(item2, 6);
		}
		string text = typ;
		bool flag = ((text == "pozycja" || text == "punkt") ? true : false);
		if (flag && !la.HasValue)
		{
			throw new Blad(400, "Wskaż miejsce na mapie.");
		}
		if (typ == "punkt" && nazwa == "")
		{
			throw new Blad(400, "Nazwij punkt.");
		}
		text = typ;
		flag = ((text == "meldunek" || text == "prosba") ? true : false);
		if (flag && tresc == "")
		{
			throw new Blad(400, (typ == "prosba") ? "Napisz, o co prosicie." : "Napisz treść meldunku.");
		}
		string plik = e.T("plik", 40);
		if (plik != "" && b.Jeden("SELECT 1 x FROM pliki WHERE id=? AND telefon=?", plik, "sl:" + ja.S("id")) == null)
		{
			throw new Blad(400, "Zdjęcie nie dotarło. Dodaj je ponownie.");
		}
		return b.Tx(() =>
		{
			Wiersz wiersz = Op(ja) ?? throw new Blad(409, "Sztab nie prowadzi teraz operacji.");
			if (b.Jeden("SELECT count(*) n FROM zgloszenia WHERE operacja=? AND sluzba=? AND stan='czeka'", wiersz.S("id"), ja.S("id")).N("n") >= 40)
			{
				throw new Blad(429, "40 zgłoszeń czeka na sztab. Poczekaj na odpowiedź.");
			}
			if (typ == "pozycja")
			{
				b.W("UPDATE zgloszenia SET stan='wycofane', kiedy=? WHERE operacja=? AND sluzba=? AND typ='pozycja' AND nazwa=? AND stan='czeka'", T, wiersz.S("id"), ja.S("id"), nazwa);
			}
			string text2 = Rdzen.Id();
			b.W("INSERT INTO zgloszenia(id,operacja,sluzba,osoba,typ,rodzaj,nazwa,tresc,pilne,lat,lon,plik,czas,stan) VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,'czeka')", text2, wiersz.S("id"), ja.S("id"), osoba, typ, rodz, nazwa, tresc, e.Tak("pilne") ? 1 : 0, la, lo, (plik == "") ? null : plik, T);
			r.Dz(wiersz.S("id"), "służba", "Zgłoszenie, " + ja.S("nazwa") + ": " + Skr((nazwa + " " + tresc).Trim(), 90), osoba, la, lo);
			r.Zmiana(ja.S("sztab"));
			return new
			{
				id = text2
			};
		});
	}

	private object Stan(Wiersz ja, string v)
	{
		string text = ja.S("sztab");
		Wiersz wiersz = Op(ja);
		string text2 = wiersz?.S("id");
		object obj = new
		{
			sluzba = new
			{
				nazwa = ja.S("nazwa"),
				rodzaj = ja.S("rodzaj"),
				wygasa = ja.N("wygasa"),
				ludzie = (ja.N("ludzie") == 1)
			},
			sztab = b.Jeden("SELECT nazwa FROM sztaby WHERE id=?", text).S("nazwa"),
			operacja = ((wiersz == null) ? null : new
			{
				id = text2,
				nazwa = wiersz.S("kryptonim"),
				stan = wiersz.S("stan"),
				rodzaj = wiersz.S("rodzaj"),
				miejsce = wiersz.S("miejsce"),
				lat = wiersz.D("lat"),
				lon = wiersz.D("lon"),
				promien = wiersz.N("promien")
			}),
			punkty = ((text2 == null) ? new List<Wiersz>() : b.Q("SELECT id, rodzaj, nazwa, lat, lon FROM punkty WHERE operacja=? ORDER BY czas", text2)),
			obszary = ((text2 == null) ? new List<Wiersz>() : b.Q("SELECT id, nazwa, rodzaj, ksztalt, stan FROM obszary WHERE operacja=? ORDER BY czas", text2)),
			ludzie = ((text2 == null || ja.N("ludzie") != 1) ? new List<Wiersz>() : b.Q("SELECT t.znak, t.lat, t.lon, t.pozczas FROM telefony t JOIN urzadzenia u ON u.id=t.id AND u.konto=t.konto WHERE t.sztab=? AND t.woperacji=1 AND t.lat IS NOT NULL AND u.odlaczono IS NULL", text)),
			zgloszenia = ((text2 == null) ? new List<Wiersz>() : b.Q("SELECT id, typ, rodzaj, nazwa, tresc, pilne, lat, lon, plik, czas, stan, uwagi, osoba, kiedy FROM zgloszenia WHERE operacja=? AND sluzba=? AND stan<>'wycofane' ORDER BY czas DESC LIMIT 100", text2, ja.S("id")))
		};
		string text3 = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(obj, obj.GetType(), J))).Substring(0, 16);
		if (!(text3 == v))
		{
			return new
			{
				v = text3,
				czas = T,
				d = obj
			};
		}
		return new
		{
			v = text3,
			czas = T,
			bezzmian = true
		};
	}
}
