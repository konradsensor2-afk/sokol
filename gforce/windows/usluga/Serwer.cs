using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using GForce.Usluga;
using GForce.Wspolne;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

public sealed class Serwer : IDisposable
{
	public static readonly string Wersja = typeof(Serwer).Assembly.GetName().Version.ToString(3);

	private static readonly JsonSerializerOptions J = new JsonSerializerOptions(JsonSerializerDefaults.Web);

	private readonly WebApplication app;

	private readonly Baza b;

	private readonly Podpis tozsamosc;

	private readonly Timer zegar;

	private readonly Zapisy zap;

	private readonly Dwuskladnikowe dwa;

	private readonly Diagnostyka diag;

	private readonly Magazyn mag;

	private readonly Odtworz odt;

	private readonly Siec siec;

	private readonly Zapas zapas;

	private readonly Sluzby slu;

	private readonly Zrodla zro;

	private readonly RadioSztabu radio;

	private readonly StrazSztabu straz;

	private readonly Raport raport;

	private readonly Vr vr;

	private readonly VrModul vrModul;

	private static bool Wolny(int port)
	{
		try
		{
			TcpListener tcpListener = new TcpListener(IPAddress.Any, port);
			tcpListener.Start();
			tcpListener.Stop();
			return true;
		}
		catch (SocketException)
		{
			return false;
		}
	}

	public Serwer(string dane, int port)
	{
		Serwer serwer = this;
		string[] array = new string[4] { "baza", "kopie", "klucze", "dziennik" };
		foreach (string path in array)
		{
			Directory.CreateDirectory(Path.Combine(dane, path));
		}
		Log.Otworz(dane);
		Log.Pisz($"Start usługi {Wersja}, port {port}");
		string text = Zapisy.PrzyStarcie(dane);
		if (text != null)
		{
			Log.Pisz(text);
		}
		b = new Baza(Path.Combine(dane, "baza", "sokol.db"));
		string text2 = Schemat.Aktualizuj(b, Path.Combine(dane, "kopie"));
		if (text2 != null)
		{
			Log.Pisz("Kopia bazy przed migracją: " + text2);
		}
		Log.Pisz($"Baza gotowa, wersja {Schemat.Wersja(b)}, SQLite {Baza.Wersja}");
		Rdzen r = new Rdzen(b, dane);
		if (!File.Exists(r.PlikKlucza))
		{
			r.NowyKlucz();
		}
		tozsamosc = Tozsamosc(dane);
		string publiczny = Klucz();
		Nadania nad = new Nadania(r, publiczny);
		dwa = new Dwuskladnikowe(r);
		mag = new Magazyn(r);
		Konta k = new Konta(r, dwa);
		Dowodzenie d1 = new Dowodzenie(r);
		Lobby lob = new Lobby(r, d1);
		zap = new Zapisy(r, dane, text);
		Czuwanie.Start(b);
		_ = nad.Instalacja;
		siec = new Siec(dane);
		Telefony tel = new Telefony(r, d1, siec, dane, k);
		zapas = new Zapas(r, siec, zap, k, dane);
		diag = new Diagnostyka(r, siec, zap, dane, Wersja);
		slu = new Sluzby(r, d1, siec, dane);
		zro = new Zrodla(r, siec);
		radio = new RadioSztabu(r, d1, Path.Combine(dane, "klucze", "radio.json"));
		tel.Radio = (d1.Radio = radio);
		straz = new StrazSztabu(r, d1, Path.Combine(dane, "klucze"));
		raport = new Raport(r, d1, tel);
		odt = new Odtworz(r, d1);
		vrModul = new VrModul(dane);
		vr = new Vr(r, d1, siec, dane, vrModul);
		radio.Start();
		Zrodla.Sprzatnij();
		if (siec.Certyfikat != null && !Wolny(siec.U.Port))
		{
			Log.Pisz($"BŁĄD sieci: port {siec.U.Port} zajmuje inny program");
			siec.Zablokuj($"Port {siec.U.Port} zajmuje inny program.");
		}
		WebApplicationBuilder webApplicationBuilder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
		{
			ContentRootPath = AppContext.BaseDirectory
		});
		webApplicationBuilder.Logging.ClearProviders();
		webApplicationBuilder.WebHost.UseKestrelHttpsConfiguration();
		webApplicationBuilder.WebHost.ConfigureKestrel((KestrelServerOptions o) =>
		{
			o.Listen(IPAddress.Loopback, port);
			if (serwer.siec.Certyfikat != null)
			{
				o.Listen(IPAddress.Any, serwer.siec.U.Port, (ListenOptions l) =>
				{
					l.Use((ConnectionDelegate dalej) => (ConnectionContext c) =>
					{
						serwer.siec.Proba(Ip(c), 1);
						return dalej(c);
					});
					l.UseHttps((HttpsConnectionAdapterOptions h) =>
					{
						h.ServerCertificateSelector = (ConnectionContext? _, string? _) => serwer.siec.Certyfikat;
						h.SslProtocols = SslProtocols.Tls12;
					});
					l.Use((ConnectionDelegate dalej) => (ConnectionContext c) =>
					{
						serwer.siec.Proba(Ip(c), 2);
						return dalej(c);
					});
					static string Ip(ConnectionContext c)
					{
						return (c.RemoteEndPoint as IPEndPoint)?.Address.MapToIPv4().ToString();
					}
				});
			}
			o.Limits.MaxRequestBodySize = 800000L;
			o.Limits.MaxConcurrentConnections = 200L;
			o.AddServerHeader = false;
		});
		zegar = new Timer(delegate
		{
			try
			{
				if (serwer.siec.Czynny)
				{
					d1.Tyknij();
					lob.Tyknij();
					serwer.zap.Tyknij();
				}
				serwer.zro.Tyknij();
				serwer.zapas.Tyknij();
			}
			catch (Exception ex)
			{
				Log.Pisz("BŁĄD zegara misji: " + ex.Message);
			}
		}, null, 1000, 1000);
		siec.Oglaszaj(() => serwer.b.Jeden("SELECT nazwa FROM sztaby ORDER BY glowny DESC, utworzono LIMIT 1")?.S("nazwa"));
		app = webApplicationBuilder.Build();
		string[] hosty = new string[2]
		{
			$"127.0.0.1:{port}",
			$"localhost:{port}"
		};
		app.Run(async (HttpContext c) =>
		{
			HttpRequest q = c.Request;
			c.Response.Headers.CacheControl = "no-store";
			int kod = 200;
			object obj;
			try
			{
				bool zdalne = c.Connection.LocalPort != port;
				string ip = c.Connection.RemoteIpAddress?.MapToIPv4().ToString() ?? "?";
				string[] array2 = q.Path.Value.Trim('/').Split('/');
				if (zdalne)
				{
					serwer.siec.Proba(ip, 3);
				}
				if (zdalne && array2[0] != "s" && (q.Headers.ContainsKey("Cf-Connecting-Ip") || q.Headers.ContainsKey("X-Forwarded-For") || q.Headers.ContainsKey("Forwarded")))
				{
					throw new Blad(403, "Z internetu działa tylko link dla służb.");
				}
				if (array2[0] == "vr")
				{
					await serwer.Gogle(c, array2, ip, zdalne, hosty);
					return;
				}
				if (zdalne && array2[0] == "s")
				{
					await serwer.slu.Obsluz(c, array2, ip);
					return;
				}
				if (zdalne && array2[0] == "t" && array2.Length == 2 && array2[1] == "ping")
				{
					obj = new
					{
						ok = true
					};
				}
				else if (zdalne && array2[0] == "t")
				{
					(int, object) tuple = await Telefon(c, array2, tel, serwer.siec, ip);
					int item = tuple.Item1;
					object item2 = tuple.Item2;
					kod = item;
					if (item2 is byte[] array3)
					{
						c.Response.ContentType = "application/octet-stream";
						await c.Response.Body.WriteAsync(array3);
						return;
					}
					obj = item2;
				}
				else if (zdalne && array2[0] == "r")
				{
					c.Features.Get<IHttpMaxRequestBodySizeFeature>().MaxRequestBodySize = 2000000000L;
					(int, object) tuple2 = await serwer.zapas.Obsluz(q, array2, ip);
					int item3 = tuple2.Item1;
					object item4 = tuple2.Item2;
					kod = item3;
					if (item4 is byte[] array4)
					{
						c.Response.ContentType = "application/octet-stream";
						await c.Response.Body.WriteAsync(array4);
						return;
					}
					obj = item4;
				}
				else
				{
					if ((!zdalne && !hosty.Contains(q.Host.Value)) || q.Headers["X-Sokol-GForce"] != "1" || q.Headers.ContainsKey("Origin"))
					{
						throw new Blad(403, "Niedozwolone połączenie.");
					}
					JsonElement e = default;
					if (q.Method == "POST")
					{
						if (!zdalne && q.Path.Value.StartsWith("/api/vr/modul/"))
						{
							c.Features.Get<IHttpMaxRequestBodySizeFeature>().MaxRequestBodySize = 90000000L;
						}
						try
						{
							using JsonDocument jsonDocument = await JsonDocument.ParseAsync(q.Body);
							e = jsonDocument.RootElement.Clone();
						}
						catch (JsonException)
						{
							throw new Blad(400, "Błędne żądanie.");
						}
						if (e.ValueKind != JsonValueKind.Object)
						{
							throw new Blad(400, "Błędne żądanie.");
						}
					}
					string[] p = q.Path.Value.Trim('/').Split('/');
					if (p[0] != "api" || p.Length < 2)
					{
						throw new Blad(404, "Nie ma takiego adresu.");
					}
					bool flag = !zdalne && p[1] == "zapas" && p.Length > 2 && q.Method == "POST";
					if (flag)
					{
						bool flag2;
						switch (p[2])
						{
						case "polacz":
						case "przejmij":
						case "oddaj":
							flag2 = true;
							break;
						default:
							flag2 = false;
							break;
						}
						flag = flag2;
					}
					if (flag)
					{
						object obj2;
						if (p[2] == "polacz")
						{
							obj2 = await serwer.zapas.Polacz(e);
						}
						else
						{
							object obj3 = ((p[2] == "przejmij") ? serwer.zapas.PrzejmijReka(e) : (await serwer.zapas.Oddaj(r.Sesja(Nagl(q)))));
							obj2 = obj3;
						}
						obj = obj2;
					}
					else if (q.Method == "GET" && p.Length == 2 && p[1] == "zmiana" && serwer.siec.Czynny)
					{
						string tk = q.Headers.Authorization.ToString();
						Kto kto = await Task.Run(() => r.Sesja(tk.StartsWith("Bearer ") ? tk.Substring(7) : null));
						long.TryParse(q.Query["od"], out var result);
						obj = new
						{
							wersja = await r.CzekajNaZmiane(kto.Sztab, result, 12000, c.RequestAborted)
						};
					}
					else
					{
						obj = await Task.Run(() => serwer.Trasa(q.Method, p, e, q, r, k, d1, nad, lob, tel, zdalne, ip));
					}
					if (obj is byte[] array5)
					{
						c.Response.ContentType = "image/jpeg";
						await c.Response.Body.WriteAsync(array5);
						return;
					}
				}
			}
			catch (OperationCanceledException)
			{
				return;
			}
			catch (Blad blad)
			{
				kod = blad.Kod;
				Dictionary<string, object> dictionary = new Dictionary<string, object>
				{
					["blad"] = blad.Message,
					["err"] = blad.Message
				};
				if (blad.Extra != null)
				{
					dictionary["szczegoly"] = blad.Extra;
				}
				obj = dictionary;
			}
			catch (Microsoft.AspNetCore.Http.BadHttpRequestException ex3)
			{
				kod = ex3.StatusCode;
				obj = new
				{
					blad = "Żądanie jest za duże lub niepełne."
				};
			}
			catch (Exception ex4)
			{
				kod = 500;
				Log.Pisz($"BŁĄD {q.Method} {q.Path}: {ex4.GetType().Name}: {ex4.Message}\n{ex4.StackTrace}");
				obj = new
				{
					blad = "Błąd usługi. Szczegóły są w dzienniku usługi."
				};
			}
			c.Response.StatusCode = kod;
			c.Response.ContentType = "application/json; charset=utf-8";
			await c.Response.Body.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(obj, obj?.GetType() ?? typeof(object), J));
		});
	}

	/// <summary>Widok VR w przeglądarce: /vr (strona z modułu) i /vr/dane, /vr/mapa... (tylko z kluczem widoku).</summary>
	private async Task Gogle(HttpContext c, string[] p, string ip, bool zdalne, string[] hosty)
	{
		HttpRequest q = c.Request;
		// obca strona otwarta w tej samej przeglądarce nie może wołać serwera
		string pochodzenie = q.Headers.Origin.ToString();
		if ((!zdalne && !hosty.Contains(q.Host.Value)) || (pochodzenie != "" && pochodzenie != (zdalne ? "https://" : "http://") + q.Host.Value))
		{
			throw new Blad(403, "Niedozwolone połączenie.");
		}
		c.Response.Headers["X-Content-Type-Options"] = "nosniff";
		c.Response.Headers["Referrer-Policy"] = "no-referrer";
		string co = p.Length > 1 ? p[1] : "";
		if (q.Method == "GET" && p.Length <= 2 && (co == "" || co.Contains('.')))
		{
			(string typ, byte[] b) = vrModul.Strona(co == "" ? "vr.html" : co) ?? throw new Blad(404, "Widok VR nie jest zainstalowany albo jest wyłączony. Włącz moduł VR w programie sztabu.");
			c.Response.ContentType = typ;
			c.Response.Headers.CacheControl = "no-cache";
			c.Response.Headers.ContentSecurityPolicy = "default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' blob: data:; font-src 'self'; connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
			await c.Response.Body.WriteAsync(b);
			return;
		}
		string token = Nagl(q);
		if (q.Method == "GET" && co == "mapa" && p.Length == 6)
		{
			(string typ, byte[] b) = await vr.Kafel(token, p[2], p[3], p[4], p[5], c.RequestAborted);
			c.Response.ContentType = typ;
			await c.Response.Body.WriteAsync(b);
			return;
		}
		object o;
		if (q.Method == "POST" && (co is "wejdz" or "stan"))
		{
			c.Features.Get<IHttpMaxRequestBodySizeFeature>().MaxRequestBodySize = 5000L;
			JsonElement e;
			try
			{
				using JsonDocument d = await JsonDocument.ParseAsync(q.Body);
				e = d.RootElement.Clone();
			}
			catch (JsonException)
			{
				throw new Blad(400, "Błędne żądanie.");
			}
			if (e.ValueKind != JsonValueKind.Object)
			{
				throw new Blad(400, "Błędne żądanie.");
			}
			o = co == "wejdz" ? vr.Wejdz(e, ip, zdalne) : vr.Zapisz(token, e);
		}
		else if (q.Method == "GET" && co == "dane")
		{
			long.TryParse(q.Query["od"], out long od);
			o = await vr.Dane(token, od, q.Query["epoka"], q.Query["czekaj"] == "1", c.RequestAborted);
		}
		else
		{
			throw new Blad(404, "Nie ma takiego adresu.");
		}
		c.Response.ContentType = "application/json; charset=utf-8";
		await c.Response.Body.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(o, o.GetType(), J));
	}

	private static object Po(object o, Action a)
	{
		a();
		return o;
	}

	private static object Scal(params object[] cz)
	{
		JsonObject jsonObject = new JsonObject();
		foreach (object obj in cz)
		{
			foreach (var (propertyName, jsonNode2) in JsonSerializer.SerializeToNode(obj, obj.GetType(), J).AsObject())
			{
				jsonObject[propertyName] = jsonNode2?.DeepClone();
			}
		}
		return jsonObject;
	}

	private static string Nagl(HttpRequest q)
	{
		string text = q.Headers.Authorization.ToString();
		if (!text.StartsWith("Bearer "))
		{
			return null;
		}
		string text2 = text;
		return text2.Substring(7, text2.Length - 7);
	}

	private static async Task<(int, object)> Telefon(HttpContext c, string[] p, Telefony t, Siec s, string ip)
	{
		HttpRequest q = c.Request;
		if (!s.Czynny)
		{
			throw new Blad(503, "Ten serwer teraz nie prowadzi.");
		}
		string text = ((p.Length > 1) ? p[1] : "");
		switch (q.Method + " " + text)
		{
		case "POST join":
		{
			JsonElement e2 = El(await Cialo(20000L));
			return (200, await Task.Run(() => t.Dolaczanie(e2, ip)));
		}
		case "POST login":
		{
			JsonElement e = El(await Cialo(20000L));
			return (200, await Task.Run(() => t.Zaloguj(e, ip)));
		}
		case "GET sync":
			return await t.Sync(q, c.RequestAborted);
		case "POST ev":
		{
			JsonElement e3 = El(await Cialo(800000L));
			return await Task.Run(() => t.Przyjmij(q, e3));
		}
		case "GET apk":
			t.Wymagaj(q);
			return (200, await Task.Run(() => Aplikacja.Bajty()));
		case "GET file":
			if (p.Length > 2)
			{
				return await Task.Run(() => t.Plik(q, p[2], null));
			}
			break;
		case "POST file":
			if (p.Length > 2)
			{
				t.Wymagaj(q);
				byte[] b = await Cialo(15800000L);
				return await Task.Run(() => t.Plik(q, p[2], b));
			}
			break;
		case "POST cam":
		{
			t.Wymagaj(q);
			Telefony telefony = t;
			HttpRequest httpRequest = q;
			Telefony telefony2 = telefony;
			HttpRequest q2 = httpRequest;
			return telefony2.Klatka(q2, await Cialo(700000L));
		}
		}
		return (404, new
		{
			err = "Nie ma takiego adresu."
		});
		async Task<byte[]> Cialo(long max)
		{
			c.Features.Get<IHttpMaxRequestBodySizeFeature>().MaxRequestBodySize = max;
			using MemoryStream m = new MemoryStream();
			await q.Body.CopyToAsync(m);
			return m.ToArray();
		}
		static JsonElement El(byte[] array)
		{
			try
			{
				using JsonDocument jsonDocument = JsonDocument.Parse((ReadOnlyMemory<byte>)array, default(JsonDocumentOptions));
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
	}

	private object Trasa(string m, string[] p, JsonElement e, HttpRequest q, Rdzen r, Konta k, Dowodzenie d, Nadania n, Lobby lob, Telefony tel, bool zdalne, string ip)
	{
		string text = p[1];
		string text2 = ((p.Length > 2) ? p[2] : null);
		string text3 = ((p.Length > 3) ? p[3] : null);
		_ = m == "POST";
		bool flag = zdalne;
		if (flag)
		{
			bool flag2;
			switch (text)
			{
			case "sztab":
			case "pierwszy":
			case "odzyskaj":
			case "zgoda":
			case "zapisy":
			case "zapas":
				flag2 = true;
				break;
			default:
				flag2 = false;
				break;
			}
			flag = flag2 || (text == "nadaj" && text2 == "miejscowy");
		}
		if (flag)
		{
			throw new Blad(403, "Tę czynność wykonasz tylko na komputerze z serwerem.");
		}
		flag = !siec.Czynny;
		if (flag)
		{
			bool flag3 = ((text == "stan" || text == "serwer") ? true : false);
			if (!flag3)
			{
				bool flag4 = !zdalne && text == "sztab";
				if (flag4)
				{
					bool flag5;
					switch (text2)
					{
					case "przygotuj":
					case "potwierdz":
					case "zgoda":
						flag5 = true;
						break;
					default:
						flag5 = false;
						break;
					}
					flag4 = flag5;
				}
				flag3 = flag4;
			}
			flag = !flag3;
		}
		if (flag)
		{
			throw new Blad(503, (siec.U.Stan == "ustapil") ? "Prowadzi teraz serwer zapasowy." : "To jest serwer zapasowy. Czeka w gotowości.", new
			{
				stan = "nieczynny"
			});
		}
		string text4 = text;
		flag = text2 != null;
		if (flag)
		{
			bool flag6;
			switch (text)
			{
			case "sztab":
			case "odzyskaj":
			case "zgoda":
				flag6 = true;
				break;
			default:
				flag6 = false;
				break;
			}
			flag = flag6;
		}
		string wersja;
		bool baza;
		int schemat;
		bool skonfigurowany;
		bool glowny;
		object obj2;
		switch (m + " " + text4 + (flag ? ("/" + text2) : ""))
		{
		case "GET stan":
		{
			wersja = Wersja;
			baza = ((q.Query["pelny"] == "1") ? (b.Jeden("PRAGMA quick_check(1)")?.Values.First() as string == "ok") : (Schemat.Wersja(b) == Schemat.Docelowa));
			schemat = Schemat.Wersja(b);
			skonfigurowany = k.Skonfigurowany;
			glowny = b.Jeden("SELECT 1 x FROM sztaby WHERE glowny=1") != null;
			string text7 = q.Query["proba"].ToString();
			if (text7 != null)
			{
				int length = text7.Length;
				if (length >= 16 && length <= 100)
				{
					obj2 = Convert.ToBase64String(tozsamosc.Podpisz(Encoding.UTF8.GetBytes(text7)));
					goto IL_1418;
				}
			}
			obj2 = null;
			goto IL_1418;
		}
		case "GET serwer":
			return zapas.Stan(!zdalne);
		case "GET sztaby":
			if (!zdalne)
			{
				return k.Sztaby();
			}
			return Array.Empty<object>();
		case "POST pierwszy":
			return k.Pierwszy(e);
		case "POST sztab/przygotuj":
			return k.Przygotuj();
		case "POST sztab/zgoda":
			return k.CzyZgoda(e.Tajne("zgoda") ?? "");
		case "POST sztab/potwierdz":
			return k.Potwierdz(e);
		case "POST sztab/zaloz":
			return k.ZalozSztab(e, n);
		case "POST odzyskaj/lista":
			return k.ListaAdminow(e);
		case "POST odzyskaj/kod":
			return k.Odzyskaj(e);
		case "POST zgoda/popros":
			return n.Popros(e);
		case "POST zgoda/pokaz":
			return n.Pokaz(e);
		case "POST zgoda/przedluz":
			return n.Przedluz(e);
		case "POST wniosek":
		{
			if (!zdalne)
			{
				return k.Wniosek(e, (e.T("sztab", 40) == "") ? k.Domyslny : null);
			}
			text4 = e.Tajne("zaproszenie");
			if (text4 == null || text4.Length <= 0)
			{
				tel.WolnoBezKodu(ip);
				return k.Wniosek(e, k.Domyslny);
			}
			Wiersz wiersz2 = tel.Zaproszenie(e.Tajne("zaproszenie"), ip);
			object result4 = k.Wniosek(e, wiersz2.S("sztab"));
			b.W("UPDATE zaproszenia SET uzyto=uzyto+1 WHERE id=?", wiersz2.S("id"));
			return result4;
		}
		case "POST logowanie":
			if (zdalne)
			{
				r.Hamuj("logzd:" + ip, 40, 600);
			}
			return k.Zaloguj(e);
		case "POST aktywacja":
			return k.Aktywuj(e);
		default:
			{
				string text5 = q.Headers.Authorization.ToString();
				object obj;
				if (!text5.StartsWith("Bearer "))
				{
					obj = null;
				}
				else
				{
					string text6 = text5;
					obj = text6.Substring(7, text6.Length - 7);
				}
				Kto kto = r.Sesja((string)obj);
				switch (m + " " + text)
				{
				case "GET dane":
				{
					if (!long.TryParse(q.Query["od"], out var result) || result != r.Wersja(kto.Sztab))
					{
						object[] array = new object[5]
						{
							d.Dane(kto),
							null,
							null,
							slu.DlaSztabu(kto, d.Biezaca(kto.Sztab)),
							zro.DlaSztabu(kto)
						};
						Telefony telefony = tel;
						Kto k2 = kto;
						Wiersz wiersz = d.Biezaca(kto.Sztab);
						array[1] = telefony.DlaSztabu(k2, (wiersz != null && (kto.Dowodzi || wiersz.S("stan") == "trwa" || wiersz["lobby"] != null)) ? wiersz : null);
						array[2] = new
						{
							serwery = siec.Wszystkie(),
							odcisk = siec.Odcisk,
							tuserwer = !zdalne,
							magazyn = mag.Skrot(kto),
							serwer = zapas.Stan(kto.Admin && !zdalne)
						};
						return Scal(array);
					}
					return new
					{
						bezzmian = true,
						czas = Rdzen.Teraz
					};
				}
				case "GET foto":
					return k.DajFoto(kto, text2);
				case "POST wyloguj":
					return k.Wyloguj(kto);
				case "POST haslo":
					return k.ZmienHaslo(kto, e);
				case "POST foto":
					return k.Foto(kto, text2 ?? kto.Id, e);
				case "POST konta":
					if (text2 == null)
					{
						return k.Utworz(kto, e);
					}
					return text3 switch
					{
						null => k.Zmien(kto, text2, e), 
						"decyzja" => k.Decyzja(kto, text2, e), 
						"polacz" => tel.Polacz(kto, text2, e), 
						_ => k.Stan(kto, text2, text3, e), 
					};
				case "POST urzadzenie":
					return k.Urzadzenie(kto, text2, text3, !e.Tak("dopusc"), e);
				case "POST nadaj":
					return text2 switch
					{
						"podglad" => n.Podglad(kto, e), 
						"miejscowy" => k.SztabNaMiejscu(kto, e), 
						"sztab" => k.SztabStan(kto, text3, e), 
						_ => n.Nadaj(kto, e), 
					};
				case "POST jednostki":
					return text3 switch
					{
						null => d.ZapiszJednostke(kto, text2, e), 
						"stan" => d.StanJednostki(kto, text2, e), 
						"polozenie" => d.Polozenie(kto, text2, e), 
						"usun" => d.UsunJednostke(kto, text2), 
						_ => throw new Blad(404, "Nieznana czynność."), 
					};
				case "POST operacja":
					return text2 switch
					{
						null => d.ZapiszOperacje(kto, e), 
						"start" => d.Rozpocznij(kto), 
						"koniec" => Po(d.Zakoncz(kto), () =>
						{
							tel.Koniec(kto.Sztab);
						}), 
						"wpis" => d.Wpis(kto, e), 
						"zadanie" => d.Zadanie(kto, e), 
						_ => throw new Blad(404, "Nieznana czynność."), 
					};
				case "GET przekazanie":
					return raport.Przekazania(kto, text2);
				case "POST przekazanie":
					return raport.Przekaz(kto, text2, e);
				case "GET odtworz":
					return odt.Strona(kto, text2);
				case "GET ocena":
					return odt.Pokaz(kto, text2);
				case "POST ocena":
					return odt.Ocen(kto, text2, e);
				case "GET magazyn":
					return text2 == null ? mag.Lista(kto) : mag.Historia(kto, text2);
				case "POST magazyn":
					return mag.Rob(kto, text2, text3, e);
				case "GET dwa":
					return dwa.Stan(kto);
				case "POST dwa":
					return dwa.Rob(kto, text2, e);
				case "GET diagnostyka":
					return diag.Raport(kto);
				case "GET zapisy":
					return zap.Lista(kto);
				case "POST zapisy":
					return zap.Rob(kto, text2, e);
				case "POST ogloszenia":
					return lob.Oglos(kto, text2, text3, e);
				case "GET pozycje":
				{
					long result3;
					return tel.Pozycje(kto, long.TryParse(q.Query["od"], out result3) ? result3 : 0, e);
				}
				case "GET slady":
					return tel.Slady(kto);
				case "GET plik":
					return tel.DajPlik(kto.Sztab, text2) ?? throw new Blad(404, "Nie ma pliku.");
				case "GET kamera":
				{
					int od = (int.TryParse(q.Query["od"], out var result2) ? result2 : (-1));
					return zro.DajKlatke(kto, text2, od) ?? tel.DajKlatke(kto, text2, od);
				}
				case "POST kamera":
					return tel.KameraRozkaz(kto, text2, text3);
				case "POST sluzby":
					return text3 switch
					{
						null => slu.Utworz(kto, e), 
						"usun" => slu.Odwolaj(kto, text2), 
						"odnow" => slu.Odnow(kto, text2), 
						_ => throw new Blad(404, "Nieznana czynność."), 
					};
				case "POST zgloszenia":
					if ((text3 == "przyjmij" || text3 == "odrzuc") ? true : false)
					{
						return slu.Decyzja(kto, text2, text3, e);
					}
					throw new Blad(404, "Nieznana czynność.");
				case "GET straz":
					return straz.Stan(kto);
				case "POST straz":
					return straz.Rob(kto, text2, text3, e);
				case "GET raport":
					return raport.Zrob(kto, text2);
				case "GET nfc":
					return NfcSztabu.Lista(r, kto);
				case "POST nfc":
					return NfcSztabu.Rob(r, kto, text2, e);
				case "GET vr":
				case "POST vr":
					return vr.Rob(kto, m, text2, text3, e, zdalne);
				case "GET radio":
					return radio.Stan(kto);
				case "POST radio":
					return radio.Rob(kto, text2, e);
				case "POST zrodla":
					return text3 switch
					{
						null => zro.Dodaj(kto, e), 
						"usun" => zro.Usun(kto, text2), 
						"klatka" => zro.Klatka(kto, text2, e), 
						_ => throw new Blad(404, "Nieznana czynność."), 
					};
				case "POST zaproszenia":
					if (!(text3 == "usun"))
					{
						return tel.Zapros(kto, e);
					}
					return tel.UsunZaproszenie(kto, text2);
				case "POST telefony":
					return tel.Zgoda(kto, text2, e);
				case "POST alarmy":
					return tel.Alarm(kto, text2, text3, e);
				case "POST zapas":
					if (!(text2 == "kod"))
					{
						if (text2 == "ustaw")
						{
							if (!kto.Admin)
							{
								throw new Blad(403, "To ustawienie zmienia administrator.");
							}
							return zapas.Ustaw(e);
						}
						throw new Blad(404, "Nieznana czynność.");
					}
					return zapas.Kod(kto);
				case "POST lobby":
					return lob.Rob(kto, text2, e);
				case "POST scenariusze":
					if (!(text3 == "usun"))
					{
						return lob.Zapisz(kto, text2, e);
					}
					return lob.Usun(kto, text2);
				case "POST punkty":
					if (text2 != null)
					{
						return d.UsunPunkt(kto, text2);
					}
					return d.Punkt(kto, e);
				case "POST obszary":
					if (text2 != null)
					{
						return d.ZmienObszar(kto, text2, e);
					}
					return d.Obszar(kto, e);
				case "POST rozkazy":
					if (text2 != null)
					{
						if (!(text3 == "odwolaj"))
						{
							return d.Odpowiedz(kto, text2, e);
						}
						return d.Odwolaj(kto, text2);
					}
					return d.NowyRozkaz(kto, e);
				case "POST wiadomosci":
					return d.Napisz(kto, e);
				case "POST meldunki":
					if (text2 != null)
					{
						return d.Przyjmij(kto, text2);
					}
					return d.Melduj(kto, e);
				default:
					throw new Blad(404, "Nie ma takiego adresu.");
				}
			}
			IL_1418:
			return new
			{
				nazwa = "SOKÓŁ G-Force",
				wersja = wersja,
				baza = baza,
				schemat = schemat,
				skonfigurowany = skonfigurowany,
				glowny = glowny,
				podpis = (string)obj2,
				prowadzi = siec.Czynny,
				epoka = siec.U.Epoka,
				rola = siec.U.Rola,
				dziennik = (zdalne ? null : Log.Plik),
				od = Zapisy.Od,
				zapis = zap.Ostatni,
				proby = (zdalne ? null : siec.Proby()),
				trwa = (zdalne ? null : (bool?)Trwa())
			};
		}
	}

	/// <summary>Trwa operacja, idzie odliczanie albo jest niepotwierdzony alarm: wtedy nie wolno aktualizować. Tylko dla tego komputera.</summary>
	private bool Trwa()
	{
		return b.Jeden("SELECT 1 x FROM operacje o WHERE o.stan='trwa' OR (o.stan<>'zakończona' AND (o.odliczanie IS NOT NULL OR EXISTS(SELECT 1 FROM alarmy a WHERE a.operacja=o.id AND a.potwierdzono IS NULL AND a.odwolano IS NULL)))") != null || radio.Czeka;
	}

	private static string Klucz()
	{
		using Stream stream = typeof(Serwer).Assembly.GetManifestResourceStream("super.pub");
		using StreamReader streamReader = new StreamReader(stream);
		return streamReader.ReadToEnd();
	}

	private static Podpis Tozsamosc(string dane)
	{
		string path = Path.Combine(dane, "klucze", "usluga.key");
		string path2 = Path.Combine(dane, "usluga.pub");
		Podpis podpis;
		if (File.Exists(path))
		{
			podpis = Podpis.Prywatny(File.ReadAllText(path));
		}
		else
		{
			podpis = Podpis.Nowy();
			File.WriteAllText(path, podpis.PrywatnyPem());
		}
		string text = podpis.PublicznyPem();
		if (!File.Exists(path2) || File.ReadAllText(path2) != text)
		{
			File.WriteAllText(path2, text);
		}
		return podpis;
	}

	public void Start()
	{
		app.StartAsync().GetAwaiter().GetResult();
		Task.Run(async () =>
		{
			try
			{
				await siec.Sprawdz();
			}
			catch (Exception ex)
			{
				Log.Pisz("BŁĄD sprawdzania sieci: " + ex.Message);
			}
		});
	}

	public Task Koniec()
	{
		return app.WaitForShutdownAsync();
	}

	public void Dispose()
	{
		zegar.Dispose();
		zro.Dispose();
		radio.Dispose();
		siec.Zamknij();
		try
		{
			app.StopAsync(TimeSpan.FromSeconds(5L)).GetAwaiter().GetResult();
		}
		catch
		{
		}
		zap.Zamykanie();
		b.Dispose();
		Log.Pisz("Usługa zatrzymana");
	}
}
