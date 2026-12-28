using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace GForce.Usluga;

public sealed class Zrodla(Rdzen r, Siec siec) : IDisposable
{
	private sealed class Zr
	{
		public byte[] Klatka;

		public int Nr;

		public long Czas;

		public long Oglada;

		public long Start;

		public long Prosba;

		public string Blad;

		public Process P;

		public bool Zywe;
	}

	public const int PierwszyPort = 1935;

	public const int Portow = 8;

	private readonly Baza b = r.B;

	private readonly ConcurrentDictionary<string, Zr> z = new ConcurrentDictionary<string, Zr>();

	private volatile bool koniec;

	public static readonly string[] Rodzaje = new string[7] { "dron", "gopro", "termowizja", "noktowizor", "kamera", "bluetooth", "inne" };

	public static string Program
	{
		get
		{
			string text = Path.Combine(AppContext.BaseDirectory, "SokolGForce.Obraz.exe");
			if (text == null || !File.Exists(text))
			{
				if (!OperatingSystem.IsWindows())
				{
					return "ffmpeg";
				}
				return null;
			}
			return text;
		}
	}

	private static long T => Rdzen.Teraz;

	private Zr Zro(string id)
	{
		return z.GetOrAdd(id, (string _) => new Zr());
	}

	private Wiersz Moje(Kto k, string id)
	{
		return b.Jeden("SELECT * FROM zrodla WHERE id=? AND sztab=?", id, k.Sztab);
	}

	private static void Dow(Kto k)
	{
		if (!k.Dowodzi)
		{
			throw new Blad(403, "Źródłami obrazu zarządza administrator lub sztabowiec.");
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

	public object Dodaj(Kto k, JsonElement e)
	{
		Dow(k);
		string n = e.T("nazwa", 40, wymagane: true, "nazwa źródła");
		string ro = e.Z("rodzaj", "rodzaj urządzenia", Rodzaje);
		string sp = e.Z("sposob", "sposób połączenia", "rtmp", "adres", "usb");
		string a = e.T("adres", 300);
		int port = 0;
		return b.Tx(() =>
		{
			if (b.Jeden("SELECT count(*) n FROM zrodla WHERE sztab=?", k.Sztab).N("n") >= 24)
			{
				throw new Blad(409, "Osiągnięto limit 24 źródeł obrazu.");
			}
			if (sp == "adres")
			{
				a = Adres(a);
			}
			else
			{
				if (sp == "usb" && a == "")
				{
					throw new Blad(400, "Wybierz urządzenie wideo udostępnione przez Windows.");
				}
				if (sp == "rtmp")
				{
					a = "";
					HashSet<long> zaj = (from x in b.Q("SELECT port FROM zrodla WHERE port>0")
						select x.N("port")).ToHashSet();
					port = Enumerable.Range(1935, 8).FirstOrDefault((int x) => !zaj.Contains(x));
					if (port == 0)
					{
						throw new Blad(409, $"Naraz może nadawać do sztabu {8} urządzeń. Usuń nieużywane źródło.");
					}
				}
			}
			string text = Rdzen.Id();
			string text2 = Rdzen.Id().Substring(0, 8);
			b.W("INSERT INTO zrodla(id,sztab,nazwa,rodzaj,sposob,adres,port,klucz,czas,autor) VALUES(?,?,?,?,?,?,?,?,?,?)", text, k.Sztab, n, ro, sp, a, port, text2, T, k.Nazwa);
			r.Hist(k.Sztab, k, "nowe źródło obrazu", null, n, "wykonano", ro + ", " + sp);
			return Ok(k, new
			{
				id = text,
				adresy = Rtmp(port, text2)
			});
		});
	}

	private static string Adres(string a)
	{
		bool flag = !Uri.TryCreate(a, UriKind.Absolute, out Uri result);
		if (!flag)
		{
			bool flag2;
			switch (result.Scheme)
			{
			case "http":
			case "rtsp":
			case "rtmp":
			case "srtp":
			case "rtmps":
			case "rtsps":
			case "https":
			case "udp":
				flag2 = true;
				break;
			default:
				flag2 = false;
				break;
			}
			flag = !flag2;
		}
		if (flag || (result.Host == "" && result.Scheme != "udp"))
		{
			throw new Blad(400, "Podaj adres obrazu z instrukcji kamery, na przykład rtsp://192.168.1.50:554/stream1.");
		}
		return a;
	}

	private List<string> Rtmp(long port, string klucz)
	{
		if (port != 0L)
		{
			return (from h in (from a in siec.Adresy()
					select new Uri(a).Host).Distinct()
				select $"rtmp://{h}:{port}/sokol/{klucz}").ToList();
		}
		return null;
	}

	public object Usun(Kto k, string id)
	{
		Dow(k);
		Wiersz wiersz = Moje(k, id) ?? throw new Blad(404, "Nie ma takiego źródła.");
		b.W("DELETE FROM zrodla WHERE id=?", id);
		if (z.TryRemove(id, out var value))
		{
			Zabij(value);
		}
		r.Hist(k.Sztab, k, "usunięcie źródła obrazu", null, wiersz.S("nazwa"), "wykonano");
		return Ok(k);
	}

	public object Klatka(Kto k, string id, JsonElement e)
	{
		Dow(k);
		if (Moje(k, id)?.S("sposob") != "usb")
		{
			throw new Blad(404, "Nie ma takiego źródła.");
		}
		Zr zr = Zro(id);
		string text = e.Tajne("foto");
		if (text != null)
		{
			byte[] array;
			try
			{
				array = Convert.FromBase64String(text);
			}
			catch (FormatException)
			{
				throw new Blad(400, "Błędna klatka.");
			}
			if (array.Length < 100 || array[0] != byte.MaxValue || array[1] != 216)
			{
				throw new Blad(415, "Błędna klatka.");
			}
			Przyjmij(k.Sztab, zr, array);
		}
		else
		{
			string text2 = e.T("blad", 200);
			if (text2 != null && text2 != "")
			{
				zr.Blad = text2;
			}
		}
		return new
		{
			oglada = (T - zr.Oglada < 6000)
		};
	}

	private void Przyjmij(string sztab, Zr x, byte[] j)
	{
		x.Klatka = j;
		x.Czas = T;
		x.Blad = null;
		x.Nr++;
		if (!x.Zywe)
		{
			x.Zywe = true;
			r.Zmiana(sztab);
		}
	}

	public object DajKlatke(Kto k, string id, int od)
	{
		Wiersz wiersz = Moje(k, id);
		if (wiersz == null)
		{
			return null;
		}
		Dow(k);
		Zr zr = Zro(id);
		zr.Oglada = T;
		bool flag = T - zr.Czas < 8000;
		if (zr.Klatka == null || zr.Nr == od || !flag)
		{
			return new
			{
				nr = zr.Nr,
				wlaczona = flag,
				blad = Stan(wiersz, zr)
			};
		}
		return new
		{
			nr = zr.Nr,
			wlaczona = true,
			obrot = 0,
			czas = zr.Czas,
			foto = Convert.ToBase64String(zr.Klatka)
		};
	}

	private static string Stan(Wiersz w, Zr x)
	{
		if (T - x.Czas < 8000)
		{
			return "";
		}
		if (x.Blad != null)
		{
			return x.Blad;
		}
		string text = w.S("sposob");
		if (!(text == "rtmp"))
		{
			if (text == "usb")
			{
				return "Urządzenie nadaje, gdy działa program na komputerze, do którego jest podłączone.";
			}
			return (T - x.Oglada < 15000) ? "Łączę się z kamerą…" : "";
		}
		return "Czekam, aż urządzenie zacznie nadawać.";
	}

	public object DlaSztabu(Kto k)
	{
		if (!k.Dowodzi)
		{
			return new
			{
				zrodla = Array.Empty<object>()
			};
		}
		return new
		{
			zrodla = b.Q("SELECT * FROM zrodla WHERE sztab=? ORDER BY czas", k.Sztab).Select((Wiersz w) =>
			{
				Zr zr = Zro(w.S("id"));
				return new
				{
					id = w.S("id"),
					nazwa = w.S("nazwa"),
					rodzaj = w.S("rodzaj"),
					sposob = w.S("sposob"),
					adres = ((w.S("sposob") == "adres") ? BezHasla(w.S("adres")) : w.S("adres")),
					nadawanie = Rtmp(w.N("port"), w.S("klucz")),
					zywe = (T - zr.Czas < 8000),
					opis = Stan(w, zr)
				};
			}).ToList()
		};
	}

	private static string BezHasla(string a)
	{
		if (!Uri.TryCreate(a, UriKind.Absolute, out Uri result) || !(result.UserInfo != ""))
		{
			return a;
		}
		return a.Replace(result.UserInfo + "@", "");
	}

	public void Tyknij()
	{
		if (koniec)
		{
			return;
		}
		foreach (Wiersz item in b.Q("SELECT * FROM zrodla"))
		{
			Zr zr = Zro(item.S("id"));
			if (zr.Zywe && T - zr.Czas > 8000)
			{
				zr.Zywe = false;
				r.Zmiana(item.S("sztab"));
			}
			if (!(item.S("sposob") == "usb"))
			{
				bool flag = siec.Czynny && (item.S("sposob") == "rtmp" || T - zr.Oglada < 15000);
				if (flag && zr.P == null && T - zr.Start > ((item.S("sposob") == "rtmp" && zr.Blad == null) ? 700 : 2500))
				{
					Uruchom(item, zr);
				}
				else if (!flag && zr.P != null)
				{
					Zabij(zr);
				}
				else if (item.S("sposob") == "adres" && zr.P != null && T - Math.Max(zr.Czas, zr.Start) > 20000)
				{
					zr.Blad = "Kamera nie przysyła obrazu. Sprawdź adres i sieć.";
					Zabij(zr);
				}
			}
		}
	}

	private void Uruchom(Wiersz w, Zr x)
	{
		x.Start = T;
		if (Program == null)
		{
			x.Blad = "Brakuje pliku SokolGForce.Obraz.exe. Uruchom ponownie instalator.";
			return;
		}
		string text = w.S("adres");
		string value = w.S("klucz");
		bool rtmp = w.S("sposob") == "rtmp";
		ProcessStartInfo i = new ProcessStartInfo(Program)
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			RedirectStandardInput = true
		};
		A("-hide_banner -loglevel warning -nostats -protocol_whitelist rtmp,rtmps,rtsp,rtp,srtp,udp,tcp,tls,http,https,hls,crypto -fflags nobuffer -flags low_delay -probesize 600000 -analyzeduration 1000000");
		if (rtmp)
		{
			A("-listen 1 -i");
			i.ArgumentList.Add($"rtmp://0.0.0.0:{w.N("port")}/sokol/{value}");
		}
		else
		{
			if (text.StartsWith("rtsp"))
			{
				A("-rtsp_transport tcp");
			}
			A("-i");
			i.ArgumentList.Add(text);
		}
		A("-an -sn -vf");
		i.ArgumentList.Add("fps=12,scale=w='min(1280,iw)':h=-2");
		A("-q:v 6 -f mjpeg pipe:1");
		Process p;
		try
		{
			p = Process.Start(i);
		}
		catch (Exception ex)
		{
			x.Blad = "Nie udało się uruchomić odbioru obrazu: " + ex.Message;
			Log.Pisz("BŁĄD obrazu: " + ex.Message);
			return;
		}
		x.P = p;
		string sztab = w.S("sztab");
		string nazwa = w.S("nazwa");
		Task.Run(async () =>
		{
			string text2;
			while ((text2 = await p.StandardError.ReadLineAsync()) != null)
			{
				if (rtmp && (text2.Contains("Unexpected stream") || text2.Contains("don't match up")))
				{
					Log.Pisz("Obraz " + nazwa + ": odrzucono nadawcę ze złym kluczem");
					x.Blad = "Ktoś próbował nadawać ze złym kluczem. Sprawdź adres w urządzeniu.";
					Zabij(x, p);
					break;
				}
				if (!rtmp && (text2.Contains("401") || text2.Contains("403")))
				{
					x.Blad = "Kamera odrzuciła hasło. Dopisz login i hasło do adresu.";
				}
				else if (!rtmp && (text2.Contains("refused") || text2.Contains("timed out") || text2.Contains("unreachable") || text2.Contains("Error opening input")))
				{
					Zr zr = x;
					if (zr.Blad == null)
					{
						zr.Blad = "Kamera nie odpowiada pod tym adresem.";
					}
				}
				if ((rtmp && text2.Contains("Address already in use")) || text2.Contains("10048"))
				{
					x.Blad = $"Port {w.N("port")} zajmuje inny program.";
				}
			}
		});
		Task.Run(async () =>
		{
			byte[] buf = new byte[65536];
			MemoryStream m = new MemoryStream();
			int ost = 0;
			try
			{
				Stream s = p.StandardOutput.BaseStream;
				int num;
				while ((num = await s.ReadAsync(buf)) > 0)
				{
					int num2 = 0;
					for (int j = 0; j < num; j++)
					{
						if (ost == 255 && buf[j] == 217)
						{
							m.Write(buf, num2, j + 1 - num2);
							num2 = j + 1;
							if (m.Length > 200 && z.TryGetValue(w.S("id"), out var value2) && value2 == x)
							{
								Przyjmij(sztab, x, m.ToArray());
							}
							m.SetLength(0L);
						}
						ost = buf[j];
					}
					m.Write(buf, num2, num - num2);
					if (m.Length > 8000000)
					{
						m.SetLength(0L);
					}
				}
			}
			catch (Exception ex2) when ((ex2 is IOException || ex2 is ObjectDisposedException || ex2 is InvalidOperationException) ? true : false)
			{
			}
			if (x.P == p)
			{
				x.P = null;
				x.Start = T;
			}
			try
			{
				p.Dispose();
			}
			catch
			{
			}
		});
		void A(string s)
		{
			string[] array = s.Split(' ');
			foreach (string item in array)
			{
				i.ArgumentList.Add(item);
			}
		}
	}

	private static void Zabij(Zr x, Process p = null)
	{
		if (p == null)
		{
			p = x.P;
		}
		if (x.P == p)
		{
			x.P = null;
			x.Start = T;
		}
		try
		{
			p?.Kill(entireProcessTree: true);
		}
		catch
		{
		}
	}

	public static void Sprzatnij()
	{
		if (Program == null || !OperatingSystem.IsWindows())
		{
			return;
		}
		Process[] processesByName = Process.GetProcessesByName("SokolGForce.Obraz");
		foreach (Process process in processesByName)
		{
			try
			{
				if (process.SessionId == Process.GetCurrentProcess().SessionId && string.Equals(process.MainModule?.FileName, Program, StringComparison.OrdinalIgnoreCase))
				{
					process.Kill();
				}
			}
			catch
			{
			}
		}
	}

	public void Dispose()
	{
		koniec = true;
		foreach (Zr value in z.Values)
		{
			Zabij(value);
		}
	}
}
