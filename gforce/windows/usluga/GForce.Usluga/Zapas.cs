using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace GForce.Usluga;

public sealed class Zapas(Rdzen r, Siec siec, Zapisy zap, Konta konta, string dane)
{
	private readonly Baza b = r.B;

	private static readonly JsonSerializerOptions J = new JsonSerializerOptions(JsonSerializerDefaults.Web);

	private static readonly string Start = Rdzen.Id();

	private int praca;

	private long bledyOd;

	private long ostatniOk;

	private string wersja;

	private static readonly int Cisza = (int.TryParse(Environment.GetEnvironmentVariable("SOKOL_GF_CISZA_MS"), out var result) ? result : 30000);

	private bool sprawdzony;

	private static long T => Rdzen.Teraz;

	public string Opis { get; private set; } = "";

	private string Wer => Start + ":" + b.Jeden("SELECT total_changes() n").N("n");

	public object Stan(bool pelny)
	{
		UstSerwera u = siec.U;
		return new
		{
			rola = u.Rola,
			stan = u.Stan,
			epoka = u.Epoka,
			siec = (siec.Certyfikat != null),
			blad = siec.Blad,
			port = u.Port,
			odcisk = (pelny ? siec.Odcisk : null),
			adresy = (pelny ? siec.Adresy() : null),
			wlasne = (pelny ? u.Adresy : null),
			samoczynnie = u.Samoczynnie,
			wnioski = u.Wnioski,
			numer = Siec.Numer(siec.Odcisk),
			zapas = (u.ZapasAdresy.Count > 0),
			zapasBylo = u.ZapasBylo,
			polaczony = (u.GlownyToken != null),
			kopia = u.OstatniaKopia,
			glowny = (pelny ? u.GlownyAdresy : null),
			opis = Opis
		};
	}

	public object Kod(Kto k)
	{
		if (!k.Super)
		{
			throw new Blad(403, "Serwer zapasowy podłącza administrator główny.");
		}
		if (siec.U.Rola != "glowny" || siec.Certyfikat == null)
		{
			throw new Blad(409, "Kod wydaje serwer główny z włączoną siecią.");
		}
		string t = Rdzen.Token();
		siec.Zapisz((UstSerwera u) =>
		{
			u.ZapasSkrot = Rdzen.Skrot(t);
			u.ZapasWygasa = T + 3600000;
			u.ZapasAdresy = new List<string>();
			u.ZapasBylo = 0L;
		});
		r.Hist(k.Sztab, k, "kod serwera zapasowego", null, null, "wykonano");
		return new
		{
			kod = "ZAPAS1." + Siec.B64(JsonSerializer.SerializeToUtf8Bytes(new
			{
				a = siec.Adresy(),
				p = siec.Odcisk,
				t = t
			})),
			minut = 60
		};
	}

	public async Task<object> Polacz(JsonElement e)
	{
		if (siec.U.Rola != "zapasowy")
		{
			throw new Blad(409, "Ten komputer nie jest serwerem zapasowym. Uruchom instalator i wybierz „Serwer zapasowy”.");
		}
		string text = string.Concat((e.Tajne("kod") ?? "").Where((char c) => !char.IsWhiteSpace(c)));
		JsonElement jsonElement;
		try
		{
			if (!text.StartsWith("ZAPAS1."))
			{
				throw new FormatException();
			}
			string text2 = text;
			jsonElement = JsonSerializer.Deserialize<JsonElement>(Siec.Z64(text2.Substring(7, text2.Length - 7)));
		}
		catch (Exception ex) when (((ex is FormatException || ex is JsonException) ? 1 : 0) != 0)
		{
			throw new Blad(400, "To nie jest kod serwera zapasowego. Skopiuj go w całości.");
		}
		konta.ZuzyjZgode(e.Tajne("zgoda") ?? "");
		List<string> adr = (from x in jsonElement.GetProperty("a").EnumerateArray().Select((JsonElement x) =>
			{
				JsonElement jsonElement2 = x;
				return jsonElement2.GetString();
			})
			where x.StartsWith("https://")
			select x).ToList();
		string od = jsonElement.GetProperty("p").GetString();
		string tok = jsonElement.GetProperty("t").GetString();
		foreach (string a in adr)
		{
			try
			{
				using HttpClient h = Klient(od, tok);
				Siec siec2 = siec;
				siec2.Przejmij(await h.GetByteArrayAsync(a + "/r/tls"));
				siec.Zapisz((UstSerwera u) =>
				{
					List<string> list = new List<string>();
					list.Add(a);
					list.AddRange(adr.Where((string x) => x != a));
					u.GlownyAdresy = list;
					u.GlownyOdcisk = od;
					u.GlownyToken = tok;
					u.Stan = "czeka";
				});
				wersja = null;
				await Kopiuj(a);
				Log.Pisz("Połączono z serwerem głównym");
				return new
				{
					ok = true,
					restart = true
				};
			}
			catch (Exception ex2) when (((ex2 is HttpRequestException || ex2 is TaskCanceledException) ? 1 : 0) != 0)
			{
				Opis = ex2.Message;
			}
		}
		throw new Blad(502, "Nie mogę połączyć się z serwerem głównym. Sprawdź, czy oba komputery są w tej samej sieci i czy kod ma mniej niż godzinę.");
	}

	private HttpClient Klient(string odcisk, string token, int sek = 30)
	{
		HttpClient httpClient = Siec.Klient(odcisk, sek);
		httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Zapas", token);
		httpClient.DefaultRequestHeaders.Add("X-Zapas-Port", siec.U.Port.ToString());
		return httpClient;
	}

	public object Ustaw(JsonElement e)
	{
		siec.Zapisz((UstSerwera u) =>
		{
			if (e.Jest("samoczynnie"))
			{
				u.Samoczynnie = e.Tak("samoczynnie");
			}
			if (e.Jest("wnioski"))
			{
				u.Wnioski = e.Tak("wnioski");
			}
			if (e.TryGetProperty("adresy", out var value) && value.ValueKind == JsonValueKind.Array)
			{
				u.Adresy = value.EnumerateArray().Select((JsonElement x) =>
				{
					JsonElement jsonElement = x;
					return (jsonElement.GetString() ?? "").Trim().Replace("https://", "").TrimEnd('/');
				}).Where((string x) =>
				{
					int length = x.Length;
					return length > 2 && length < 120 && x.All((char c) =>
					{
						bool flag = char.IsAsciiLetterOrDigit(c);
						if (!flag)
						{
							flag = ((c == '-' || c == '.' || c == ':') ? true : false);
						}
						return flag;
					});
				})
					.Take(5)
					.ToList();
			}
		});
		r.ZmianaWszystkich();
		return new
		{
			ok = true
		};
	}

	private bool Ufaj(HttpRequest q)
	{
		string text = q.Headers.Authorization.ToString();
		UstSerwera u = siec.U;
		if (u.ZapasSkrot != null && text.StartsWith("Zapas "))
		{
			Encoding aSCII = Encoding.ASCII;
			string text2 = text;
			if (CryptographicOperations.FixedTimeEquals(aSCII.GetBytes(Rdzen.Skrot(text2.Substring(6, text2.Length - 6))), Encoding.ASCII.GetBytes(u.ZapasSkrot)))
			{
				if (u.ZapasAdresy.Count <= 0)
				{
					return u.ZapasWygasa > T;
				}
				return true;
			}
		}
		return false;
	}

	public async Task<(int, object)> Obsluz(HttpRequest q, string[] p, string ip)
	{
		r.Hamuj("zapas:" + ip, 300, 60);
		if (!Ufaj(q))
		{
			return (401, new
			{
				blad = "Brak dostępu."
			});
		}
		int.TryParse(q.Headers["X-Zapas-Port"], out var result);
		string adr = $"https://{ip}:{((result > 0 && result < 65536) ? result : 5191)}";
		if (!siec.U.ZapasAdresy.Contains(adr) || T - siec.U.ZapasBylo > 60000)
		{
			bool flag = !siec.U.ZapasAdresy.Contains(adr);
			siec.Zapisz((UstSerwera u) =>
			{
				int num = 1;
				List<string> list = new List<string>(num);
				CollectionsMarshal.SetCount(list, num);
				Span<string> span = CollectionsMarshal.AsSpan(list);
				int index = 0;
				span[index] = adr;
				u.ZapasAdresy = list;
				u.ZapasBylo = T;
			});
			if (flag)
			{
				r.ZmianaWszystkich();
				Log.Pisz("Serwer zapasowy: " + adr);
			}
		}
		else
		{
			siec.U.ZapasBylo = T;
		}
		switch ((p.Length > 1) ? p[1] : "")
		{
		case "stan":
			return (200, new
			{
				epoka = siec.U.Epoka,
				stan = siec.U.Stan,
				wersja = Wer
			});
		case "tls":
			return (200, siec.Pfx);
		case "baza":
		{
			string f = Path.Combine(dane, "kopie", "wysylka-" + Rdzen.Id() + ".tmp");
			try
			{
				b.Kopia(f);
				using MemoryStream m = new MemoryStream();
				using (GZipStream g = new GZipStream(m, CompressionLevel.Fastest, leaveOpen: true))
				{
					using FileStream s = File.OpenRead(f);
					await s.CopyToAsync(g);
				}
				return (200, m.ToArray());
			}
			finally
			{
				File.Delete(f);
			}
		}
		case "plik":
		{
			string text2 = ((p.Length > 2) ? p[2] : "");
			if (b.Jeden("SELECT 1 x FROM pliki WHERE id=?", text2) == null)
			{
				return (404, new
				{
					blad = "brak"
				});
			}
			return (200, await File.ReadAllBytesAsync(Path.Combine(dane, "pliki", text2)));
		}
		case "przejecie":
		{
			long.TryParse(q.Query["epoka"], out var result2);
			if (result2 > siec.U.Epoka && siec.Czynny)
			{
				zap.Zapisz("przed-wczytaniem");
				siec.Zapisz((UstSerwera u) =>
				{
					u.Stan = "ustapil";
				});
				Log.Pisz($"Serwer zapasowy przejął prowadzenie (epoka {result2}). Ten serwer ustępuje.");
				r.ZmianaWszystkich();
			}
			return (200, new
			{
				epoka = siec.U.Epoka,
				stan = siec.U.Stan
			});
		}
		case "zwrot":
		{
			long.TryParse(q.Query["epoka"], out var ep);
			if (ep <= siec.U.Epoka)
			{
				return (409, new
				{
					blad = "Starsza epoka."
				});
			}
			using MemoryStream m = new MemoryStream();
			using (GZipStream g = new GZipStream(q.Body, CompressionMode.Decompress))
			{
				await g.CopyToAsync(m);
			}
			await PobierzPlikiZ(m.ToArray(), null, null);
			Wstaw(m.ToArray());
			siec.Zapisz((UstSerwera u) =>
			{
				u.Epoka = ep + 1;
				u.Stan = "czynny";
			});
			Log.Pisz($"Serwer główny znowu prowadzi (epoka {ep + 1})");
			r.ZmianaWszystkich();
			return (200, new
			{
				epoka = siec.U.Epoka
			});
		}
		case "wgraj":
		{
			string text = ((p.Length > 2) ? p[2] : "");
			int length = text.Length;
			if (((length < 8 || length > 40) ? 1 : 0) != 0 || !text.All(char.IsAsciiLetterOrDigit))
			{
				return (400, new
				{
					blad = "zły numer"
				});
			}
			string f = Path.Combine(dane, "pliki", text);
			if (q.Method == "HEAD" || q.Query["jest"] == "1")
			{
				return (200, new
				{
					jest = File.Exists(f)
				});
			}
			Directory.CreateDirectory(Path.Combine(dane, "pliki"));
			using MemoryStream m = new MemoryStream();
			await q.Body.CopyToAsync(m);
			await File.WriteAllBytesAsync(f, m.ToArray());
			return (200, new
			{
				ok = true
			});
		}
		default:
			return (404, new
			{
				blad = "Nieznana czynność."
			});
		}
	}

	private void Wstaw(byte[] baza)
	{
		string text = Path.Combine(dane, "baza", "zdalna.db");
		string[] array = new string[3] { "", "-wal", "-shm" };
		foreach (string text2 in array)
		{
			File.Delete(text + text2);
		}
		File.WriteAllBytes(text, baza);
		try
		{
			if (!Zapisy.Dobra(text))
			{
				throw new Blad(502, "Otrzymana kopia bazy jest uszkodzona.");
			}
			using (Baza baza2 = new Baza(text))
			{
				Schemat.Aktualizuj(baza2, Path.Combine(dane, "kopie"));
			}
			b.Zastap(text);
		}
		finally
		{
			array = new string[3] { "", "-wal", "-shm" };
			foreach (string text3 in array)
			{
				try
				{
					File.Delete(text + text3);
				}
				catch (IOException)
				{
				}
			}
		}
		r.ZmianaWszystkich();
	}

	private async Task Kopiuj(string adres)
	{
		UstSerwera u = siec.U;
		using HttpClient h = Klient(u.GlownyOdcisk, u.GlownyToken);
		JsonElement s = JsonSerializer.Deserialize<JsonElement>(await h.GetByteArrayAsync(adres + "/r/stan"));
		if (s.GetProperty("stan").GetString() != "czynny")
		{
			Opis = "Serwer główny nie prowadzi.";
			return;
		}
		string w = s.GetProperty("wersja").GetString();
		if (w != wersja)
		{
			using MemoryStream m = new MemoryStream();
			using (GZipStream g = new GZipStream(await h.GetStreamAsync(adres + "/r/baza"), CompressionMode.Decompress))
			{
				await g.CopyToAsync(m);
			}
			Wstaw(m.ToArray());
			wersja = w;
			await PobierzPlikiZ(null, h, adres);
		}
		siec.Zapisz((UstSerwera x) =>
		{
			x.OstatniaKopia = T;
			x.Epoka = s.GetProperty("epoka").GetInt64();
			x.Stan = "czeka";
		});
		Opis = "Kopia aktualna.";
	}

	private async Task PobierzPlikiZ(byte[] _, HttpClient h, string adres)
	{
		if (h == null)
		{
			return;
		}
		Directory.CreateDirectory(Path.Combine(dane, "pliki"));
		foreach (Wiersz item in b.Q("SELECT id FROM pliki ORDER BY czas DESC"))
		{
			string text = Path.Combine(dane, "pliki", item.S("id"));
			if (!File.Exists(text))
			{
				try
				{
					string text2 = text;
					string path = text2;
					await File.WriteAllBytesAsync(path, await h.GetByteArrayAsync(adres + "/r/plik/" + item.S("id")));
				}
				catch (HttpRequestException)
				{
				}
			}
		}
	}

	private static bool MojaSiecDziala()
	{
		try
		{
			List<IPAddress> list = (from g in (from n in NetworkInterface.GetAllNetworkInterfaces()
					where n.OperationalStatus == OperationalStatus.Up
					select n).SelectMany((NetworkInterface n) => n.GetIPProperties().GatewayAddresses)
				select g.Address into a
				where a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any)
				select a).ToList();
			if (list.Count == 0)
			{
				return NetworkInterface.GetIsNetworkAvailable();
			}
			using Ping ping = new Ping();
			foreach (IPAddress item in list)
			{
				if (ping.Send(item, 1500).Status == IPStatus.Success)
				{
					return true;
				}
			}
			return false;
		}
		catch (Exception ex) when (((ex is PingException || ex is NetworkInformationException || ex is PlatformNotSupportedException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			return NetworkInterface.GetIsNetworkAvailable();
		}
	}

	public void Tyknij()
	{
		if (siec.Certyfikat == null || Interlocked.Exchange(ref praca, 1) == 1)
		{
			return;
		}
		Task.Run(async () =>
		{
			try
			{
				await Krok();
			}
			catch (Exception ex)
			{
				Log.Pisz("BŁĄD serwera zapasowego: " + ex.Message);
			}
			finally
			{
				await Task.Delay(1500);
				praca = 0;
			}
		});
	}

	private async Task Krok()
	{
		UstSerwera u = siec.U;
		if (u.Rola == "glowny")
		{
			if (u.Stan == "czynny" && !sprawdzony)
			{
				await PoStarcie();
			}
		}
		else
		{
			if (u.GlownyToken == null)
			{
				return;
			}
			if (u.Stan == "czynny")
			{
				foreach (string item in u.GlownyAdresy)
				{
					try
					{
						using HttpClient h = Klient(u.GlownyOdcisk, u.GlownyToken, 6);
						using HttpResponseMessage httpResponseMessage = await h.PostAsync($"{item}/r/przejecie?epoka={u.Epoka}", null);
						if (httpResponseMessage.IsSuccessStatusCode)
						{
							Opis = "Serwer główny odpowiada i czeka. Możesz oddać mu prowadzenie.";
							return;
						}
					}
					catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException) ? 1 : 0) != 0)
					{
					}
				}
				Opis = "Serwer główny nie odpowiada. Prowadzi ten serwer.";
				return;
			}
			foreach (string item2 in u.GlownyAdresy)
			{
				try
				{
					await Kopiuj(item2);
					bledyOd = 0L;
					ostatniOk = T;
					return;
				}
				catch (Exception ex2) when (((ex2 is HttpRequestException || ex2 is TaskCanceledException || ex2 is IOException || ex2 is InvalidDataException) ? 1 : 0) != 0)
				{
					Opis = "Brak łączności z serwerem głównym.";
				}
			}
			if (bledyOd == 0L)
			{
				bledyOd = T;
			}
			if (u.Samoczynnie && u.OstatniaKopia > 0 && T - bledyOd > Cisza)
			{
				if (MojaSiecDziala())
				{
					Przejmij("samoczynnie, serwer główny nie odpowiada");
				}
				else
				{
					Opis = "Ten komputer nie ma sieci, więc nie przejmuje prowadzenia.";
				}
			}
		}
	}

	private void Przejmij(string powod)
	{
		if (siec.U.OstatniaKopia == 0L)
		{
			throw new Blad(409, "Ten serwer nie ma jeszcze kopii danych.");
		}
		b.W("UPDATE sqlite_sequence SET seq=seq+10000 WHERE name='zdarzenia'");
		siec.Zapisz((UstSerwera u) =>
		{
			u.Epoka++;
			u.Stan = "czynny";
		});
		bledyOd = 0L;
		Opis = "Prowadzi serwer zapasowy.";
		Log.Pisz($"Przejęcie prowadzenia (epoka {siec.U.Epoka}): {powod}");
		r.ZmianaWszystkich();
	}

	public object PrzejmijReka(JsonElement e)
	{
		if (siec.U.Rola != "zapasowy" || siec.Czynny)
		{
			throw new Blad(409, "Ten serwer już prowadzi.");
		}
		konta.ZuzyjZgode(e.Tajne("zgoda") ?? "");
		Przejmij("polecenie z programu");
		return new
		{
			ok = true
		};
	}

	public async Task<object> Oddaj(Kto k)
	{
		if (!k.Super)
		{
			throw new Blad(403, "Prowadzenie oddaje administrator główny.");
		}
		UstSerwera u = siec.U;
		if (u.Rola != "zapasowy" || !siec.Czynny)
		{
			throw new Blad(409, "Ten serwer nie prowadzi.");
		}
		foreach (string a in u.GlownyAdresy)
		{
			try
			{
				using HttpClient h = Klient(u.GlownyOdcisk, u.GlownyToken, 120);
				foreach (Wiersz x in b.Q("SELECT id FROM pliki"))
				{
					string f = Path.Combine(dane, "pliki", x.S("id"));
					bool flag = File.Exists(f);
					if (flag)
					{
						flag = (await h.GetStringAsync(a + "/r/wgraj/" + x.S("id") + "?jest=1")).Contains("false");
					}
					if (flag)
					{
						HttpClient httpClient = h;
						string text = a + "/r/wgraj/" + x.S("id");
						HttpClient httpClient2 = httpClient;
						string requestUri = text;
						using HttpResponseMessage httpResponseMessage = await httpClient2.PostAsync(requestUri, new ByteArrayContent(await File.ReadAllBytesAsync(f)));
						httpResponseMessage.EnsureSuccessStatusCode();
					}
				}
				siec.Zapisz((UstSerwera ustSerwera) =>
				{
					ustSerwera.Stan = "czeka";
				});
				try
				{
					string f = Path.Combine(dane, "kopie", "wysylka-" + Rdzen.Id() + ".tmp");
					byte[] content;
					try
					{
						b.Kopia(f);
						using MemoryStream m = new MemoryStream();
						using (GZipStream g = new GZipStream(m, CompressionLevel.Fastest, leaveOpen: true))
						{
							GZipStream gZipStream = g;
							await gZipStream.WriteAsync(await File.ReadAllBytesAsync(f));
						}
						content = m.ToArray();
					}
					finally
					{
						File.Delete(f);
					}
					using HttpResponseMessage httpResponseMessage2 = await h.PostAsync($"{a}/r/zwrot?epoka={u.Epoka}", new ByteArrayContent(content));
					httpResponseMessage2.EnsureSuccessStatusCode();
					wersja = null;
					Opis = "Prowadzi znowu serwer główny.";
					r.ZmianaWszystkich();
					return new
					{
						ok = true
					};
				}
				catch
				{
					siec.Zapisz((UstSerwera ustSerwera) =>
					{
						ustSerwera.Stan = "czynny";
					});
					throw;
				}
			}
			catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException) ? 1 : 0) != 0)
			{
				Opis = ex.Message;
			}
		}
		throw new Blad(502, "Serwer główny nie odpowiada. Włącz go i spróbuj ponownie.");
	}

	private async Task PoStarcie()
	{
		foreach (string item in siec.U.ZapasAdresy)
		{
			try
			{
				using HttpClient h = Siec.Klient(siec.Odcisk, 5);
				h.DefaultRequestHeaders.Add("X-Sokol-GForce", "1");
				JsonElement jsonElement = JsonSerializer.Deserialize<JsonElement>(await h.GetByteArrayAsync(item + "/api/stan"));
				if (jsonElement.GetProperty("prowadzi").GetBoolean() && jsonElement.GetProperty("epoka").GetInt64() > siec.U.Epoka)
				{
					zap.Zapisz("przed-wczytaniem");
					siec.Zapisz((UstSerwera u) =>
					{
						u.Stan = "ustapil";
					});
					Log.Pisz("Po starcie: prowadzi serwer zapasowy, ten czeka.");
					r.ZmianaWszystkich();
				}
			}
			catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException || ex is KeyNotFoundException) ? 1 : 0) != 0)
			{
			}
		}
		sprawdzony = true;
	}
}
