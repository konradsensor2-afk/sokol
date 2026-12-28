using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Sokol;

public class Program
{
	private static async Task<int> Main(string[] args)
	{
		string data = Path.GetFullPath(Arg("data", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SokolCCTVG", "serwer")));
		string web = Arg("web", Path.Combine(AppContext.BaseDirectory, "web"));
		string apk = Arg("apk", Path.Combine(AppContext.BaseDirectory, "sokol.apk"));
		int httpPort = int.Parse(Arg("http", "5090"));
		int tlsPort = int.Parse(Arg("tls", "5443"));
		bool remoteAdmin = args.Contains("--zdalny-dowodca");
		Directory.CreateDirectory(data);
		Backup backup = null;
		string text = Arg("zapas-plik", "");
		if (text != null && text.Length > 0)
		{
			backup = new Backup(File.ReadAllText(text));
		}
		Store store = new Store(data);
		Members members = new Members(data, backup != null);
		Peer peer = null;
		string path = Path.Combine(data, "klucz-zapasu.txt");
		if (!File.Exists(path))
		{
			File.WriteAllText(path, Store.Token());
		}
		string backupKey = File.ReadAllText(path).Trim();
		string path2 = Path.Combine(data, "klucz-dowodcy.txt");
		if (!File.Exists(path2))
		{
			File.WriteAllText(path2, Store.Token());
		}
		string adminKey = File.ReadAllText(path2).Trim();
		string pfx = Path.Combine(data, "certyfikat.pfx");
		if (backup != null)
		{
			if (!File.Exists(pfx) || PinOf(pfx) != backup.Pin)
			{
				try
				{
					string path3 = pfx;
					File.WriteAllBytes(path3, await backup.Certificate());
				}
				catch (Exception ex)
				{
					Console.WriteLine("Nie udało się pobrać certyfikatu z głównego serwera: " + ex.Message);
					return 3;
				}
			}
			if (PinOf(pfx) != backup.Pin)
			{
				File.Delete(pfx);
				Console.WriteLine("Zły certyfikat z głównego serwera.");
				return 3;
			}
		}
		if (!File.Exists(pfx))
		{
			using RSA key = RSA.Create(2048);
			CertificateRequest certificateRequest = new CertificateRequest("CN=SOKOL CCTVG serwer", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
			certificateRequest.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection
			{
				new Oid("1.3.6.1.5.5.7.3.1")
			}, critical: false));
			using X509Certificate2 x509Certificate = certificateRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1.0), DateTimeOffset.UtcNow.AddYears(10));
			File.WriteAllBytes(pfx, x509Certificate.Export(X509ContentType.Pfx));
		}
		X509Certificate2 cert = X509CertificateLoader.LoadPkcs12FromFile(pfx, null);
		string fingerprint = Convert.ToHexString(SHA256.HashData(cert.RawData)).ToLowerInvariant();
		WebApplicationBuilder webApplicationBuilder = WebApplication.CreateBuilder(new WebApplicationOptions
		{
			ContentRootPath = data
		});
		webApplicationBuilder.Logging.SetMinimumLevel(LogLevel.Warning);
		webApplicationBuilder.WebHost.ConfigureKestrel((KestrelServerOptions k) =>
		{
			k.Limits.MaxRequestBodySize = 9000000L;
			k.ListenAnyIP(httpPort);
			k.ListenAnyIP(tlsPort, (ListenOptions o) =>
			{
				o.UseHttps(cert);
			});
		});
		WebApplication app = webApplicationBuilder.Build();
		Dictionary<string, (long from, int n)> adminFails = new Dictionary<string, (long, int)>();
		Dictionary<string, (long from, int n)> tries = new Dictionary<string, (long, int)>();
		app.Use(async (HttpContext c, Func<Task> next) =>
		{
			string text4 = c.Request.Path.Value ?? "/";
			c.Response.Headers["X-Content-Type-Options"] = "nosniff";
			if (!text4.StartsWith("/api/"))
			{
				// panelu nie da się osadzić w cudzej stronie ani wczytać w nim obcego skryptu
				c.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
			}
			else
			{
				c.Response.Headers["Cache-Control"] = "no-store";
			}
			c.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
			if (text4.StartsWith("/api/admin"))
			{
				if (!AdminPath(c))
				{
					c.Response.StatusCode = 403;
					return;
				}
				if (!Local(c) && AdminBlocked(c, fail: false))
				{
					c.Response.StatusCode = 429;
					return;
				}
				if (!KeyOk(c))
				{
					if (!Local(c))
					{
						AdminBlocked(c, fail: true);
					}
					c.Response.StatusCode = 403;
					return;
				}
			}
			else if (text4.StartsWith("/api/replika"))
			{
				if (!c.Request.IsHttps || backup != null || AdminBlocked(c, fail: false))
				{
					c.Response.StatusCode = 404;
					return;
				}
				if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(c.Request.Headers["X-Sokol-Zapas"].ToString()), Encoding.UTF8.GetBytes(backupKey)))
				{
					AdminBlocked(c, fail: true);
					c.Response.StatusCode = 403;
					return;
				}
			}
			else if (text4.StartsWith("/api/"))
			{
				if (!c.Request.IsHttps && !Local(c))
				{
					c.Response.StatusCode = 403;
					return;
				}
			}
			else if (text4 == "/w" || text4.StartsWith("/w/"))
			{
				if (!c.Request.IsHttps && !Local(c))
				{
					c.Response.StatusCode = 404;
					return;
				}
				c.Response.Headers["Cache-Control"] = "no-cache";
				c.Response.Headers["X-Frame-Options"] = "DENY";
				c.Response.Headers["Referrer-Policy"] = "origin";
			}
			else
			{
				bool flag;
				switch (text4)
				{
				case "/pobierz":
				case "/sokol.apk":
				case "/j":
				case "/g":
				case "/centrum":
					if (text4 != "/centrum")
					{
						c.Response.Headers["Cache-Control"] = "no-store";
						c.Response.Headers["Referrer-Policy"] = "no-referrer";
						c.Response.Headers["X-Content-Type-Options"] = "nosniff";
						c.Response.Headers["X-Frame-Options"] = "DENY";
					}
					flag = true;
					break;
				default:
					flag = false;
					break;
				}
				if (!flag && !AdminPath(c))
				{
					c.Response.StatusCode = 404;
					return;
				}
			}
			try
			{
				await next();
			}
			catch (Exception ex3) when ((ex3 is JsonException || ex3 is Microsoft.AspNetCore.Http.BadHttpRequestException || ex3 is FormatException || ex3 is KeyNotFoundException || ex3 is InvalidOperationException) ? true : false)
			{
				if (!c.Response.HasStarted)
				{
					c.Response.StatusCode = 400;
					await c.Response.WriteAsJsonAsync(new
					{
						error = "Błędne dane żądania."
					});
				}
			}
		});
		(long znak, string skrot) skrotApk = (0L, "");
		app.MapGet("/pobierz", (Func<IResult>)(() =>
		{
			string text4 = (File.Exists(apk) ? $"<p>Wersja {WersjaApk()} · {new FileInfo(apk).Length / 1024} KB · Android 8 lub nowszy</p><p><a class=b href=/sokol.apk>Pobierz aplikację</a></p><p class=s>SHA-256: {SkrotApk()}</p>" : "<p>Brak pliku aplikacji na serwerze.</p>");
			return Results.Content(Pages.Wrap("SOKÓŁ Android", text4 + "<ol><li>Pobierz plik i otwórz go.</li><li>Zezwól przeglądarce na instalację nieznanych aplikacji.</li><li>Aplikacja jest spoza Sklepu Play, więc telefon może wyświetlić ostrzeżenie. Sprawdź, czy instalujesz SOKÓŁ, i potwierdź.</li><li>Po instalacji zeskanuj drugi kod: „Dołącz do akcji”.</li></ol>"), "text/html; charset=utf-8");
		}));
		app.MapGet("/sokol.apk", (Func<IResult>)(() => (!File.Exists(apk)) ? Results.NotFound() : Results.File(apk, "application/vnd.android.package-archive", "sokol.apk")));
		app.MapGet("/j", (Func<IResult>)(() => Results.Content(Pages.Wrap("Dołącz do akcji", $"<h2>Bez instalowania</h2><p>Dla służb i każdego, kto nie chce aplikacji. Działa też na iPhonie i laptopie.</p><p><a class=b id=w href=\"#\">Otwórz w przeglądarce</a></p>\n<p class=\"s n\">Pojawi się ostrzeżenie o połączeniu, bo to prywatny serwer akcji. Sprawdź, czy adres zgadza się z tym od dowódcy, i wybierz „Zaawansowane”, a potem „Przejdź” (iPhone: „Pokaż szczegóły”, „odwiedź witrynę”). Pozycja jest wysyłana tylko przy włączonym ekranie.</p>\n<div id=a><h2>Aplikacja na Androida</h2>\n<p>1. Zainstaluj aplikację SOKÓŁ, jeśli jeszcze jej nie masz.</p><p><a class=b href=/pobierz>Pobierz aplikację</a></p>\n<p>2. Otwórz zaproszenie w aplikacji.</p><p><a class=b id=o href=\"#\">Otwórz w SOKÓŁ</a></p>\n<p class=s>Jeśli przycisk nie działa, skopiuj ten kod i wklej w aplikacji:</p><textarea id=k readonly rows=4></textarea></div>\n<script>var h=location.hash.slice(1);var l='sokol://join?'+h;document.getElementById('o').href=l;document.getElementById('k').value=l;\nvar t=new URLSearchParams(h).get('t')||'';document.getElementById('w').href='https://'+location.hostname+':{tlsPort}/w/#t='+encodeURIComponent(t);if(!/Android/i.test(navigator.userAgent))document.getElementById('a').hidden=true</script>"), "text/html; charset=utf-8")));
		app.MapGet("/centrum", (Func<HttpContext, IResult>)((HttpContext c) => (!remoteAdmin && c.Request.IsHttps && SameNetwork(c)) ? Odp.Json(new
		{
			sokol = Wersja.Nr,
			name = Environment.MachineName,
			open = members.LanOpen
		}, Store.Json) : Results.NotFound()));
		app.MapGet("/g", (Func<IResult>)(() => Results.Content(Pages.Wrap("Konto członka", "<p>1. Zainstaluj aplikację SOKÓŁ, jeśli jeszcze jej nie masz.</p><p><a class=b href=/pobierz>Pobierz aplikację</a></p>\n<p>2. Otwórz kod w aplikacji, załóż konto członka Sokoła albo zaloguj się. Konto zatwierdza dowódca.</p><p><a class=b id=o href=\"#\">Otwórz w SOKÓŁ</a></p>\n<p class=s>Jeśli przycisk nie działa, skopiuj ten kod i wklej w aplikacji:</p><textarea id=k readonly rows=4></textarea>\n<script>var h=location.hash.slice(1);var l='sokol://grupa?'+h;document.getElementById('o').href=l;document.getElementById('k').value=l</script>"), "text/html; charset=utf-8")));
		RouteGroupBuilder endpoints = app.MapGroup("/api/admin");
		endpoints.MapGet("/zapas-kod", (Func<IResult>)(() => (backup == null) ? Odp.Json(new
		{
			code = $"sokol://zapas?u={Uri.EscapeDataString(Urls().FirstOrDefault() ?? "")}&f={fingerprint}&k={backupKey}"
		}) : Err(409, "To jest serwer zapasowy. Kod pokaż na głównym.")));
		app.MapGet("/api/replika/certyfikat", (Func<IResult>)(() => Results.File(File.ReadAllBytes(pfx), "application/octet-stream")));
		app.MapPost("/api/replika/sync", (Func<SyncAsk, IResult>)((SyncAsk a) =>
		{
			if (a.Origin == store.Ledger.Origin)
			{
				return Err(409, "To ten sam serwer.");
			}
			Ledger.Page members2;
			lock (members.Gate)
			{
				members.Import(a.PushMembers);
				members2 = members.Ledger.Read(a.Members.Epoch, a.Members.At, a.Origin);
			}
			Ledger.Page store2;
			List<string> missing;
			lock (store.Gate)
			{
				store.Import(a.PushStore);
				store2 = store.Ledger.Read(a.Store.Epoch, a.Store.At, a.Origin);
				missing = store.MissingPhotos();
			}
			peer = new Peer(a.Name, a.Urls.Where((string u) => u.StartsWith("https://")).Take(4).ToArray(), Store.Now);
			return Odp.Json(new SyncReply(Environment.MachineName, store.Ledger.Origin, null, members.LanOpen, store2, members2, missing), Store.Json);
		})).WithMetadata(new RequestSizeLimitAttribute(60000000L));
		app.MapGet("/api/replika/foto/{name}", (Func<string, IResult>)((string name) =>
		{
			string text4 = store.Photo(name);
			return (text4 == null) ? Results.NotFound() : Results.File(text4, Films.Type(name));
		}));
		app.MapPost("/api/replika/foto/{name}", (Func<string, HttpRequest, Task<IResult>>)(async (string name, HttpRequest r) =>
		{
			r.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>().MaxRequestBodySize = 40001000L;
			using MemoryStream m = new MemoryStream();
			await r.Body.CopyToAsync(m);
			return store.SavePhoto(name, m.ToArray()) ? Results.Ok() : Results.BadRequest();
		}));
		Dictionary<string, (long from, int n)> loginFails = new Dictionary<string, (long, int)>();
		Dictionary<string, (string id, long until)> boardSessions = new Dictionary<string, (string, long)>();
		endpoints.MapPost("/zarzad/logowanie", (Func<JsonElement, IResult>)((JsonElement b) =>
		{
			string number = b.Str("number", 20);
			if (Locked(number, fail: false))
			{
				return Err(429, "Za dużo błędnych prób. Odczekaj 15 minut.");
			}
			string hash = null;
			string salt = null;
			int iter = 0;
			Member member;
			lock (members.Gate)
			{
				member = members.ByNumber(number);
				if (member != null)
				{
					string passHash = member.PassHash;
					string passSalt = member.PassSalt;
					iter = member.PassIter;
					salt = passSalt;
					hash = passHash;
				}
			}
			if (!Members.CheckPass(Raw(b, "password"), hash, salt, iter))
			{
				Locked(number, fail: true);
				return Err(403, "Zły numer członka lub hasło.");
			}
			if (!member.Board || member.Status != "zatwierdzony")
			{
				return Err(403, "To konto nie należy do zarządu.");
			}
			string text4 = Store.Token();
			lock (members.Gate)
			{
				boardSessions[text4] = (member.Id, Store.Now + 14400000);
			}
			return Odp.Json(new
			{
				token = text4,
				name = member.First + " " + member.Last
			});
		}));
		endpoints.MapPost("/zarzad/wyloguj", (Func<HttpContext, IResult>)((HttpContext c) =>
		{
			lock (members.Gate)
			{
				boardSessions.Remove(c.Request.Headers["X-Sokol-Zarzad"].ToString());
			}
			return Odp.Json(new
			{
				ok = true
			});
		}));
		// dla Upgradera: w trakcie akcji i przy niepotwierdzonym SOS nie wolno proponować aktualizacji
		var radio = endpoints.MapRadio(store);
		app.Lifetime.ApplicationStopping.Register(radio.Dispose);
		radio.Start();
		endpoints.MapGet("/trwa", (Func<IResult>)(() =>
		{
			lock (store.Gate)
			{
				return Odp.Json(new { trwa = (store.Op != null && store.Op.Status is not ("planowana" or "zakończona")) || store.Alarms.Values.Any(s => s.AckT == 0) || radio.NiepotwierdzoneSos().Count > 0 });
			}
		}));
		endpoints.MapGet("/state", (Func<HttpContext, int?, IResult>)((HttpContext c, int? since) =>
		{
			Member member = BoardOf(c);
			object members2;
			bool hasBoard;
			object obj;
			lock (members.Gate)
			{
				members2 = (from m in members.All.Values
					orderby m.Number
					select new
					{
						Id = m.Id,
						Number = m.Number,
						Rank = m.Rank,
						First = m.First,
						Last = m.Last,
						Formation = m.Formation,
						Status = m.Status,
						Created = m.Created,
						Approved = m.Approved,
						LastSeen = m.LastSeen,
						Via = m.Via,
						Role = m.Role,
						WantsLeader = m.WantsLeader,
						Board = m.Board,
						VerifiedBy = m.VerifiedBy,
						devices = m.Devices.Count
					}).ToList();
				hasBoard = members.HasBoard;
				obj = GroupLinks(members.Codes.Values.FirstOrDefault((GroupCode g) => !g.Revoked));
			}
			lock (store.Gate)
			{
				int num = Math.Clamp(since.GetValueOrDefault(), 0, store.Positions.Count);
				List<Pos> list = store.Positions.Skip(num).Take(20000).ToList();
				return Odp.Json(new
				{
					server = new
					{
						version = Wersja.Nr,
						env = (remoteAdmin ? "serwer w internecie" : "serwer na komputerze dowódcy"),
						remote = remoteAdmin,
						time = Store.Now,
						seats = store.Seats(),
						maxSeats = 90,
						addresses = Addresses(),
						httpPort = httpPort,
						tlsPort = tlsPort,
						check = CheckCode(),
						lanOpen = members.LanOpen,
						apk = File.Exists(apk),
					diskFree = WolnyDysk(),
					late = store.Zalegli(),
						hasBoard = hasBoard,
						board = ((member == null) ? null : (member.First + " " + member.Last)),
						backup = ((backup != null) ? new
						{
							role = "zapas",
							name = backup.MainName,
							last = backup.Last,
							error = backup.Error
						} : ((peer == null) ? null : new
						{
							role = "glowny",
							name = peer.Name,
							last = peer.Last,
							error = ""
						}))
					},
					op = store.Op,
					formations = store.Formations,
					invites = store.Invites.Values.Select((Invite i) => new { i.Id, i.Label, i.Role, i.Formation, i.Expires, i.MaxUses, i.Uses, i.Revoked }),
					participants = store.Parts.Values.Select((Participant p) => new
					{
						p.Id, p.Call, p.First, p.Last, p.Formation, p.Func, p.Role, p.Status, p.Created, p.LastSeen,
						p.LeaseUntil, p.MsgSeen, p.Rank, p.MemberId
					}),
					members = members2,
					group = obj,
					ranks = Members.RankLists,
					funcs = Members.Funcs,
					positions = list,
					cursor = num + list.Count,
					reports = store.Reports.Values.OrderByDescending((Report r) => r.T),
					films = store.Pending(),
					messages = store.Msgs.TakeLast(300),
					sos = store.Alarms.Values,
					audit = store.Log.TakeLast(400),
				teren = store.Log.Where(a => a.Who is "WARUNKI" or "SŁUŻBY").TakeLast(300),
				orders = store.Rozkazy.Values.OrderByDescending((Rozkaz r) => r.T).Take(100),
				answers = store.Odpowiedzi.Values
				}, Store.Json);
			}
		}));
		endpoints.MapPost("/op", (Func<JsonElement, IResult>)((JsonElement b) =>
		{
			string text4 = b.Str("code", 60);
			if (text4.Length == 0)
			{
				return Err(400, "Podaj kryptonim akcji.");
			}
			List<Member> list;
			lock (members.Gate)
			{
				list = (from m in members.All.Values
					where m.Status == "zatwierdzony"
					orderby m.Number
					select m).ToList();
			}
			lock (store.Gate)
			{
				if (store.Op != null && !store.Closed)
				{
					return Err(409, "Najpierw zakończ bieżącą akcję.");
				}
				if (store.Op != null)
				{
					return Err(409, "Poprzednia akcja jest w archiwum. Użyj „Zarchiwizuj i nowa”.");
				}
				store.Op = new Op
				{
					Id = Store.Id(),
					Code = text4,
					Goal = b.Str("goal", 300),
					Start = Store.Now,
					Lat = (b.Num("lat") ?? 50.57),
					Lon = (b.Num("lon") ?? 22.05)
				};
				store.Write("op", store.Op);
				store.Note("DOWÓDCA", "Utworzono akcję " + text4);
				foreach (Member item2 in list)
				{
					Ready(item2);
				}
				return Odp.Json(new { store.Op.Id });
			}
		}));
		long archiwumPytano = 0L;
		endpoints.MapPost("/archive", (Func<IResult>)(() =>
		{
			lock (store.Gate)
			{
				List<string> zalegli = store.Zalegli();
				if (zalegli.Count > 0 && Store.Now - archiwumPytano > 60000)
				{
					archiwumPytano = Store.Now;
					return Err(409, $"Nie wszystkie telefony oddały dane po akcji ({string.Join(", ", zalegli.Take(8))}{((zalegli.Count > 8) ? " i inne" : "")}). Poczekaj, aż złapią zasięg, albo naciśnij jeszcze raz, żeby mimo to zamknąć akcję.");
				}
				archiwumPytano = 0L;
				return (!store.Archive()) ? Err(409, "Zarchiwizować można tylko zakończoną akcję.") : Results.Ok();
			}
		}));
		endpoints.MapTeren(store);
		endpoints.MapRaport(store);
		endpoints.MapCzuwanie(store);
		app.MapRozkazy(endpoints, store, radio);
		endpoints.MapPost("/op/status", (Func<JsonElement, IResult>)((JsonElement b) =>
		{
			string text4 = b.Str("status", 20);
			bool flag;
			switch (text4)
			{
			case "aktywna":
			case "wstrzymana":
			case "zakończona":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (!flag)
			{
				return Err(400, "Nieznany stan.");
			}
			lock (store.Gate)
			{
				if (store.Closed)
				{
					return Err(409, "Brak otwartej akcji.");
				}
				store.Op.Status = text4;
				if (text4 == "zakończona")
				{
					store.Op.End = Store.Now;
				}
				store.Write("op", store.Op);
				store.Note("DOWÓDCA", "Stan akcji: " + text4);
				if (text4 == "zakończona")
				{
					foreach (Invite item3 in store.Invites.Values.Where((Invite i) => !i.Revoked))
					{
						item3.Revoked = true;
						store.Write("invite", item3);
					}
					foreach (Participant value3 in store.Parts.Values)
					{
						value3.LeaseUntil = 0L;
						store.Write("part", value3);
					}
					store.Note("DOWÓDCA", "Unieważniono zaproszenia i dostęp uczestników");
				}
				return Odp.Json(new
				{
					ok = true
				});
			}
		}));
		endpoints.MapPut("/plan", (Func<JsonElement, IResult>)((JsonElement b) =>
		{
			lock (store.Gate)
			{
				if (store.Closed)
				{
					return Err(409, "Brak otwartej akcji.");
				}
				store.Op.Plan = b.Clone();
				store.PlanVer++;
				store.Write("op", store.Op);
				return Odp.Json(new
				{
					ok = true
				});
			}
		}));
		endpoints.MapPost("/invite", (Func<JsonElement, IResult>)((JsonElement b) =>
		{
			lock (store.Gate)
			{
				if (store.Closed)
				{
					return Err(409, "Brak otwartej akcji.");
				}
				string text4 = Store.Token();
				string role = ((b.Str("role", 30) == "obserwator") ? "obserwator" : "uczestnik");
				Invite invite = new Invite
				{
					Id = Store.Id(),
					Hash = Store.Hash(text4),
					Label = b.Str("label", 60),
					Role = role,
					Formation = b.Str("formation", 30),
					First = b.Str("first", 40),
					Last = b.Str("last", 60),
					Expires = Store.Now + (long)(Math.Clamp(b.Num("hours") ?? 12.0, 0.01, 72.0) * 3600000.0),
					MaxUses = (int)Math.Clamp(b.Num("maxUses") ?? 1.0, 1.0, 200.0)
				};
				store.Invites[invite.Id] = invite;
				store.Write("invite", invite);
				store.Note("DOWÓDCA", "Zaproszenie: " + invite.Label);
				string value = Addresses()[0];
				string text5 = $"u={Uri.EscapeDataString($"https://{value}:{tlsPort}")}&f={fingerprint}&t={text4}";
				return Odp.Json(new
				{
					Id = invite.Id,
					Expires = invite.Expires,
					joinUrl = $"http://{value}:{httpPort}/j#{text5}",
					secureJoinUrl = $"https://{value}:{tlsPort}/j#{text5}",
					secureDownloadUrl = $"https://{value}:{tlsPort}/pobierz",
					appLink = "sokol://join?" + text5
				});
			}
		}));
		endpoints.MapPost("/invite/{id}/revoke", (Func<string, IResult>)((string id) =>
		{
			lock (store.Gate)
			{
				if (!store.Invites.TryGetValue(id, out var value))
				{
					return Results.NotFound();
				}
				value.Revoked = true;
				store.Write("invite", value);
				store.Note("DOWÓDCA", "Odwołano zaproszenie: " + value.Label);
				return Odp.Json(new
				{
					ok = true
				});
			}
		}));
		endpoints.MapPost("/participant/{id}", (Func<string, JsonElement, IResult>)((string id, JsonElement b) =>
		{
			lock (store.Gate)
			{
				if (!store.Parts.TryGetValue(id, out var value))
				{
					return Results.NotFound();
				}
				if (store.Closed)
				{
					return Err(409, "Akcja jest zakończona.");
				}
				switch (b.Str("action", 20))
				{
				case "approve":
					if (value.Status != "aktywny" && store.Seats(value.Id) >= 90)
					{
						return Err(409, "Brak miejsc: limit 90 telefonów.");
					}
					value.Status = "aktywny";
					if (value.Approved == 0L)
					{
						value.Approved = Store.Now;
					}
					value.LeaseUntil = Store.Now + 300000;
					break;
				case "reject":
					value.Status = "odrzucony";
					value.LeaseUntil = 0L;
					break;
				case "remove":
					value.Status = "usunięty";
					value.LeaseUntil = 0L;
					break;
				}
				string text4 = b.Str("formation", 30);
				if (text4.Length > 0)
				{
					value.Formation = text4;
				}
				string text5 = b.Str("func", 40);
				if (text5.Length > 0)
				{
					value.Func = text5;
				}
				store.Write("part", value);
				store.Note("DOWÓDCA", $"{value.Call} {value.First} {value.Last}: {value.Status}");
				return Odp.Json(new
				{
					ok = true
				});
			}
		}));
		endpoints.MapPost("/formations", (Func<List<Formation>, IResult>)((List<Formation> list) =>
		{
			List<Formation> list2 = list.Where((Formation f) =>
			{
				string id = f.Id;
				if (id != null)
				{
					int length = id.Length;
					if (length > 0 && length <= 30)
					{
						id = f.Name;
						if (id != null)
						{
							length = id.Length;
							if (length > 0 && length <= 40)
							{
								return Regex.IsMatch(f.Color ?? "", "^#[0-9a-fA-F]{6}$");
							}
						}
					}
				}
				return false;
			}).Take(30).ToList();
			if (list2.Count == 0)
			{
				return Err(400, "Pusta lista formacji.");
			}
			lock (store.Gate)
			{
				store.Formations = list2;
				store.KeepTeam();
				store.Write("formations", store.Formations);
				return Odp.Json(new
				{
					ok = true
				});
			}
		}));
		endpoints.MapPost("/message", (Func<JsonElement, IResult>)((JsonElement b) =>
		{
			string text4 = b.Str("text", 1000);
			if (text4.Length == 0)
			{
				return Err(400, "Pusta wiadomość.");
			}
			lock (store.Gate)
			{
				if (store.Closed)
				{
					return Err(409, "Akcja jest zakończona.");
				}
				string to = b.Str("to", 40);
				if (to.Length == 0)
				{
					to = "all";
				}
				if (!(to == "all") && (!to.StartsWith("f:") || !store.Formations.Any((Formation f) => "f:" + f.Id == to)) && !store.Parts.ContainsKey(to))
				{
					return Err(400, "Nieznany odbiorca.");
				}
				Msg msg = store.AddMsg(new Msg
				{
					Id = Store.Id(),
					From = "DOWÓDCA",
					Fm = "",
					To = to,
					Text = text4,
					Prio = b.Flag("prio")
				});
				return Odp.Json(new { msg.Id, msg.N });
			}
		}));
		endpoints.MapPost("/op/chat", (Func<JsonElement, IResult>)((JsonElement b) =>
		{
			lock (store.Gate)
			{
				if (store.Closed)
				{
					return Err(409, "Brak otwartej akcji.");
				}
				store.Op.ChatAll = b.Flag("all");
				store.Write("op", store.Op);
				store.Note("DOWÓDCA", store.Op.ChatAll ? "Uczestnicy mogą pisać do wszystkich" : "Pisanie do wszystkich tylko dla dowódcy");
				return Odp.Json(new
				{
					ok = true
				});
			}
		}));
		endpoints.MapPost("/czlonek/{id}", (Func<HttpContext, string, JsonElement, IResult>)((HttpContext c, string id, JsonElement b) =>
		{
			if (!MayVerify(c, out var who))
			{
				return NotBoard();
			}
			string text4 = b.Str("action", 20);
			Member member = null;
			string text6;
			lock (members.Gate)
			{
				if (!members.All.TryGetValue(id, out var value))
				{
					return Results.NotFound();
				}
				bool flag = ((text4 == "block" || text4 == "delete") ? true : false);
				if (flag && value.Board && value.Status == "zatwierdzony" && Enumerable.Count(members.All.Values, (Member x) => x.Board && x.Status == "zatwierdzony") <= 1)
				{
					return Err(409, "To jedyny członek zarządu. Najpierw dodaj drugiego.");
				}
				switch (text4)
				{
				case "approve":
				case "unblock":
					value.Status = "zatwierdzony";
					if (value.Approved == 0L)
					{
						value.Approved = Store.Now;
					}
					value.VerifiedBy = who;
					member = value;
					break;
				case "block":
					value.Status = "zablokowany";
					value.Devices.Clear();
					break;
				case "delete":
					value.Status = "usunięty";
					value.Devices.Clear();
					members.Save(value);
					members.All.Remove(id);
					break;
				default:
					if (text4.Length > 0)
					{
						return Err(400, "Nieznana czynność.");
					}
					break;
				}
				string text5 = b.Str("rank", 40);
				if (text5.Length > 0 && Members.ValidRank(text5))
				{
					value.Rank = text5;
				}
				string f = b.Str("formation", 30);
				if (f.Length > 0 && store.Formations.Any((Formation x) => x.Id == f))
				{
					value.Formation = f;
				}
				if (b.TryGetProperty("leader", out var value2))
				{
					value.Role = (b.Flag("leader") ? "dowodca" : "");
					value.WantsLeader = false;
				}
				if (b.TryGetProperty("board", out value2))
				{
					if (!b.Flag("board") && value.Board && Enumerable.Count(members.All.Values, (Member x) => x.Board && x.Status == "zatwierdzony") <= 1)
					{
						return Err(409, "To jedyny członek zarządu. Najpierw dodaj drugiego.");
					}
					value.Board = b.Flag("board");
				}
				if (text4 != "delete")
				{
					members.Save(value);
				}
				text6 = $"{value.Number} {value.First} {value.Last}";
			}
			lock (store.Gate)
			{
				if ((text4 == "block" || text4 == "delete") ? true : false)
				{
					foreach (Participant item4 in store.Parts.Values.Where((Participant p) =>
					{
						bool flag2 = p.MemberId == id;
						bool flag3 = flag2;
						if (flag3)
						{
							bool flag4;
							switch (p.Status)
							{
							case "aktywny":
							case "oczekuje":
							case "gotowość":
								flag4 = true;
								break;
							default:
								flag4 = false;
								break;
							}
							flag3 = flag4;
						}
						return flag3;
					}).ToList())
					{
						item4.Status = "usunięty";
						item4.LeaseUntil = 0L;
						store.Write("part", item4);
					}
				}
				if (member != null)
				{
					Ready(member);
				}
				if (store.Op != null && !store.Closed)
				{
					Store store2 = store;
					string who2 = ((who == "centrum") ? "DOWÓDCA" : who);
					string text7 = text6;
					store2.Note(who2, "Konto " + text7 + ": " + text4 switch
					{
						"approve" => "zatwierdzone", 
						"block" => "zablokowane", 
						"unblock" => "odblokowane", 
						"delete" => "usunięte", 
						_ => "zmiana danych", 
					});
				}
			}
			return Odp.Json(new
			{
				ok = true
			});
		}));
		endpoints.MapPost("/czlonek/{id}/reset", (Func<HttpContext, string, IResult>)((HttpContext c, string id) =>
		{
			if (!MayVerify(c, out var _))
			{
				return NotBoard();
			}
			string text4 = new string((from x in RandomNumberGenerator.GetBytes(8)
				select "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"[x % "ABCDEFGHJKLMNPQRSTUVWXYZ23456789".Length]).ToArray());
			lock (members.Gate)
			{
				if (!members.All.TryGetValue(id, out var value))
				{
					return Results.NotFound();
				}
				value.ResetHash = Store.Hash(text4);
				value.ResetUntil = Store.Now + 86400000;
				members.Save(value);
			}
			return Odp.Json(new
			{
				code = text4
			});
		}));
		endpoints.MapPost("/grupa", (Func<IResult>)(() =>
		{
			GroupCode groupCode;
			lock (members.Gate)
			{
				foreach (GroupCode item5 in members.Codes.Values.Where((GroupCode g) => !g.Revoked))
				{
					item5.Revoked = true;
					members.Save(item5);
				}
				groupCode = new GroupCode
				{
					Id = Store.Id(),
					Token = Store.Token(),
					Created = Store.Now
				};
				members.Codes[groupCode.Id] = groupCode;
				members.Save(groupCode);
			}
			return Odp.Json(GroupLinks(groupCode));
		}));
		endpoints.MapPost("/konta-wifi", (Func<JsonElement, IResult>)((JsonElement b) =>
		{
			lock (members.Gate)
			{
				members.LanOpen = b.Flag("on");
			}
			return Odp.Json(new
			{
				ok = true
			});
		}));
		endpoints.MapPost("/grupa/revoke", (Func<IResult>)(() =>
		{
			lock (members.Gate)
			{
				foreach (GroupCode item6 in members.Codes.Values.Where((GroupCode g) => !g.Revoked))
				{
					item6.Revoked = true;
					members.Save(item6);
				}
			}
			return Odp.Json(new
			{
				ok = true
			});
		}));
		endpoints.MapPost("/sos/{id}/ack", (Func<string, IResult>)((string id) =>
		{
			lock (store.Gate)
			{
				if (!store.Alarms.TryGetValue(id, out var value))
				{
					return Results.NotFound();
				}
				value.AckBy = "DOWÓDCA";
				value.AckT = Store.Now;
				store.Write("sos", value);
				store.Note("DOWÓDCA", "Potwierdzono SOS");
				return Odp.Json(new
				{
					ok = true
				});
			}
		}));
		endpoints.MapPost("/report", (Func<JsonElement, IResult>)((JsonElement b) =>
		{
			string text4 = b.Str("type", 20);
			if (!Store.ReportTypes.Contains(text4))
			{
				return Err(400, "Błędny rodzaj zgłoszenia.");
			}
			byte[] array = Photos.Read(b, out var bad);
			if (bad)
			{
				return Err(400, "Zdjęcie musi być plikiem JPEG do 6 MB.");
			}
			lock (store.Gate)
			{
				if (store.Closed)
				{
					return Err(409, "Akcja jest zakończona.");
				}
				Report report = new Report
				{
					Id = Store.Id(),
					Type = text4,
					Note = b.Str("note", 500),
					Lat = b.Num("lat"),
					Lon = b.Num("lon"),
					T = Store.Now,
					Recv = Store.Now
				};
				if (array != null)
				{
					report.Photo = report.Id + ".jpg";
					File.WriteAllBytes(Path.Combine(data, "zdjecia", report.Photo), array);
				}
				store.Reports[report.Id] = report;
				store.Write("report", report);
				store.Note("DOWÓDCA", "Zgłoszenie: " + text4);
				return Odp.Json(new { report.Id });
			}
		}));
		endpoints.MapPost("/report/{id}/status", (Func<string, JsonElement, IResult>)((string id, JsonElement b) =>
		{
			string text4 = b.Str("status", 20);
			bool flag;
			switch (text4)
			{
			case "nowe":
			case "sprawdzane":
			case "potwierdzone":
			case "odrzucone":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (!flag)
			{
				return Err(400, "Nieznany stan.");
			}
			lock (store.Gate)
			{
				if (!store.Reports.TryGetValue(id, out var value))
				{
					return Results.NotFound();
				}
				value.Status = text4;
				store.Write("report", value);
				return Odp.Json(new
				{
					ok = true
				});
			}
		}));
		endpoints.MapGet("/photo/{name}", (Func<string, IResult>)((string name) =>
		{
			string path4 = Path.Combine(data, "zdjecia", Path.GetFileName(name));
			return (!name.EndsWith(".jpg") || !File.Exists(path4)) ? Results.NotFound() : Results.File(path4, "image/jpeg");
		}));
		endpoints.MapGet("/film/{name}", (Func<string, IResult>)((string name) =>
		{
			if (!name.EndsWith(".jpg"))
			{
				string text4 = store.Photo(name);
				if (text4 != null)
				{
					return Results.File(text4, Films.Type(name), null, null, null, enableRangeProcessing: true);
				}
			}
			return Results.NotFound();
		}));
		app.MapPost("/api/invite/check", (Func<HttpContext, JsonElement, IResult>)((HttpContext c, JsonElement b) =>
		{
			if (TooMany(c))
			{
				return Err(429, "Za dużo prób. Odczekaj minutę.");
			}
			lock (store.Gate)
			{
				var (invite, result2) = store.Find(b.Str("token", 100));
				return result2 ?? Odp.Json(new
				{
					code = store.Op.Code,
					First = invite.First,
					Last = invite.Last,
					Formation = invite.Formation,
					Role = invite.Role,
					formations = store.Formations.Where((Formation f) => f.Id != "sokol"),
					ranks = Members.RankLists,
					funcs = Members.Funcs
				}, Store.Json);
			}
		}));
		app.MapPost("/api/join", (Func<HttpContext, JsonElement, IResult>)((HttpContext c, JsonElement b) =>
		{
			if (TooMany(c))
			{
				return Err(429, "Za dużo prób. Odczekaj minutę.");
			}
			string text4 = b.Str("secret", 100);
			string device = b.Str("deviceId", 60);
			string text5 = b.Str("first", 40);
			string text6 = b.Str("last", 60);
			if (text4.Length < 24 || device.Length < 8 || text5.Length == 0 || text6.Length == 0)
			{
				return Err(400, "Podaj imię i nazwisko.");
			}
			lock (store.Gate)
			{
				string hash = Store.Hash(text4);
				Participant participant = store.Parts.Values.FirstOrDefault((Participant p) => p.SecretHash == hash && p.DeviceId == device);
				if (participant != null && !store.Closed)
				{
					return Odp.Json(new
					{
						participantId = participant.Id,
						Status = participant.Status
					});
				}
				var (invite, result2) = store.Find(b.Str("token", 100));
				if (result2 != null)
				{
					return result2;
				}
				if (Enumerable.Count(store.Parts.Values, (Participant p) => p.Status == "oczekuje") >= 200)
				{
					return Err(409, "Za dużo oczekujących zgłoszeń.");
				}
				string formation = invite.Formation;
				string formation2 = ((formation != null && formation.Length > 0) ? invite.Formation : b.Str("formation", 30));
				if (formation2 == "sokol" || store.Formations.All((Formation f) => f.Id != formation2))
				{
					formation2 = "ochotnik";
				}
				int value = Enumerable.Count(store.Parts.Values, (Participant p) => p.Formation == formation2) + 1;
				string text7 = formation2.ToUpperInvariant();
				text7 = text7.Substring(0, Math.Min(3, text7.Length));
				Participant participant2 = new Participant
				{
					Id = Store.Id(),
					Call = $"{text7}-{value:00}",
					First = text5,
					Last = text6,
					Formation = formation2,
					Func = b.Str("func", 40),
					Role = invite.Role,
					DeviceId = device,
					SecretHash = hash,
					InviteId = invite.Id,
					Created = Store.Now,
					Rank = (Members.ValidRank(b.Str("rank", 40)) ? b.Str("rank", 40) : "")
				};
				invite.Uses++;
				store.Write("invite", invite);
				store.Parts[participant2.Id] = participant2;
				store.Write("part", participant2);
				store.Note(participant2.Call, "Zgłoszenie: " + text5 + " " + text6);
				return Odp.Json(new
				{
					participantId = participant2.Id,
					Status = participant2.Status
				});
			}
		}));
		Dictionary<string, (long from, int n)> authTries = new Dictionary<string, (long, int)>();
		(string hash, string salt, int iter) dummy = Members.HashPass(Store.Token());
		app.MapPost("/api/konto/sprawdz", (Func<HttpContext, JsonElement, IResult>)((HttpContext c, JsonElement b) =>
		{
			if (TooManyAuth(c))
			{
				return Err(429, "Za dużo prób. Odczekaj minutę.");
			}
			lock (members.Gate)
			{
				if (members.ValidGroup(b.Str("group", 100)) == null)
				{
					return Err(403, "Kod grupy jest nieważny. Poproś dowódcę o aktualny.");
				}
			}
			return Odp.Json(new
			{
				ok = true,
				formations = store.Formations,
				ranks = Members.RankLists
			}, Store.Json);
		}));
		app.MapPost("/api/konto/rejestracja", (Func<HttpContext, JsonElement, IResult>)((HttpContext c, JsonElement b) =>
		{
			if (TooManyAuth(c))
			{
				return Err(429, "Za dużo prób. Odczekaj minutę.");
			}
			string text4 = b.Str("first", 40);
			string text5 = b.Str("last", 60);
			string text6 = b.Str("rank", 40);
			string text7 = b.Str("deviceId", 60);
			string text8 = Raw(b, "password");
			string reg = b.Str("regId", 60);
			string text9 = b.Str("group", 100);
			if (text4.Length == 0 || text5.Length == 0)
			{
				return Err(400, "Podaj imię i nazwisko.");
			}
			if (!Members.ValidRank(text6))
			{
				return Err(400, "Wybierz stopień z listy.");
			}
			if (text7.Length < 8)
			{
				return Err(400, "Błędne żądanie.");
			}
			int passIter;
			string text12;
			string h;
			if (text8 == null)
			{
				string text10 = b.Str("passHash", 80);
				string text11 = b.Str("passSalt", 80);
				passIter = (int)b.Num("passIter").GetValueOrDefault();
				text12 = text11;
				h = text10;
				if (reg.Length < 16 || !Members.GoodHash(h, text12, b.Num("passIter")))
				{
					return Err(400, "Błędne żądanie.");
				}
			}
			else
			{
				string text13 = Members.PassProblem(text8);
				if (text13 != null)
				{
					return Err(400, text13);
				}
				(h, text12, passIter) = Members.HashPass(text8);
			}
			Member member;
			string token;
			lock (members.Gate)
			{
				member = ((reg.Length < 16) ? null : members.All.Values.FirstOrDefault((Member x) => x.RegId == reg && x.PassHash == h));
				if (member != null)
				{
					return (member.Status == "zablokowany") ? Err(403, "Konto zablokowane. Skontaktuj się z dowódcą.") : Odp.Json(new
					{
						token = members.AddDevice(member, text7),
						profile = Profile(member)
					}, Store.Json);
				}
				bool flag = members.ValidGroup(text9) != null;
				if (!flag && text9.Length > 0)
				{
					return Err(403, "Kod dla członków jest nieważny. Poproś dowódcę o aktualny.");
				}
				if (!flag && (remoteAdmin || !SameNetwork(c)))
				{
					return Err(403, "Do tego centrum potrzebny jest kod dla członków od dowódcy.");
				}
				if (!flag && !members.LanOpen)
				{
					return Err(403, "Dowódca wyłączył zakładanie kont bez kodu. Zeskanuj kod dla członków.");
				}
				if (Enumerable.Count(members.All.Values, (Member x) => x.Status == "oczekuje") >= 300)
				{
					return Err(409, "Za dużo kont czeka na zatwierdzenie.");
				}
				member = new Member
				{
					Id = Store.Id(),
					Number = members.NextNumber(),
					Rank = text6,
					First = text4,
					Last = text5,
					Formation = "sokol",
					PassHash = h,
					PassSalt = text12,
					PassIter = passIter,
					WantsLeader = b.Flag("leader"),
					RegId = reg,
					Via = (flag ? "kod" : "wifi"),
					Created = Store.Now
				};
				members.All[member.Id] = member;
				token = members.AddDevice(member, text7);
			}
			return Odp.Json(new
			{
				token = token,
				profile = Profile(member)
			}, Store.Json);
		}));
		app.MapPost("/api/konto/logowanie", (Func<HttpContext, JsonElement, IResult>)((HttpContext c, JsonElement b) =>
		{
			if (TooManyAuth(c))
			{
				return Err(429, "Za dużo prób. Odczekaj minutę.");
			}
			string number = b.Str("number", 20);
			string pass = Raw(b, "password") ?? "";
			string text4 = b.Str("deviceId", 60);
			if (text4.Length < 8)
			{
				return Err(400, "Błędne żądanie.");
			}
			if (Locked(number, fail: false))
			{
				return Err(429, "Za dużo błędnych prób. Odczekaj 15 minut.");
			}
			string hash = dummy.hash;
			string salt = dummy.salt;
			int iter = dummy.iter;
			Member member;
			lock (members.Gate)
			{
				member = members.ByNumber(number);
				if (member != null)
				{
					string passHash = member.PassHash;
					string passSalt = member.PassSalt;
					iter = member.PassIter;
					salt = passSalt;
					hash = passHash;
				}
			}
			if (!Members.CheckPass(pass, hash, salt, iter) || member == null)
			{
				Locked(number, fail: true);
				return Err(401, "Zły numer członka lub hasło.");
			}
			if (member.Status == "zablokowany")
			{
				return Err(403, "Konto zablokowane. Skontaktuj się z dowódcą.");
			}
			string token;
			lock (members.Gate)
			{
				token = members.AddDevice(member, text4);
			}
			return Odp.Json(new
			{
				token = token,
				profile = Profile(member)
			}, Store.Json);
		}));
		app.MapPost("/api/konto/haslo", (Func<HttpContext, JsonElement, IResult>)((HttpContext c, JsonElement b) =>
		{
			if (TooManyAuth(c))
			{
				return Err(429, "Za dużo prób. Odczekaj minutę.");
			}
			string number = b.Str("number", 20);
			string s = b.Str("code", 20).ToUpperInvariant();
			string text4 = b.Str("deviceId", 60);
			string pass = Raw(b, "password");
			if (text4.Length < 8)
			{
				return Err(400, "Błędne żądanie.");
			}
			string text5 = Members.PassProblem(pass);
			if (text5 != null)
			{
				return Err(400, text5);
			}
			if (Locked(number, fail: false))
			{
				return Err(429, "Za dużo błędnych prób. Odczekaj 15 minut.");
			}
			lock (members.Gate)
			{
				Member member = members.ByNumber(number);
				if (member == null || member.ResetHash == null || member.ResetUntil < Store.Now || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(member.ResetHash), Encoding.UTF8.GetBytes(Store.Hash(s))))
				{
					Locked(number, fail: true);
					return Err(401, "Zły numer członka lub kod. Kod od dowódcy jest ważny 24 godziny.");
				}
			}
			var (text6, text7, num) = Members.HashPass(pass);
			lock (members.Gate)
			{
				Member member2 = members.ByNumber(number);
				if (member2 == null || member2.ResetHash == null)
				{
					return Err(401, "Kod został już użyty.");
				}
				if (member2.Status == "zablokowany")
				{
					return Err(403, "Konto zablokowane. Skontaktuj się z dowódcą.");
				}
				Member member3 = member2;
				Member member4 = member2;
				string passHash = text6;
				string passSalt = text7;
				int passIter = num;
				member2.PassHash = passHash;
				member3.PassSalt = passSalt;
				member4.PassIter = passIter;
				member2.ResetHash = null;
				member2.ResetUntil = 0L;
				member2.Devices.Clear();
				string token = members.AddDevice(member2, text4);
				return Odp.Json(new
				{
					token = token,
					profile = Profile(member2)
				}, Store.Json);
			}
		}));
		app.MapGet("/api/konto", (Func<HttpContext, IResult>)((HttpContext c) =>
		{
			var (m, result2) = MemberAuth(c);
			if (result2 != null)
			{
				return result2;
			}
			object op = null;
			string joined = null;
			lock (store.Gate)
			{
				if (store.Op != null && !store.Closed)
				{
					op = new
					{
						store.Op.Code,
						store.Op.Status
					};
					joined = store.Parts.Values.FirstOrDefault((Participant p) => p.MemberId == m.Id)?.Status;
				}
			}
			return Odp.Json(new
			{
				serwery = Servers(),
				apk = NowaApka(),
				profile = Profile(m),
				op = op,
				joined = joined,
				ranks = Members.RankLists,
				funcs = Members.Funcs,
				formations = store.Formations
			}, Store.Json);
		}));
		app.MapPost("/api/konto/dolacz", (Func<HttpContext, JsonElement, IResult>)((HttpContext c, JsonElement b) =>
		{
			var (m, result2) = MemberAuth(c);
			if (result2 != null)
			{
				return result2;
			}
			if (m.Status != "zatwierdzony")
			{
				return Err(403, "Konto czeka na zatwierdzenie przez dowódcę.");
			}
			string text4 = b.Str("secret", 100);
			string text5 = b.Str("deviceId", 60);
			string text6 = b.Str("func", 40);
			if (text4.Length < 24 || text5.Length < 8)
			{
				return Err(400, "Błędne żądanie.");
			}
			lock (store.Gate)
			{
				if (store.Closed)
				{
					return Err(409, "Nie ma teraz trwającej akcji.");
				}
				Participant participant = store.Parts.Values.FirstOrDefault((Participant x) => x.MemberId == m.Id);
				bool flag = participant != null;
				bool flag2 = flag;
				string status;
				if (flag2)
				{
					status = participant.Status;
					bool flag3 = ((status == "usunięty" || status == "odrzucony") ? true : false);
					flag2 = flag3;
				}
				if (flag2)
				{
					return Err(403, "Dowódca wycofał Cię z tej akcji.");
				}
				if (participant == null)
				{
					participant = new Participant
					{
						Id = Store.Same(store.Op.Id, m.Id),
						MemberId = m.Id,
						Call = m.Number,
						Role = "uczestnik",
						InviteId = "",
						Created = Store.Now
					};
					store.Parts[participant.Id] = participant;
				}
				string text7 = Store.Hash(text4);
				if (participant.SecretHash != text7)
				{
					participant.LastSeq = 0L;
				}
				Participant participant2 = participant;
				Participant participant3 = participant;
				Participant participant4 = participant;
				Participant participant5 = participant;
				Participant participant6 = participant;
				Participant participant7 = participant;
				status = m.First;
				string last = m.Last;
				string rank = m.Rank;
				string formation = m.Formation;
				string deviceId = text5;
				string secretHash = text7;
				participant2.First = status;
				participant3.Last = last;
				participant4.Rank = rank;
				participant5.Formation = formation;
				participant6.DeviceId = deviceId;
				participant7.SecretHash = secretHash;
				if (Members.Funcs.Contains(text6))
				{
					participant.Func = text6;
				}
				if (participant.Status != "aktywny")
				{
					if (store.Seats(participant.Id) < 90)
					{
						participant.Status = "aktywny";
						if (participant.Approved == 0L)
						{
							participant.Approved = Store.Now;
						}
						participant.LeaseUntil = Store.Now + 300000;
					}
					else
					{
						participant.Status = "oczekuje";
					}
				}
				store.Write("part", participant);
				store.Note(participant.Call, $"Członek w akcji: {m.Rank} {m.First} {m.Last}");
				return Odp.Json(new
				{
					participantId = participant.Id,
					Status = participant.Status
				});
			}
		}));
		app.MapPost("/api/konto/kody", (Func<HttpContext, IResult>)((HttpContext c) =>
		{
			var (member, result2) = MemberAuth(c);
			if (result2 != null)
			{
				return result2;
			}
			if (member.Status != "zatwierdzony" || member.Role != "dowodca")
			{
				return Err(403, "Kody QR widzi tylko dowódca drużyny.");
			}
			string value = Addresses()[0];
			string text4 = null;
			string op = null;
			long expires = 0L;
			object obj;
			lock (members.Gate)
			{
				GroupCode groupCode = members.Codes.Values.FirstOrDefault((GroupCode x) => !x.Revoked);
				if (groupCode == null)
				{
					groupCode = new GroupCode
					{
						Id = Store.Id(),
						Token = Store.Token(),
						Created = Store.Now
					};
					members.Codes[groupCode.Id] = groupCode;
					members.Save(groupCode);
				}
				obj = GroupLinks(groupCode);
			}
			lock (store.Gate)
			{
				if (!store.Closed)
				{
					string text5 = Store.Token();
					op = store.Op.Code;
					expires = Store.Now + 43200000;
					Invite invite = new Invite
					{
						Id = Store.Id(),
						Hash = Store.Hash(text5),
						Label = "Dowódca drużyny " + member.Number,
						Role = "uczestnik",
						Formation = "",
						First = "",
						Last = "",
						Expires = expires,
						MaxUses = 50
					};
					store.Invites[invite.Id] = invite;
					store.Write("invite", invite);
					store.Note(member.Number, "Zaproszenie z telefonu dowódcy drużyny");
					text4 = $"http://{value}:{httpPort}/j#u={Uri.EscapeDataString($"https://{value}:{tlsPort}")}&f={fingerprint}&t={text5}";
				}
			}
			return Odp.Json(new
			{
				app = $"http://{value}:{httpPort}/pobierz",
				join = text4,
				op = op,
				expires = expires,
				group = obj
			}, Store.Json);
		}));
		app.MapPost("/api/konto/wyloguj", (Func<HttpContext, IResult>)((HttpContext c) =>
		{
			string text4 = c.Request.Headers.Authorization.ToString();
			lock (members.Gate)
			{
				object obj;
				if (!text4.StartsWith("Bearer "))
				{
					obj = null;
				}
				else
				{
					Members members2 = members;
					string text5 = text4;
					obj = members2.ByToken(text5.Substring(7, text5.Length - 7));
				}
				Member member = (Member)obj;
				if (member != null)
				{
					string text5 = text4;
					string hash = Store.Hash(text5.Substring(7, text5.Length - 7));
					member.Devices.RemoveAll((Device d) => d.Hash == hash);
					members.Save(member);
				}
			}
			return Odp.Json(new
			{
				ok = true
			});
		}));
		app.MapGet("/api/session", (Func<HttpContext, long?, long?, string, IResult>)((HttpContext c, long? since, long? plan, string? rozkazy) =>
		{
			lock (store.Gate)
			{
				var (p, result2) = store.Auth(c, allowPending: true);
				if (result2 != null)
				{
					return result2;
				}
				bool flag = p.Status == "aktywny";
				if (flag && since > p.MsgSeen)
				{
					p.MsgSeen = Math.Min(since.Value, store.MsgSeq);
				}
				string status = p.Status;
				string call = p.Call;
				string first = p.First;
				string last = p.Last;
				string rank = p.Rank;
				long lastSeq = p.LastSeq;
				string memberId = p.MemberId;
				var (orders, ordTag) = flag ? store.DlaTelefonu(p, rozkazy ?? "") : (null, null);
				return Odp.Json(new
				{
					orders = orders,
					ordTag = ordTag,
					Status = status,
					Call = call,
					First = first,
					Last = last,
					Rank = rank,
					LastSeq = lastSeq,
					member = (memberId != null && memberId.Length > 0),
					formation = store.Formations.FirstOrDefault((Formation f) => f.Id == p.Formation),
					op = new
					{
						Code = store.Op.Code,
						Status = store.Op.Status,
						goal = (flag ? store.Op.Goal : "")
					},
					serwery = Servers(),
					apk = NowaApka(),
					chatAll = store.Op.ChatAll,
					formations = (flag ? store.Formations : null),
					planVer = store.PlanVer,
					plan = ((flag && plan != store.PlanVer) ? store.Op.Plan : ((JsonElement?)null)),
					messages = (flag ? (from m in store.Msgs.Where((Msg m) => m.N > since.GetValueOrDefault() && store.Visible(m, p)).Take(200)
						select new
						{
							Id = m.Id,
							N = m.N,
							From = m.From,
							Fm = m.Fm,
							Text = m.Text,
							Prio = m.Prio,
							T = m.T,
							mine = (m.Pid == p.Id),
							ch = ((m.To == "all") ? "all" : (m.To.StartsWith("f:") ? "f" : "dm"))
						}).ToList() : null),
					sos = from s in store.Alarms.Values
						where s.Pid == p.Id
						select new
						{
							ClientId = s.ClientId,
							acked = (s.AckT > 0)
						},
					time = Store.Now
				}, Store.Json);
			}
		}));
		app.MapPost("/api/positions", (Func<HttpContext, JsonElement, IResult>)((HttpContext c, JsonElement b) =>
		{
			lock (store.Gate)
			{
				var (participant, result2) = store.Auth(c, late: true);
				if (result2 != null)
				{
					return result2;
				}
				if (participant.Role == "obserwator")
				{
					return Err(403, "Obserwator nie wysyła pozycji.");
				}
				if (store.Op.Status == "planowana")
				{
					return Err(425, "Akcja jeszcze nie ruszyła.");
				}
				JsonElement property = b.GetProperty("points");
				if (property.GetArrayLength() > 500)
				{
					return Err(413, "Za duża paczka.");
				}
				int num = 0;
				int num2 = 0;
				long now = Store.Now;
				long num3 = participant.LastSeq;
				long off = store.Zegar(participant, b, property.EnumerateArray().Select((JsonElement e) => (long)e.Num("t").GetValueOrDefault()).DefaultIfEmpty(0L).Max());
				long doKiedy = (store.Closed ? store.Op.End : now) + 120000;
				foreach (JsonElement item7 in from e in property.EnumerateArray()
					orderby e.Num("seq").GetValueOrDefault()
					select e)
				{
					Pos pos = new Pos
					{
						Pid = participant.Id,
						Seq = (long)item7.Num("seq").GetValueOrDefault(),
						T = (long)item7.Num("t").GetValueOrDefault() + off,
						Lat = (item7.Num("lat") ?? 999.0),
						Lon = (item7.Num("lon") ?? 999.0),
						Acc = (item7.Num("acc") ?? 999.0),
						Spd = item7.Num("spd").GetValueOrDefault(),
						Hdg = item7.Num("hdg"),
						Alt = item7.Num("alt"),
						Recv = now
					};
					num3 = Math.Max(num3, pos.Seq);
					if (pos.Seq <= participant.LastSeq || Math.Abs(pos.Lat) > 90.0 || Math.Abs(pos.Lon) > 180.0 || pos.Acc < 0.0 || pos.T > doKiedy || pos.T < participant.Approved - 120000)
					{
						num2++;
					}
					else
					{
						participant.LastSeq = pos.Seq;
						participant.LastSeen = now;
						store.Positions.Add(pos);
						store.Write("pos", pos);
						num++;
					}
				}
				return Odp.Json(new
				{
					accepted = num,
					skipped = num2,
					ack = num3
				});
			}
		}));
		app.MapPost("/api/report", (Func<HttpContext, JsonElement, IResult>)((HttpContext c, JsonElement b) =>
		{
			string text4 = b.Str("type", 20);
			string cid = b.Str("clientId", 60);
			if (!Store.ReportTypes.Contains(text4) || cid.Length < 8)
			{
				return Err(400, "Błędny rodzaj zgłoszenia.");
			}
			byte[] array = Photos.Read(b, out var bad);
			if (bad)
			{
				return Err(400, "Zdjęcie musi być plikiem JPEG do 6 MB.");
			}
			lock (store.Gate)
			{
				var (p, result2) = store.Auth(c, late: true);
				if (result2 != null)
				{
					return result2;
				}
				Report report = store.Reports.Values.FirstOrDefault((Report r) => r.Pid == p.Id && r.ClientId == cid);
				if (report != null)
				{
					return Odp.Json(new { report.Id });
				}
				long num = (long)b.Num("film").GetValueOrDefault();
				if (num < 0 || num > 40000000)
				{
					return Err(400, "Film jest za duży (limit 40 MB).");
				}
				if (num > 0 && Enumerable.Count(store.Reports.Values, (Report r) => r.Pid == p.Id && r.Film != null) >= 40)
				{
					return Err(400, "Osiągnięto limit filmów w tej akcji.");
				}
				Report report2 = new Report
				{
					Id = Store.Same(p.Id, cid),
					Pid = p.Id,
					ClientId = cid,
					Type = text4,
					Note = b.Str("note", 500),
					Lat = b.Num("lat"),
					Lon = b.Num("lon"),
					Acc = b.Num("acc").GetValueOrDefault(),
					T = Math.Min(Store.Now, (long)(b.Num("t") ?? ((double)Store.Now)) + store.Zegar(p, b)),
					Recv = Store.Now
				};
				if (array != null)
				{
					report2.Photo = report2.Id + ".jpg";
					File.WriteAllBytes(Path.Combine(data, "zdjecia", report2.Photo), array);
				}
				if (num > 0)
				{
					report2.Film = report2.Id + ((b.Str("filmType", 5) == "mp4") ? ".mp4" : ".webm");
					report2.FilmSize = num;
					report2.FilmSec = (int)Math.Clamp(b.Num("filmSec").GetValueOrDefault(), 0.0, 3600.0);
				}
				store.Reports[report2.Id] = report2;
				store.Write("report", report2);
				store.Note(p.Call, "Zgłoszenie: " + text4);
				return Odp.Json(new { report2.Id });
			}
		}));
		app.MapPost("/api/film/{cid}", (Func<string, long, HttpContext, Task<IResult>>)(async (string cid, long at, HttpContext c) =>
		{
			lock (store.Gate)
			{
				IResult item = store.Auth(c, late: true).Item2;
				if (item != null)
				{
					return item;
				}
			}
			long? contentLength = c.Request.ContentLength;
			bool flag;
			if (contentLength.HasValue)
			{
				long valueOrDefault = contentLength.GetValueOrDefault();
				if (valueOrDefault <= 1100000)
				{
					flag = false;
					goto IL_00b3;
				}
			}
			flag = true;
			goto IL_00b3;
			IL_00b3:
			if (flag)
			{
				return Err(413, "Za duża część filmu.");
			}
			using MemoryStream m = new MemoryStream();
			await c.Request.Body.CopyToAsync(m);
			lock (store.Gate)
			{
				var (p, result2) = store.Auth(c, late: true);
				if (result2 != null)
				{
					return result2;
				}
				Report report = store.Reports.Values.FirstOrDefault((Report x) => x.Pid == p.Id && x.ClientId == cid && x.Film != null);
				if (report == null)
				{
					return Err(404, "Nie ma zgłoszenia do tego filmu.");
				}
				var (num, done) = store.Append(report, at, m.ToArray());
				return (num < 0) ? Err(400, "To nie jest poprawny film.") : Odp.Json(new
				{
					at = num,
					done = done
				});
			}
		}));
		app.MapPost("/api/sos", (Func<HttpContext, JsonElement, IResult>)((HttpContext c, JsonElement b) =>
		{
			string cid = b.Str("clientId", 60);
			if (cid.Length < 8)
			{
				return Err(400, "Błędne żądanie.");
			}
			lock (store.Gate)
			{
				var (p, result2) = store.Auth(c, late: true, sos: true);
				if (result2 != null)
				{
					return result2;
				}
				if (!store.Alarms.Values.Any((Sos s) => s.Pid == p.Id && s.ClientId == cid))
				{
					Sos sos = new Sos
					{
						Id = Store.Same(p.Id, cid),
						Pid = p.Id,
						ClientId = cid,
						T = Math.Min(Store.Now, (long)(b.Num("t") ?? ((double)Store.Now)) + store.Zegar(p, b)),
						Recv = Store.Now,
						Lat = b.Num("lat"),
						Lon = b.Num("lon"),
						FixAge = (long)(b.Num("fixAge") ?? (-1.0))
					};
					Pos ostatnia = store.Positions.LastOrDefault((Pos x) => x.Pid == p.Id);
					if (ostatnia != null && (!sos.Lat.HasValue || !sos.Lon.HasValue || (sos.FixAge >= 0 && ostatnia.T > sos.T - sos.FixAge * 1000 + 5000)))
					{
						sos.Lat = ostatnia.Lat;
						sos.Lon = ostatnia.Lon;
						sos.FixAge = Math.Max(0L, (sos.T - ostatnia.T) / 1000);
					}
					store.Alarms[sos.Id] = sos;
					store.Write("sos", sos);
					store.Note(p.Call, "ALARM SOS" + (sos.Lat.HasValue ? ((sos.FixAge > 300) ? $" (pozycja sprzed {sos.FixAge / 60} min)" : "") : " (telefon nie zna pozycji)") + ((sos.Recv - sos.T > 60000) ? $", dotarł po {(sos.Recv - sos.T) / 60000} min" : "") + (store.Closed ? ", PO ZAKOŃCZENIU AKCJI" : ""));
				}
				return Odp.Json(new
				{
					ok = true
				});
			}
		}));
		app.MapPost("/api/message", (Func<HttpContext, JsonElement, IResult>)((HttpContext c, JsonElement b) =>
		{
			string text4 = b.Str("text", 1000);
			string text5 = b.Str("clientId", 60);
			if (text4.Length == 0 || text5.Length < 8)
			{
				return Err(400, "Pusta wiadomość.");
			}
			string text6 = b.Str("to", 10);
			if (text6.Length == 0)
			{
				text6 = "dowodca";
			}
			bool flag;
			switch (text6)
			{
			case "dowodca":
			case "all":
			case "f":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (!flag)
			{
				return Err(400, "Nieznany kanał.");
			}
			lock (store.Gate)
			{
				var (participant, result2) = store.Auth(c, late: true);
				if (result2 != null)
				{
					return result2;
				}
				string id = participant.Id + "-" + text5;
				if (store.Msgs.Any((Msg m) => m.Id == id))
				{
					return Odp.Json(new
					{
						ok = true
					});
				}
				if (text6 == "all" && !store.Op.ChatAll)
				{
					return Err(403, "Dowódca wyłączył pisanie do wszystkich. Napisz do dowódcy.");
				}
				store.AddMsg(new Msg
				{
					Id = id,
					From = participant.Call,
					Pid = participant.Id,
					Fm = participant.Formation,
					To = ((text6 == "all") ? "all" : ((text6 == "f") ? ("f:" + participant.Formation) : "dowodca")),
					Text = text4
				});
				return Odp.Json(new
				{
					ok = true
				});
			}
		}));
		app.MapPost("/api/leave", (Func<HttpContext, IResult>)((HttpContext c) =>
		{
			lock (store.Gate)
			{
				var (participant, result2) = store.Auth(c, allowPending: true);
				if (result2 != null)
				{
					return result2;
				}
				string memberId = participant.MemberId;
				if (memberId != null && memberId.Length > 0)
				{
					participant.Status = "gotowość";
					participant.SecretHash = null;
				}
				else
				{
					participant.Status = "wyszedł";
				}
				participant.LeaseUntil = 0L;
				store.Write("part", participant);
				store.Note(participant.Call, "Opuścił akcję");
				return Odp.Json(new
				{
					ok = true
				});
			}
		}));
		if (Directory.Exists(web))
		{
			PhysicalFileProvider fileProvider = new PhysicalFileProvider(Path.GetFullPath(web));
			if (Directory.Exists(Path.Combine(web, "tel")))
			{
				PhysicalFileProvider fileProvider2 = new PhysicalFileProvider(Path.GetFullPath(Path.Combine(web, "tel")));
				app.UseDefaultFiles(new DefaultFilesOptions
				{
					FileProvider = fileProvider2,
					RequestPath = "/w"
				});
				app.UseStaticFiles(new StaticFileOptions
				{
					FileProvider = fileProvider2,
					RequestPath = "/w"
				});
			}
			app.UseDefaultFiles(new DefaultFilesOptions
			{
				FileProvider = fileProvider
			});
			app.UseStaticFiles(new StaticFileOptions
			{
				FileProvider = fileProvider
			});
		}
		string text2 = $"sokol://centrum?u={Uri.EscapeDataString($"https://{Addresses()[0]}:{tlsPort}")}&f={fingerprint}&k={adminKey}";
		string text3 = Path.Combine(data, "kod-centrum.txt");
		if (remoteAdmin)
		{
			File.WriteAllText(text3, text2 + Environment.NewLine);
		}
		else if (File.Exists(text3))
		{
			File.Delete(text3);
		}
		Console.WriteLine($"SOKÓŁ CCTVG serwer {Wersja.Nr}\n  Telefony: http://{Addresses()[0]}:{httpPort}/pobierz\n  Dane: {data}");
		Console.WriteLine(remoteAdmin ? ("  Kod dla programu centrum (traktuj jak hasło): " + text3) : $"  Centrum dowodzenia na tym komputerze: http://127.0.0.1:{httpPort}/#k=…  (klucz w pliku klucz-dowodcy.txt)");
		if (int.TryParse(Arg("parent", ""), out var result))
		{
			try
			{
				Process processById = Process.GetProcessById(result);
				processById.WaitForExitAsync().ContinueWith((Task _) =>
				{
					app.Lifetime.StopApplication();
				});
			}
			catch (ArgumentException)
			{
				// okno padło, zanim serwer wstał: bez niego serwer zostałby na zawsze i blokował port następnemu uruchomieniu
				return 0;
			}
		}
		if (backup != null)
		{
			backup.Run(store, members, Environment.MachineName, Urls, app.Lifetime.ApplicationStopping);
		}
		app.Run();
		return 0;
		long WolnyDysk()
		{
			try
			{
				return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(data))).AvailableFreeSpace;
			}
			catch (Exception)
			{
				return -1L;
			}
		}
		// telefon sam porównuje z tym swoją wersję; serwer w internecie nie wystawia strony pobierania po http
		object NowaApka()
		{
			return (remoteAdmin || !File.Exists(apk)) ? null : new { wersja = WersjaApk(), port = httpPort };
		}
		string WersjaApk()
		{
			string plik = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(apk)), "sokol-wersja.txt");
			return File.Exists(plik) ? System.Net.WebUtility.HtmlEncode(File.ReadAllText(plik).Trim()) : Wersja.Nr;
		}
		string SkrotApk()
		{
			long znak = File.GetLastWriteTimeUtc(apk).Ticks;
			if (skrotApk.znak != znak)
			{
				skrotApk = (znak, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(apk))).ToLowerInvariant());
			}
			return skrotApk.skrot;
		}
		string[] Addresses()
		{
			List<(bool, string)> list = new List<(bool, string)>();
			NetworkInterface[] allNetworkInterfaces = NetworkInterface.GetAllNetworkInterfaces();
			foreach (NetworkInterface networkInterface in allNetworkInterfaces)
			{
				if (networkInterface.OperationalStatus == OperationalStatus.Up && networkInterface.NetworkInterfaceType != NetworkInterfaceType.Loopback)
				{
					IPInterfaceProperties iPProperties = networkInterface.GetIPProperties();
					foreach (UnicastIPAddressInformation unicastAddress in iPProperties.UnicastAddresses)
					{
						if (unicastAddress.Address.AddressFamily == AddressFamily.InterNetwork && !unicastAddress.Address.ToString().StartsWith("169.254."))
						{
							list.Add((iPProperties.GatewayAddresses.Count > 0, unicastAddress.Address.ToString()));
						}
					}
				}
			}
			string text4 = Arg("host", null);
			if (text4 != null)
			{
				return new string[1] { text4 };
			}
			return list.OrderByDescending(((bool gw, string ip) x) => x.gw).Select(((bool gw, string ip) x) => x.ip).DefaultIfEmpty("127.0.0.1")
				.ToArray();
		}
		bool AdminBlocked(HttpContext c, bool fail)
		{
			string key2 = c.Connection.RemoteIpAddress?.ToString() ?? "?";
			lock (adminFails)
			{
				var (num, num2) = adminFails.GetValueOrDefault(key2);
				if (Store.Now - num > 600000)
				{
					long now = Store.Now;
					num2 = 0;
					num = now;
				}
				if (fail)
				{
					adminFails[key2] = (num, ++num2);
				}
				return num2 > 20;
			}
		}
		bool AdminPath(HttpContext c)
		{
			if (!Local(c))
			{
				if (remoteAdmin)
				{
					return c.Request.IsHttps;
				}
				return false;
			}
			return true;
		}
		string Arg(string n, string def)
		{
			int num = Array.IndexOf(args, "--" + n);
			if (num < 0 || num + 1 >= args.Length)
			{
				return def;
			}
			return args[num + 1];
		}
		Member BoardOf(HttpContext c)
		{
			lock (members.Gate)
			{
				(string, long) value;
				Member value2;
				return (boardSessions.TryGetValue(c.Request.Headers["X-Sokol-Zarzad"].ToString(), out value) && value.Item2 > Store.Now && members.All.TryGetValue(value.Item1, out value2) && value2.Board && value2.Status == "zatwierdzony") ? value2 : null;
			}
		}
		string CheckCode()
		{
			ulong num = 0uL;
			for (int i = 0; i < 7; i++)
			{
				num = (num << 8) | Convert.ToByte(fingerprint.Substring(i * 2, 2), 16);
			}
			num >>= 6;
			char[] array = new char[10];
			for (int num2 = 9; num2 >= 0; num2--)
			{
				array[num2] = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"[(int)(num & 0x1F)];
				num >>= 5;
			}
			string text4 = new string(array);
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(2, 3);
			defaultInterpolatedStringHandler.AppendFormatted(text4.Substring(0, 4));
			defaultInterpolatedStringHandler.AppendLiteral("-");
			defaultInterpolatedStringHandler.AppendFormatted(text4.Substring(4, 3));
			defaultInterpolatedStringHandler.AppendLiteral("-");
			string text5 = text4;
			defaultInterpolatedStringHandler.AppendFormatted(text5.Substring(7, text5.Length - 7));
			return defaultInterpolatedStringHandler.ToStringAndClear();
		}
		static IResult Err(int code, string error)
		{
			return Results.Json(new { error }, (JsonSerializerOptions?)null, (string?)null, (int?)code);
		}
		Formation FormationOf(string id)
		{
			return store.Formations.FirstOrDefault((Formation f) => f.Id == id);
		}
		object GroupLinks(GroupCode g)
		{
			if (g == null)
			{
				return null;
			}
			string value = Addresses()[0];
			string text4 = $"u={Uri.EscapeDataString($"https://{value}:{tlsPort}")}&f={fingerprint}&g={g.Token}";
			return new
			{
				Id = g.Id,
				Created = g.Created,
				link = "sokol://grupa?" + text4,
				url = $"http://{value}:{httpPort}/g#{text4}"
			};
		}
		bool KeyOk(HttpContext c)
		{
			return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(c.Request.Headers["X-Sokol-Admin"].ToString()), Encoding.UTF8.GetBytes(adminKey));
		}
		static bool Local(HttpContext c)
		{
			IPAddress remoteIpAddress = c.Connection.RemoteIpAddress;
			bool flag = remoteIpAddress != null && IPAddress.IsLoopback(remoteIpAddress);
			bool flag2 = flag;
			if (flag2)
			{
				string host = c.Request.Host.Host;
				bool flag3 = ((host == "127.0.0.1" || host == "localhost") ? true : false);
				flag2 = flag3;
			}
			return flag2;
		}
		bool Locked(string number, bool fail)
		{
			string key2 = (number ?? "").ToUpperInvariant();
			lock (loginFails)
			{
				var (num, num2) = loginFails.GetValueOrDefault(key2);
				if (Store.Now - num > 900000)
				{
					long now = Store.Now;
					num2 = 0;
					num = now;
				}
				if (fail)
				{
					loginFails[key2] = (num, ++num2);
				}
				return num2 >= 10;
			}
		}
		bool MayVerify(HttpContext c, out string who)
		{
			Member member = BoardOf(c);
			bool hasBoard;
			lock (members.Gate)
			{
				hasBoard = members.HasBoard;
			}
			who = ((member != null) ? $"{member.Number} {member.First} {member.Last}" : "centrum");
			if (member == null)
			{
				return !hasBoard;
			}
			return true;
		}
		(Member, IResult) MemberAuth(HttpContext c)
		{
			string text4 = c.Request.Headers.Authorization.ToString();
			lock (members.Gate)
			{
				object obj;
				if (!text4.StartsWith("Bearer "))
				{
					obj = null;
				}
				else
				{
					Members members2 = members;
					string text5 = text4;
					obj = members2.ByToken(text5.Substring(7, text5.Length - 7));
				}
				Member member = (Member)obj;
				if (member == null)
				{
					return (null, Err(401, "Zaloguj się ponownie."));
				}
				if (member.Status == "zablokowany")
				{
					return (null, Err(403, "Konto zablokowane. Skontaktuj się z dowódcą."));
				}
				member.LastSeen = Store.Now;
				return (member, null);
			}
		}
		static IResult NotBoard()
		{
			return Err(401, "Konta weryfikuje członek zarządu. Zaloguj się w zakładce Członkowie.");
		}
		static string PinOf(string f)
		{
			try
			{
				using X509Certificate2 x509Certificate2 = X509CertificateLoader.LoadPkcs12FromFile(f, null);
				return Convert.ToHexString(SHA256.HashData(x509Certificate2.RawData)).ToLowerInvariant();
			}
			catch (Exception)
			{
				return "";
			}
		}
		object Profile(Member m)
		{
			return new
			{
				leader = (m.Role == "dowodca"),
				Board = m.Board,
				WantsLeader = m.WantsLeader,
				Number = m.Number,
				Rank = m.Rank,
				First = m.First,
				Last = m.Last,
				Status = m.Status,
				formation = FormationOf(m.Formation),
				rankList = Members.ListFor(m.Formation)
			};
		}
		static string Raw(JsonElement b, string name)
		{
			if (!b.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
			{
				return null;
			}
			return value.GetString();
		}
		void Ready(Member m)
		{
			if (!store.Closed && !store.Parts.Values.Any((Participant p) => p.MemberId == m.Id))
			{
				Participant participant = new Participant
				{
					Id = Store.Same(store.Op.Id, m.Id),
					MemberId = m.Id,
					Call = m.Number,
					First = m.First,
					Last = m.Last,
					Rank = m.Rank,
					Formation = m.Formation,
					Role = "uczestnik",
					InviteId = "",
					Status = "gotowość",
					Created = Store.Now
				};
				store.Parts[participant.Id] = participant;
				store.Write("part", participant);
			}
		}
		static bool SameNetwork(HttpContext c)
		{
			IPAddress iPAddress = c.Connection.RemoteIpAddress;
			if (iPAddress == null)
			{
				return false;
			}
			if (IPAddress.IsLoopback(iPAddress))
			{
				return true;
			}
			if (iPAddress.IsIPv4MappedToIPv6)
			{
				iPAddress = iPAddress.MapToIPv4();
			}
			if (iPAddress.AddressFamily != AddressFamily.InterNetwork)
			{
				return false;
			}
			byte[] r = iPAddress.GetAddressBytes();
			if (r[0] != 10 && (r[0] != 192 || r[1] != 168))
			{
				if (r[0] == 172)
				{
					byte b = r[1];
					if (b >= 16 && b <= 31)
					{
						goto IL_00b3;
					}
				}
				if (r[0] != 169 || r[1] != 254)
				{
					return false;
				}
			}
			goto IL_00b3;
			IL_00b3:
			foreach (NetworkInterface item8 in from n in NetworkInterface.GetAllNetworkInterfaces()
				where n.OperationalStatus == OperationalStatus.Up
				select n)
			{
				foreach (UnicastIPAddressInformation item9 in item8.GetIPProperties().UnicastAddresses.Where((UnicastIPAddressInformation a) => a.Address.AddressFamily == AddressFamily.InterNetwork))
				{
					byte[] l = item9.Address.GetAddressBytes();
					byte[] m = item9.IPv4Mask.GetAddressBytes();
					if (m.Any((byte x) => x != 0) && Enumerable.Range(0, 4).All((int i) => (l[i] & m[i]) == (r[i] & m[i])))
					{
						return true;
					}
				}
			}
			return false;
		}
		object Servers()
		{
			return new
			{
				glowny = backup?.Url,
				zapas = ((backup != null) ? Urls() : (peer?.Urls ?? Array.Empty<string>()))
			};
		}
		bool TooMany(HttpContext c)
		{
			string key2 = c.Connection.RemoteIpAddress?.ToString() ?? "?";
			lock (tries)
			{
				long num;
				int num2;
				(num, num2) = tries.GetValueOrDefault(key2);
				if (Store.Now - num > 60000)
				{
					long now = Store.Now;
					num2 = 0;
					num = now;
				}
				tries[key2] = (num, ++num2);
				return num2 > 120;
			}
		}
		bool TooManyAuth(HttpContext c)
		{
			string key2 = c.Connection.RemoteIpAddress?.ToString() ?? "?";
			lock (authTries)
			{
				long num;
				int num2;
				(num, num2) = authTries.GetValueOrDefault(key2);
				if (Store.Now - num > 60000)
				{
					long now = Store.Now;
					num2 = 0;
					num = now;
				}
				authTries[key2] = (num, ++num2);
				return num2 > 30;
			}
		}
		string[] Urls()
		{
			return (from x in Addresses()
				where x != "127.0.0.1" || Arg("host", null) != null
				select $"https://{x}:{tlsPort}").ToArray();
		}
	}
}
