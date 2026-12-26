using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GForce;

public sealed class Mapa : FrameworkElement
{
	private sealed class Kaf
	{
		public BitmapSource b;

		public long uzyty;
	}

	private const double O = Math.PI * 6378137.0;

	public double Lat = 50.5826;

	public double Lon = 22.0535;

	public double Zum = 14.0;

	public bool SiatkaMgrs = true;

	private string warstwa = "orto";

	private static readonly string BazaUrl = Environment.GetEnvironmentVariable("SOKOL_GF_MAPA") ?? "https://mapy.geoportal.gov.pl/wss/service/";

	private static readonly Dictionary<string, (string p, string f)> Warstwy = new Dictionary<string, (string, string)>
	{
		["orto"] = ("PZGIK/ORTO/WMS/StandardResolution", "image/jpeg"),
		["topo"] = ("img/guest/TOPO/MapServer/WMSServer", "image/png")
	};

	private static readonly HttpClient H = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(25L)
	};

	private static readonly SemaphoreSlim Naraz = new SemaphoreSlim(6);

	private readonly Dictionary<string, Kaf> kafle = new Dictionary<string, Kaf>();

	private long klatka;

	public (double la, double lo, string n)? Znalezione;

	public int Ruchy;

	private double celZum = double.NaN;

	private Point osZum;

	private Vector ped;

	private DateTime ostRuch;

	private bool plynie;

	private readonly HashSet<string> trwa = new HashSet<string>();

	private readonly Dictionary<string, DateTime> zle = new Dictionary<string, DateTime>();

	private int blad;

	private int dobre;

	public Dane D;

	public string Wybrany;

	public (double la, double lo)? CelRozkazu;

	public (double la, double lo) OstKlik;

	private Action<double, double> wskaz;

	private Action<List<double[]>> gotowy;

	public List<double[]> Szkic = new List<double[]>();

	private Point pocz;

	private bool ciagnie;

	private bool wcisniety;

	private double lat0;

	private double lon0;

	private Point? mysz;

	private static readonly Dictionary<string, (string lit, string kol)> Znak = new Dictionary<string, (string, string)>
	{
		["sd"] = ("SD", "Bursztyn"),
		["zbiorka"] = ("PZ", "Aktywny"),
		["medyczny"] = ("PM", "Czerwony"),
		["ladowisko"] = ("LZ", "Swoj"),
		["zaopatrzenie"] = ("PZA", "Aktywny"),
		["obserwacja"] = ("PO", "Swoj"),
		["kontrolny"] = ("PK", "Tekst"),
		["ostatni"] = ("?", "Bursztyn"),
		["zagrozenie"] = ("!", "Czerwony"),
		["slad"] = ("S", "Bursztyn"),
		["k9"] = ("K9", "Bursztyn"),
		["przeszkoda"] = ("X", "Czerwony"),
		["punkt"] = ("•", "Tekst"),
		["sluzba"] = ("SŁ", "Swoj")
	};

	public Dictionary<string, List<double[]>> Slady = new Dictionary<string, List<double[]>>();

	private readonly List<Rect> zajete = new List<Rect>();

	private readonly List<(int w, string t, Point s, string kol, double r, double skok)> podpisy = new List<(int, string, Point, string, double, double)>();

	private TimeSpan ostKlatka;

	private static readonly Dictionary<(string, double, Brush, bool), FormattedText> teksty = new Dictionary<(string, double, Brush, bool), FormattedText>();

	public string Warstwa
	{
		get
		{
			return warstwa;
		}
		set
		{
			warstwa = value;
			blad = 0;
			dobre = 0;
			InvalidateVisual();
			StanZmieniony?.Invoke();
		}
	}

	public bool BrakPodkladu
	{
		get
		{
			if (blad > 0)
			{
				return dobre == 0;
			}
			return false;
		}
	}

	public bool Rysuje => gotowy != null;

	public bool Mierzy { get; private set; }

	public bool Wskazuje => wskaz != null;

	public string Podpowiedz { get; private set; }

	private double Skala => 256.0 * Math.Pow(2.0, Zum) / (Math.PI * 12756274.0);

	public double MetryNaPx => Math.Cos(Lat * Math.PI / 180.0) / Skala;

	public string Pomiar
	{
		get
		{
			if (Szkic.Count < 2)
			{
				return "Punktów: " + Szkic.Count;
			}
			if (!Mierzy)
			{
				return Geo.Ha(Geo.Pole(Szkic));
			}
			double num = 0.0;
			for (int i = 1; i < Szkic.Count; i++)
			{
				num += Geo.Odl(Szkic[i - 1][0], Szkic[i - 1][1], Szkic[i][0], Szkic[i][1]);
			}
			List<double[]> szkic = Szkic;
			double[] array = szkic[szkic.Count - 2];
			List<double[]> szkic2 = Szkic;
			double[] array2 = szkic2[szkic2.Count - 1];
			return $"{Geo.M(num)}, azymut {Geo.Azymut(array[0], array[1], array2[0], array2[1]):F0}°";
		}
	}

	public event Action<double, double> DwaKlik;

	public event Action<double, double> Prawy;

	public event Action StanZmieniony;

	public event Action<double, double> Ruch;

	public event Action<string, string> Klik;

	public Mapa()
	{
		Focusable = true;
		FocusVisualStyle = null;
		ClipToBounds = true;
		Cursor = Cursors.Cross;
		Motyw.Sledz(this);
		H.DefaultRequestHeaders.UserAgent.TryParseAdd("SOKOL-G-Force/0.1");
		SizeChanged += delegate
		{
			InvalidateVisual();
		};
		Unloaded += delegate
		{
			Stop();
		};
	}

	private void Plyn()
	{
		if (!plynie)
		{
			plynie = true;
			CompositionTarget.Rendering += Krok;
		}
	}

	private void Stop()
	{
		celZum = double.NaN;
		ped = default;
		if (plynie)
		{
			plynie = false;
			CompositionTarget.Rendering -= Krok;
		}
	}

	private void Krok(object s, EventArgs e)
	{
		TimeSpan renderingTime = ((RenderingEventArgs)e).RenderingTime;
		if (renderingTime == ostKlatka)
		{
			return;
		}
		double num = Math.Clamp((renderingTime - ostKlatka).TotalSeconds, 0.004, 0.05);
		ostKlatka = renderingTime;
		bool flag = false;
		if (!double.IsNaN(celZum))
		{
			double num2 = celZum - Zum;
			double d = ((Math.Abs(num2) < 0.006) ? num2 : (num2 * (1.0 - Math.Exp(-14.0 * num))));
			Skok(d, osZum);
			if (Math.Abs(num2) >= 0.006)
			{
				flag = true;
			}
			else
			{
				celZum = double.NaN;
			}
		}
		if (ped.Length > 18.0)
		{
			(Lat, Lon) = Z(new Point(ActualWidth / 2.0 - ped.X * num, ActualHeight / 2.0 - ped.Y * num));
			ped *= Math.Exp(-5.0 * num);
			flag = true;
		}
		Odswiez();
		if (!flag)
		{
			Stop();
		}
	}

	private static double X(double lon)
	{
		return lon / 180.0 * (Math.PI * 6378137.0);
	}

	private static double Y(double lat)
	{
		return Math.Log(Math.Tan(Math.PI / 4.0 + lat * Math.PI / 360.0)) / Math.PI * (Math.PI * 6378137.0);
	}

	private static double Lo(double x)
	{
		return x / (Math.PI * 6378137.0) * 180.0;
	}

	private static double La(double y)
	{
		return Math.Atan(Math.Sinh(y / (Math.PI * 6378137.0) * Math.PI)) * 180.0 / Math.PI;
	}

	public Point Na(double lat, double lon)
	{
		return new Point(ActualWidth / 2.0 + (X(lon) - X(Lon)) * Skala, ActualHeight / 2.0 - (Y(lat) - Y(Lat)) * Skala);
	}

	public (double lat, double lon) Z(Point p)
	{
		return (lat: La(Y(Lat) - (p.Y - ActualHeight / 2.0) / Skala), lon: Lo(X(Lon) + (p.X - ActualWidth / 2.0) / Skala));
	}

	public void Idz(double lat, double lon, double? zum = null)
	{
		Ruchy++;
		Stop();
		Lat = lat;
		Lon = lon;
		if (zum.HasValue)
		{
			double valueOrDefault = zum.GetValueOrDefault();
			Zum = valueOrDefault;
		}
		Odswiez();
	}

	public void Zblizenie(double d, Point? wok = null)
	{
		Ruchy++;
		ped = default;
		osZum = wok ?? new Point(ActualWidth / 2.0, ActualHeight / 2.0);
		celZum = Math.Clamp((double.IsNaN(celZum) ? Zum : celZum) + d, 6.0, 19.4);
		Plyn();
	}

	private void Skok(double d, Point p)
	{
		(double, double) tuple = Z(p);
		Zum = Math.Clamp(Zum + d, 6.0, 19.4);
		Point point = Na(tuple.Item1, tuple.Item2);
		(Lat, Lon) = Z(new Point(ActualWidth / 2.0 + point.X - p.X, ActualHeight / 2.0 + point.Y - p.Y));
	}

	public void Pokaz(IEnumerable<double[]> k)
	{
		List<double[]> list = k.ToList();
		if (list.Count != 0)
		{
			Ruchy++;
			Stop();
			double num = list.Min((double[] p) => p[0]);
			double num2 = list.Max((double[] p) => p[0]);
			double num3 = list.Min((double[] p) => p[1]);
			double num4 = list.Max((double[] p) => p[1]);
			Lat = (num + num2) / 2.0;
			Lon = (num3 + num4) / 2.0;
			double num5 = Math.Max(200.0, ActualWidth - 160.0);
			double num6 = Math.Max(200.0, ActualHeight - 160.0);
			Zum = Math.Clamp(Math.Min(Math.Log2(num5 / Math.Max(1.0, X(num4) - X(num3)) * 2.0 * (Math.PI * 6378137.0) / 256.0), Math.Log2(num6 / Math.Max(1.0, Y(num2) - Y(num)) * 2.0 * (Math.PI * 6378137.0) / 256.0)), 8.0, 17.5);
			Odswiez();
		}
	}

	private void Odswiez()
	{
		InvalidateVisual();
		Ruch?.Invoke(Lat, Lon);
	}

	public void Wskaz(string opis, Action<double, double> k)
	{
		Anuluj();
		wskaz = k;
		Podpowiedz = opis;
		StanZmieniony?.Invoke();
		Focus();
	}

	public void Rysuj(string opis, Action<List<double[]>> k)
	{
		Anuluj();
		gotowy = k;
		Podpowiedz = opis;
		StanZmieniony?.Invoke();
		Focus();
	}

	public void Mierz()
	{
		bool mierzy = Mierzy;
		Anuluj();
		if (!mierzy)
		{
			Mierzy = true;
			Podpowiedz = "Klikaj kolejne punkty trasy.";
		}
		StanZmieniony?.Invoke();
	}

	public void Anuluj()
	{
		wskaz = null;
		gotowy = null;
		Mierzy = false;
		Podpowiedz = null;
		Szkic = new List<double[]>();
		InvalidateVisual();
		StanZmieniony?.Invoke();
	}

	public void Zakoncz()
	{
		if (gotowy != null)
		{
			if (Szkic.Count < 3)
			{
				Okno.Ja.Komunikat("Obszar wymaga co najmniej 3 punktów.", blad: true);
				return;
			}
			Action<List<double[]>> action = gotowy;
			List<double[]> szkic = Szkic;
			Anuluj();
			action(szkic);
		}
	}

	public void Cofnij()
	{
		if (Szkic.Count > 0)
		{
			Szkic.RemoveAt(Szkic.Count - 1);
			InvalidateVisual();
			StanZmieniony?.Invoke();
		}
	}

	protected override void OnMouseWheel(MouseWheelEventArgs e)
	{
		Zblizenie((double)e.Delta / 240.0, e.GetPosition(this));
		e.Handled = true;
	}

	protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
	{
		Focus();
		Stop();
		pocz = e.GetPosition(this);
		if (e.ClickCount == 2 && wskaz == null && gotowy == null && !Mierzy)
		{
			(double, double) tuple = Z(pocz);
			wcisniety = false;
			DwaKlik?.Invoke(tuple.Item1, tuple.Item2);
			e.Handled = true;
		}
		else
		{
			wcisniety = true;
			ciagnie = false;
			lat0 = Lat;
			lon0 = Lon;
			CaptureMouse();
		}
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		Point position = e.GetPosition(this);
		if (ciagnie && mysz.HasValue)
		{
			double num = Math.Max(0.004, (DateTime.Now - ostRuch).TotalSeconds);
			ped = ped * 0.6 + (position - mysz.Value) / num * 0.4;
		}
		ostRuch = DateTime.Now;
		mysz = position;
		if (wcisniety && (ciagnie || (position - pocz).Length > 5.0))
		{
			ciagnie = true;
			Ruchy++;
			Lat = La(Y(lat0) + (position.Y - pocz.Y) / Skala);
			Lon = Lo(X(lon0) - (position.X - pocz.X) / Skala);
			InvalidateVisual();
		}
		else if (Szkic.Count > 0)
		{
			InvalidateVisual();
		}
		(double, double) tuple = Z(position);
		Ruch?.Invoke(tuple.Item1, tuple.Item2);
	}

	protected override void OnMouseLeave(MouseEventArgs e)
	{
		mysz = null;
		Ruch?.Invoke(Lat, Lon);
		if (Szkic.Count > 0)
		{
			InvalidateVisual();
		}
	}

	protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
	{
		ReleaseMouseCapture();
		bool num = wcisniety && !ciagnie;
		if (ciagnie && (DateTime.Now - ostRuch).TotalMilliseconds < 60.0 && ped.Length > 120.0)
		{
			if (ped.Length > 3500.0)
			{
				ped *= 3500.0 / ped.Length;
			}
			Plyn();
		}
		else
		{
			ped = default;
		}
		wcisniety = (ciagnie = false);
		if (num)
		{
			Kliknij(e.GetPosition(this));
		}
	}

	protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
	{
		if (gotowy != null)
		{
			Zakoncz();
			return;
		}
		if (Wskazuje || Mierzy)
		{
			Anuluj();
			return;
		}
		(double, double) tuple = Z(e.GetPosition(this));
		Prawy?.Invoke(tuple.Item1, tuple.Item2);
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		double num = 90.0;
		switch (e.Key)
		{
		default:
			return;
		case Key.Escape:
			Anuluj();
			break;
		case Key.Return:
			if (gotowy != null)
			{
				Zakoncz();
				break;
			}
			return;
		case Key.Back:
			Cofnij();
			break;
		case Key.Add:
		case Key.OemPlus:
			Zblizenie(0.5);
			break;
		case Key.Subtract:
		case Key.OemMinus:
			Zblizenie(-0.5);
			break;
		case Key.Left:
		case Key.Up:
		case Key.Right:
		case Key.Down:
			Ruchy++;
			(Lat, Lon) = Z(new Point(ActualWidth / 2.0 + ((e.Key == Key.Left) ? (0.0 - num) : ((e.Key == Key.Right) ? num : 0.0)), ActualHeight / 2.0 + ((e.Key == Key.Up) ? (0.0 - num) : ((e.Key == Key.Down) ? num : 0.0))));
			Odswiez();
			break;
		}
		e.Handled = true;
	}

	public void Kliknij(Point p)
	{
		var (num, num2) = Z(p);
		(double d, string r, string id) n;
		if (wskaz != null)
		{
			Action<double, double> action = wskaz;
			Anuluj();
			action(num, num2);
		}
		else if (gotowy != null || Mierzy)
		{
			Szkic.Add(new double[2] { num, num2 });
			InvalidateVisual();
			StanZmieniony?.Invoke();
		}
		else
		{
			if (D == null)
			{
				return;
			}
			OstKlik = (la: num, lo: num2);
			n = (d: 24.0, r: null, id: null);
			foreach (ZglD zgloszenium in D.zgloszenia)
			{
				if (zgloszenium.stan == "czeka" && zgloszenium.lat.HasValue)
				{
					Spr("zgloszenie", zgloszenium.id, zgloszenium.lat.Value, zgloszenium.lon.Value);
				}
			}
			foreach (PunktD item in D.punkty)
			{
				Spr("punkt", item.id, item.lat, item.lon);
			}
			foreach (Jednostka item2 in D.jednostki)
			{
				double? lat = item2.lat;
				if (lat.HasValue)
				{
					double valueOrDefault = lat.GetValueOrDefault();
					Spr("jednostka", item2.id, valueOrDefault, item2.lon.Value);
				}
			}
			foreach (TelD item3 in D.telefony)
			{
				double? lat2 = item3.lat;
				if (lat2.HasValue)
				{
					double valueOrDefault2 = lat2.GetValueOrDefault();
					Spr("telefon", item3.id, valueOrDefault2, item3.lon.Value);
				}
			}
			foreach (AlarmD item4 in D.alarmy)
			{
				if (!item4.odwolano.HasValue)
				{
					double? lat3 = item4.lat;
					if (lat3.HasValue)
					{
						double valueOrDefault3 = lat3.GetValueOrDefault();
						Spr("alarm", item4.id, valueOrDefault3, item4.lon.Value);
					}
				}
			}
			if (n.r == null)
			{
				foreach (ObszarD item5 in D.obszary)
				{
					if (Wewn(item5.K, num, num2))
					{
						n = (d: 0.0, r: "obszar", id: item5.id);
					}
				}
			}
			Wybrany = n.id;
			InvalidateVisual();
			Klik?.Invoke(n.r, n.id);
		}
		void Spr(string r, string id, double la, double lo)
		{
			double length = (Na(la, lo) - p).Length;
			if (length < n.d)
			{
				n = (d: length, r: r, id: id);
			}
		}
	}

	private static bool Wewn(List<double[]> k, double a, double o)
	{
		bool flag = false;
		int num = 0;
		int index = k.Count - 1;
		while (num < k.Count)
		{
			if (k[num][0] > a != k[index][0] > a && o < (k[index][1] - k[num][1]) * (a - k[num][0]) / (k[index][0] - k[num][0]) + k[num][1])
			{
				flag = !flag;
			}
			index = num++;
		}
		return flag;
	}

	private BitmapSource Kafel(int z, int x, int y, bool pobierz)
	{
		string text = $"{warstwa}/{z}/{x}_{y}";
		if (kafle.TryGetValue((Motyw.Nocny ? "n" : "d") + text, out var value))
		{
			value.uzyty = klatka;
			return value.b;
		}
		if (pobierz && !trwa.Contains(text) && (!zle.TryGetValue(text, out var value2) || !(DateTime.Now - value2 < TimeSpan.FromSeconds(6L))))
		{
			trwa.Add(text);
			Pobierz(text, warstwa, z, x, y);
		}
		return null;
	}

	private static string PlikKafla(string k) => Path.Combine(Klient.KatUzytkownika, "mapa", k + ".img");

	private static async Task<byte[]> PobierzKafel(string w, int z, int x, int y)
	{
		(string p, string f) = Warstwy[w];
		double a = Math.PI * 12756274.0 / (double)(1 << z), x0 = Math.PI * -6378137.0 + (double)x * a, y1 = Math.PI * 6378137.0 - (double)y * a;
		string u = BazaUrl + p + "?SERVICE=WMS&REQUEST=GetMap&VERSION=1.1.1&LAYERS=Raster&STYLES=&FORMAT=" + Uri.EscapeDataString(f) + "&TRANSPARENT=false&SRS=EPSG:3857&WIDTH=512&HEIGHT=512&BBOX="
			+ string.Create(CultureInfo.InvariantCulture, $"{x0:F3},{y1 - a:F3},{x0 + a:F3},{y1:F3}");
		using HttpResponseMessage q = await H.GetAsync(u);
		q.EnsureSuccessStatusCode();
		if (q.Content.Headers.ContentType?.MediaType?.StartsWith("image/") != true) throw new HttpRequestException("to nie obraz");
		return await q.Content.ReadAsByteArrayAsync();
	}

	/// <summary>Zapisuje kwadrat o boku 2·km. Im większy, tym mniejsza dokładność, żeby nie obciążać Geoportalu. postep zwraca false, gdy trzeba przerwać.</summary>
	public static async Task<(int ok, int razem)> ZapiszOkolice(string w, double la, double lo, int km, Func<int, int, bool> postep)
	{
		const double Pol = Math.PI * 6378137.0;
		double mx = lo / 180.0 * Pol, my = Math.Log(Math.Tan((90.0 + la) * Math.PI / 360.0)) * 6378137.0, r = km * 1000 / Math.Cos(la * Math.PI / 180.0);
		List<(int z, int x, int y)> l = new List<(int, int, int)>();
		for (int z = 9; z <= (km <= 2 ? 17 : km <= 5 ? 16 : 15); z++)
		{
			double a = 2.0 * Pol / (1 << z);
			for (int x = (int)((mx - r + Pol) / a); x <= (int)((mx + r + Pol) / a); x++) for (int y = (int)((Pol - my - r) / a); y <= (int)((Pol - my + r) / a); y++) l.Add((z, x, y));
		}
		int ok = 0, zle = 0; bool stop = false;
		foreach ((int z, int x, int y)[] paczka in l.Chunk(4))
		{
			bool[] wyn = await Task.WhenAll(paczka.Select(async k =>
			{
				string plik = PlikKafla($"{w}/{k.z}/{k.x}_{k.y}");
				if (File.Exists(plik)) return true;
				for (int proba = 0; proba < 2; proba++)
				{
					try
					{
						byte[] b = await PobierzKafel(w, k.z, k.x, k.y);
						Directory.CreateDirectory(Path.GetDirectoryName(plik));
						string t = plik + "." + Guid.NewGuid().ToString("N"); await File.WriteAllBytesAsync(t, b); File.Move(t, plik, true);
						return true;
					}
					catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is IOException || e is UnauthorizedAccessException) { if (proba == 0) await Task.Delay(1200); }
				}
				return false;
			}));
			ok += wyn.Count(q => q); zle += wyn.Count(q => !q);
			stop = !postep(ok, l.Count) || (zle >= 12 && ok == 0);
			if (stop) break;
		}
		return (ok, l.Count);
	}

	private async Task Pobierz(string k, string w, int z, int x, int y)
	{
		bool noc = Motyw.Nocny;
		string plik = PlikKafla(k);
		BitmapSource b = null;
		try
		{
			if (File.Exists(plik))
			{
				b = await Task.Run(() => Gotuj(File.ReadAllBytes(plik), noc));
			}
			else
			{
				await Naraz.WaitAsync();
				try
				{
					if (w != warstwa)
					{
						return;
					}
					byte[] d = await PobierzKafel(w, z, x, y);
					b = await Task.Run(() => Gotuj(d, noc));
					try
					{
						Directory.CreateDirectory(Path.GetDirectoryName(plik));
						await File.WriteAllBytesAsync(plik, d);
					}
					catch (IOException)
					{
					}
				}
				finally
				{
					Naraz.Release();
				}
			}
			bool brakPodkladu = BrakPodkladu;
			dobre++;
			if (kafle.Count >= 260)
			{
				foreach (string item3 in (from keyValuePair in kafle.OrderBy((KeyValuePair<string, Kaf> keyValuePair) => keyValuePair.Value.uzyty).Take(60)
					select keyValuePair.Key).ToList())
				{
					kafle.Remove(item3);
				}
			}
			kafle[(noc ? "n" : "d") + k] = new Kaf
			{
				b = b,
				uzyty = klatka
			};
			InvalidateVisual();
			if (brakPodkladu)
			{
				StanZmieniony?.Invoke();
			}
		}
		catch (Exception ex2) when (((ex2 is HttpRequestException || ex2 is TaskCanceledException || ex2 is IOException || ex2 is NotSupportedException || ex2 is FileFormatException) ? 1 : 0) != 0)
		{
			zle[k] = DateTime.Now;
			Task.Delay(6500).ContinueWith((Task _) => Dispatcher.BeginInvoke(new Action(InvalidateVisual)));
			if (blad++ == 0 && dobre == 0)
			{
				StanZmieniony?.Invoke();
			}
		}
		finally
		{
			trwa.Remove(k);
		}
	}

	private static BitmapSource Gotuj(byte[] d, bool noc)
	{
		BitmapSource bitmapSource = Klient.Obraz(d);
		if (!noc)
		{
			return bitmapSource;
		}
		return Motyw.Zielen(bitmapSource);
	}

	private static FormattedText Tk(string t, double r, Brush b, bool mono = false, FontWeight? w = null)
	{
		if (teksty.TryGetValue((t, r, b, mono), out var value))
		{
			return value;
		}
		if (teksty.Count > 900)
		{
			teksty.Clear();
		}
		return teksty[(t, r, b, mono)] = new FormattedText(t, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(mono ? Czcionki.Stala : Czcionki.Tekst, FontStyles.Normal, w ?? FontWeights.Bold, FontStretches.Normal), r, b, 1.25);
	}

	private static void Etyk(DrawingContext d, string t, Point s, string kol = "Tekst", double r = 14.0, bool srodek = true)
	{
		FormattedText formattedText = Tk(t, r, Motyw.B(kol));
		Point origin = new Point(srodek ? (s.X - formattedText.Width / 2.0) : s.X, s.Y - formattedText.Height / 2.0);
		d.DrawRectangle(Motyw.B("Tlo0", 0.8), null, new Rect(origin.X - 5.0, origin.Y - 1.0, formattedText.Width + 10.0, formattedText.Height + 2.0));
		d.DrawText(formattedText, origin);
	}

	private StreamGeometry Wiel(List<double[]> k, bool zamk = true)
	{
		StreamGeometry streamGeometry = new StreamGeometry();
		using (StreamGeometryContext streamGeometryContext = streamGeometry.Open())
		{
			List<Point> list = k.Select((double[] q) => Na(q[0], q[1])).ToList();
			streamGeometryContext.BeginFigure(list[0], isFilled: true, zamk);
			streamGeometryContext.PolyLineTo(list.Skip(1).ToList(), isStroked: true, isSmoothJoin: true);
		}
		streamGeometry.Freeze();
		return streamGeometry;
	}

	protected override void OnRender(DrawingContext d)
	{
		double actualWidth = ActualWidth;
		double actualHeight = ActualHeight;
		if (actualWidth < 10.0 || actualHeight < 10.0)
		{
			return;
		}
		klatka++;
		d.DrawRectangle(Motyw.B("Tlo0"), null, new Rect(0.0, 0.0, actualWidth, actualHeight));
		d.DrawRectangle((Brush)Application.Current.Resources["Teren"], null, new Rect(0.0, 0.0, actualWidth, actualHeight));
		int num = Math.Clamp((int)Math.Round(Zum + Math.Max(0.0, Math.Log2(Okno.Skala * VisualTreeHelper.GetDpi(this).DpiScaleX) - 0.8)), 6, 19);
		double num2 = Math.PI * 12756274.0 / (double)(1 << num);
		double num3 = num2 * Skala;
		double num4 = X(Lon) - actualWidth / 2.0 / Skala;
		double num5 = Y(Lat) + actualHeight / 2.0 / Skala;
		int a = (int)Math.Floor((num4 + Math.PI * 6378137.0) / num2);
		int b = (int)Math.Floor((Math.PI * 6378137.0 - num5) / num2);
		int a2 = (int)Math.Floor((num4 + actualWidth / Skala + Math.PI * 6378137.0) / num2);
		int b2 = (int)Math.Floor((Math.PI * 6378137.0 - num5 + actualHeight / Skala) / num2);
		foreach (var (num6, num7) in from i in Enumerable.Range(a, a2 - a + 1)
			from j in Enumerable.Range(b, b2 - b + 1)
			orderby Math.Abs((double)i - (double)(a + a2) / 2.0) + Math.Abs((double)j - (double)(b + b2) / 2.0)
			select (i: i, j: j))
		{
			if (num6 < 0 || num7 < 0 || num6 >= 1 << num || num7 >= 1 << num)
			{
				continue;
			}
			Rect rect = new Rect(Math.Round((Math.PI * -6378137.0 + (double)num6 * num2 - num4) * Skala), Math.Round((num5 - (Math.PI * 6378137.0 - (double)num7 * num2)) * Skala), Math.Ceiling(num3) + 1.0, Math.Ceiling(num3) + 1.0);
			BitmapSource bitmapSource = Kafel(num, num6, num7, pobierz: true);
			if (bitmapSource != null)
			{
				d.DrawImage(bitmapSource, rect);
				continue;
			}
			bool flag = false;
			if (num < 19)
			{
				int num8 = 0;
				for (int num9 = 0; num9 < 4; num9++)
				{
					BitmapSource bitmapSource2 = Kafel(num + 1, num6 * 2 + (num9 & 1), num7 * 2 + (num9 >> 1), pobierz: false);
					if (bitmapSource2 != null)
					{
						num8++;
						d.DrawImage(bitmapSource2, new Rect(rect.X + (double)(num9 & 1) * num3 / 2.0, rect.Y + (double)(num9 >> 1) * num3 / 2.0, num3 / 2.0 + 1.0, num3 / 2.0 + 1.0));
					}
				}
				flag = num8 == 4;
			}
			int num10 = 1;
			while (!flag && num10 <= 4 && num - num10 >= 6)
			{
				bool brakSieci = zle.ContainsKey($"{warstwa}/{num}/{num6}_{num7}");
				BitmapSource bitmapSource3 = Kafel(num - num10, num6 >> num10, num7 >> num10, pobierz: brakSieci && File.Exists(PlikKafla($"{warstwa}/{num - num10}/{num6 >> num10}_{num7 >> num10}")));
				if (bitmapSource3 != null)
				{
					int num11 = 1 << num10;
					_ = rect.Width;
					d.PushClip(new RectangleGeometry(rect));
					d.DrawImage(bitmapSource3, new Rect(rect.X - (double)(num6 & (num11 - 1)) * num3, rect.Y - (double)(num7 & (num11 - 1)) * num3, num3 * (double)num11 + 1.0, num3 * (double)num11 + 1.0));
					d.Pop();
					break;
				}
				num10++;
			}
		}
		if (SiatkaMgrs)
		{
			Siatka(d, actualWidth, actualHeight);
		}
		if (D != null)
		{
			Rozstawienie(d);
		}
		Szkicuj(d);
		if (Motyw.Nocny)
		{
			d.DrawRectangle(new RadialGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(150, 0, 8, 0))
			{
				RadiusX = 0.75,
				RadiusY = 0.8
			}, null, new Rect(0.0, 0.0, actualWidth, actualHeight));
		}
	}

	private void Siatka(DrawingContext d, double w, double h)
	{
		double num = MetryNaPx * 130.0;
		int k = ((!(num > 30000.0)) ? ((num > 3000.0) ? 10000 : ((num > 300.0) ? 1000 : 100)) : 0);
		if (k == 0)
		{
			return;
		}
		int s = Geo.Strefa(Lat, Lon);
		List<(double e, double n)> source = new (double, double)[4]
		{
			Z(new Point(0.0, 0.0)),
			Z(new Point(w, 0.0)),
			Z(new Point(0.0, h)),
			Z(new Point(w, h))
		}.Select(((double lat, double lon) g) => Geo.Utm(g.lat, g.lon, s)).ToList();
		double num2 = source.Min(((double e, double n) p) => p.e);
		double num3 = source.Max(((double e, double n) p) => p.e);
		double num4 = source.Min(((double e, double n) p) => p.n);
		double num5 = source.Max(((double e, double n) p) => p.n);
		Pen pen = new Pen(Motyw.B(Motyw.Nocny ? "Aktywny" : "Blask", Motyw.Nocny ? 0.28 : 0.26), 1.0);
		Pen pen2 = new Pen(Motyw.B(Motyw.Nocny ? "Aktywny" : "Blask", 0.5), 1.6);
		for (long num6 = (long)Math.Ceiling(num2 / (double)k) * k; (double)num6 <= num3; num6 += k)
		{
			Point point = P(num6, num5);
			Point point2 = P(num6, num4);
			d.DrawLine((num6 % (k * 10) == 0L) ? pen2 : pen, point, point2);
			double num7 = point.X + (point2.X - point.X) * Math.Clamp((14.0 - point.Y) / (point2.Y - point.Y), 0.0, 1.0);
			if (num7 > 170.0 && num7 < w - 70.0)
			{
				Etyk(d, Op(num6), new Point(num7, h - 74.0), "Aktywny", 12.0);
			}
		}
		for (long num8 = (long)Math.Ceiling(num4 / (double)k) * k; (double)num8 <= num5; num8 += k)
		{
			Point point3 = P(num2, num8);
			Point point4 = P(num3, num8);
			d.DrawLine((num8 % (k * 10) == 0L) ? pen2 : pen, point3, point4);
			double num9 = point3.Y + (point4.Y - point3.Y) * Math.Clamp((14.0 - point3.X) / (point4.X - point3.X), 0.0, 1.0);
			if (num9 > 70.0 && num9 < h - 100.0)
			{
				Etyk(d, Op(num8), new Point(18.0, num9), "Aktywny", 12.0);
			}
		}
		string Op(long v)
		{
			if (k != 100)
			{
				if (k != 1000)
				{
					return $"{v / 10000 % 10}";
				}
				return $"{v / 1000 % 100:D2}";
			}
			return $"{v / 100 % 1000:D3}";
		}
		Point P(double e, double n)
		{
			(double, double) tuple = Geo.ZUtm(e, n, s, Lat < 0.0);
			return Na(tuple.Item1, tuple.Item2);
		}
	}

	private void Podpisy(DrawingContext d)
	{
		foreach (var item7 in podpisy.OrderBy(((int w, string t, Point s, string kol, double r, double skok) x) => x.w))
		{
			int item = item7.w;
			string item2 = item7.t;
			Point item3 = item7.s;
			string item4 = item7.kol;
			double item5 = item7.r;
			double item6 = item7.skok;
			FormattedText formattedText = Tk(item2, item5, Motyw.B(item4));
			double num = formattedText.Width / 2.0 + 5.0;
			double num2 = formattedText.Height / 2.0 + 1.0;
			Point[] array = new Point[4]
			{
				item3,
				new Point(item3.X, item3.Y - item6),
				new Point(item3.X + num + 26.0, item3.Y - item6 / 2.0),
				new Point(item3.X - num - 26.0, item3.Y - item6 / 2.0)
			};
			for (int num3 = 0; num3 < array.Length; num3++)
			{
				Point s = array[num3];
				Rect p = new Rect(s.X - num, s.Y - num2, 2.0 * num, 2.0 * num2);
				if (item <= 0 || !zajete.Any((Rect z) => z.IntersectsWith(p)))
				{
					zajete.Add(p);
					Etyk(d, item2, s, item4, item5);
					break;
				}
			}
		}
	}

	/// <summary>Ile procent sektora leży blisko śladów. Liczy serwer.</summary>
	public Dictionary<string, int> Pokrycie = new Dictionary<string, int>();

	/// <summary>Ludzie z radiem MeshCore.</summary>
	public List<RadioOsD> Radiowi = new List<RadioOsD>();

	/// <summary>Zielony pas 15 m po obu stronach śladów: tędy ktoś przeszedł.</summary>
	private void Przeszukane(DrawingContext d)
	{
		double g = 30.0 / MetryNaPx;
		if (g < 4.0) return;
		StreamGeometry s = new StreamGeometry();
		using (StreamGeometryContext c = s.Open())
		{
			foreach (List<double[]> l in Slady.Values)
			{
				if (l.Count < 2) continue;
				c.BeginFigure(Na(l[0][0], l[0][1]), isFilled: false, isClosed: false);
				c.PolyLineTo(l.Skip(1).Select((double[] q) => Na(q[0], q[1])).ToList(), isStroked: true, isSmoothJoin: true);
			}
		}
		s.Freeze();
		d.DrawGeometry(null, new Pen(Motyw.B("Zielony", 0.25), g) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, s);
	}

	private void ZRadia(DrawingContext d)
	{
		foreach (RadioOsD x in Radiowi)
		{
			if (!x.lat.HasValue || !x.lon.HasValue) continue;
			Point p = Na(x.lat.Value, x.lon.Value);
			bool stare = x.pozt > 0 && DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - x.pozt > 1800000;
			d.DrawEllipse(Motyw.B(stare ? "Mut" : "Swoj"), new Pen(Motyw.B("Tlo0"), 2.0), p, 8.0, 8.0);
			podpisy.Add((2, "RADIO " + x.nazwa.ToUpper() + (x.pozt > 0 ? ", " + Geo.Hm(x.pozt) : ""), new Point(p.X, p.Y - 20.0), "Swoj", 13.0, 40.0));
		}
	}

	private void Rozstawienie(DrawingContext d)
	{
		zajete.Clear();
		podpisy.Clear();
		foreach (TelD item5 in D.telefony)
		{
			double? lat = item5.lat;
			if (lat.HasValue)
			{
				double valueOrDefault = lat.GetValueOrDefault();
				Point point = Na(valueOrDefault, item5.lon.Value);
				zajete.Add(new Rect(point.X - 13.0, point.Y - 13.0, 26.0, 26.0));
			}
		}
		foreach (Jednostka item6 in D.jednostki)
		{
			double? lat2 = item6.lat;
			if (lat2.HasValue)
			{
				double valueOrDefault2 = lat2.GetValueOrDefault();
				Point point2 = Na(valueOrDefault2, item6.lon.Value);
				zajete.Add(new Rect(point2.X - 20.0, point2.Y - 20.0, 40.0, 33.0));
			}
		}
		foreach (PunktD item7 in D.punkty)
		{
			Point point3 = Na(item7.lat, item7.lon);
			zajete.Add(new Rect(point3.X - 16.0, point3.Y - 34.0, 32.0, 32.0));
		}
		Operacja operacja = D.operacja;
		if (operacja != null)
		{
			double? lat3 = operacja.lat;
			if (lat3.HasValue)
			{
				double valueOrDefault3 = lat3.GetValueOrDefault();
				double? lon = operacja.lon;
				if (lon.HasValue)
				{
					double valueOrDefault4 = lon.GetValueOrDefault();
					Point center = Na(valueOrDefault3, valueOrDefault4);
					double num = (double)operacja.promien / MetryNaPx;
					d.DrawEllipse(null, new Pen(Motyw.B("Tlo0", 0.6), 5.0), center, num, num);
					d.DrawEllipse(null, new Pen(Motyw.B("Bursztyn"), 2.0)
					{
						DashStyle = new DashStyle(new double[2] { 8.0, 5.0 }, 0.0)
					}, center, num, num);
					if (num > 60.0)
					{
						Etyk(d, "RO " + operacja.kryptonim.ToUpper(), new Point(center.X, center.Y - num), "Bursztyn", 13.0);
					}
					d.DrawLine(new Pen(Motyw.B("Bursztyn"), 2.0), new Point(center.X - 9.0, center.Y), new Point(center.X + 9.0, center.Y));
					d.DrawLine(new Pen(Motyw.B("Bursztyn"), 2.0), new Point(center.X, center.Y - 9.0), new Point(center.X, center.Y + 9.0));
				}
			}
		}
		string key;
		Przeszukane(d);
		foreach (ObszarD item8 in D.obszary)
		{
			StreamGeometry geometry = Wiel(item8.K);
			bool flag = item8.rodzaj == "zakaz";
			bool flag2 = Wybrany == item8.id;
			string text;
			if (flag)
			{
				text = "Czerwony";
			}
			else if (item8.stan == "gotowy")
			{
				text = "Zielony";
			}
			else
			{
				text = ((item8.stan == "wtoku") ? "Bursztyn" : "Aktywny");
			}
			d.DrawGeometry(Motyw.B(text, flag2 ? 0.3 : 0.16), new Pen(Motyw.B("Tlo0", 0.7), flag2 ? 7 : 5), geometry);
			d.DrawGeometry(null, new Pen(Motyw.B(text), flag2 ? 4.0 : 2.5)
			{
				DashStyle = (flag ? new DashStyle(new double[2] { 4.0, 3.0 }, 0.0) : DashStyles.Solid)
			}, geometry);
			Point point4 = Na(item8.K.Average((double[] p) => p[0]), item8.K.Average((double[] p) => p[1]));
			List<Point> source = item8.K.Select((double[] p) => Na(p[0], p[1])).ToList();
			double num2 = source.Min((Point p) => p.Y);
			if (source.Max((Point p) => p.X) - source.Min((Point p) => p.X) > 40.0)
			{
				List<(int w, string t, Point s, string kol, double r, double skok)> list = podpisy;
				int item = ((!flag2) ? 2 : 0);
				string text2 = ((flag && !item8.nazwa.StartsWith("SZ ")) ? "SZ " : "") + item8.nazwa.ToUpper();
				Jednostka jednostka = D.Je(item8.jednostka);
				object obj;
				if (jednostka == null)
				{
					obj = "";
				}
				else
				{
					key = jednostka.znak;
					obj = ": " + ((key != null && key.Length > 0) ? jednostka.znak : jednostka.nazwa);
				}
				string text3 = (string)obj;
				string text4;
				if (item8.stan == "gotowy")
				{
					text4 = " (PRZESZUKANY)";
				}
				else
				{
					text4 = ((item8.stan == "wtoku") ? " (W TOKU)" : "");
				}
				if (!flag && Pokrycie.TryGetValue(item8.id, out int proc))
				{
					text4 += $" {proc}%";
				}
				list.Add((item, text2 + text3 + text4, new Point(point4.X, num2 - 12.0), text, 14.0, num2 - 12.0 - point4.Y));
			}
		}
		foreach (KeyValuePair<string, List<double[]>> item9 in Slady)
		{
			item9.Deconstruct(out key, out var value);
			string id = key;
			List<double[]> list2 = value;
			if (list2.Count > 1 && D.telefony.Exists((TelD t) => t.id == id))
			{
				StreamGeometry geometry2 = Wiel(list2, zamk: false);
				d.DrawGeometry(null, new Pen(Motyw.B("Tlo0", 0.6), 5.0)
				{
					LineJoin = PenLineJoin.Round
				}, geometry2);
				d.DrawGeometry(null, new Pen(Motyw.B("Blask", (Wybrany == id) ? 0.95 : 0.6), (Wybrany == id) ? 3 : 2)
				{
					LineJoin = PenLineJoin.Round
				}, geometry2);
			}
		}
		ZRadia(d);
		foreach (PunktD item10 in D.punkty)
		{
			Point point5 = Na(item10.lat, item10.lon);
			(string, string) valueOrDefault5 = Znak.GetValueOrDefault(item10.rodzaj, ("•", "Tekst"));
			string item2 = valueOrDefault5.Item1;
			string item3 = valueOrDefault5.Item2;
			double num3 = ((Wybrany == item10.id) ? 18 : 15);
			StreamGeometry streamGeometry = new StreamGeometry();
			using (StreamGeometryContext streamGeometryContext = streamGeometry.Open())
			{
				streamGeometryContext.BeginFigure(new Point(point5.X, point5.Y), isFilled: true, isClosed: true);
				int num4 = 6;
				List<Point> list3 = new List<Point>(num4);
				CollectionsMarshal.SetCount(list3, num4);
				Span<Point> span = CollectionsMarshal.AsSpan(list3);
				int num5 = 0;
				span[num5] = new Point(point5.X - 7.0, point5.Y - 9.0);
				num5++;
				span[num5] = new Point(point5.X - num3, point5.Y - 9.0);
				num5++;
				span[num5] = new Point(point5.X - num3, point5.Y - 9.0 - 2.0 * num3 + 6.0);
				num5++;
				span[num5] = new Point(point5.X + num3, point5.Y - 9.0 - 2.0 * num3 + 6.0);
				num5++;
				span[num5] = new Point(point5.X + num3, point5.Y - 9.0);
				num5++;
				span[num5] = new Point(point5.X + 7.0, point5.Y - 9.0);
				streamGeometryContext.PolyLineTo(list3, isStroked: true, isSmoothJoin: true);
			}
			d.DrawGeometry(Motyw.B("Tlo1"), new Pen(Motyw.B(item3), 2.4), streamGeometry);
			FormattedText formattedText = Tk(item2, 15.0, Motyw.B(item3));
			d.DrawText(formattedText, new Point(point5.X - formattedText.Width / 2.0, point5.Y - 9.0 - num3 + 3.0 - formattedText.Height / 2.0));
			podpisy.Add(((!(Wybrany == item10.id)) ? 3 : 0, item10.nazwa, new Point(point5.X, point5.Y + 12.0), "Tekst", 13.0, 58.0));
		}
		foreach (Jednostka item11 in from j in D.jednostki
			where j.lat.HasValue
			orderby j.id == Wybrany
			select j)
		{
			Point center2 = Na(item11.lat.Value, item11.lon.Value);
			double num6 = ((Wybrany == item11.id) ? 54 : 44);
			if (Wybrany == item11.id)
			{
				d.DrawEllipse(null, new Pen(Motyw.B("Bursztyn"), 2.5), center2, num6 * 0.8, num6 * 0.8);
			}
			Symbol.Rysuj(d, new Rect(center2.X - num6 / 2.0, center2.Y - num6 * 0.5, num6, num6), item11.kolor, item11.Litery, item11.gotowosc);
			List<(int w, string t, Point s, string kol, double r, double skok)> list4 = podpisy;
			bool item4 = !(Wybrany == item11.id);
			key = item11.znak;
			list4.Add((item4 ? 1 : 0, (key != null && key.Length > 0) ? item11.znak : item11.nazwa, new Point(center2.X, center2.Y + num6 * 0.56), "Tekst", 14.0, 56.0));
		}
		long czas = Sztab.Czas;
		foreach (TelD item12 in from t in D.telefony
			where t.lat.HasValue
			orderby t.id == Wybrany
			select t)
		{
			Point s = Na(item12.lat.Value, item12.lon.Value);
			bool flag3 = czas - item12.pozczas < 300000;
			bool flag4 = Wybrany == item12.id;
			string k = ((!flag3) ? "Mut" : "Zielony");
			double? dokl = item12.dokl;
			if (dokl.HasValue)
			{
				double num7 = dokl.GetValueOrDefault() / MetryNaPx;
				if (num7 > 16.0 && num7 < 400.0)
				{
					d.DrawEllipse(Motyw.B(k, 0.12), new Pen(Motyw.B(k, 0.5), 1.0), s, item12.dokl.Value / MetryNaPx, item12.dokl.Value / MetryNaPx);
				}
			}
			if (flag4)
			{
				d.DrawEllipse(null, new Pen(Motyw.B("Bursztyn"), 2.5), s, 21.0, 21.0);
			}
			double a;
			if (flag3)
			{
				dokl = item12.kurs;
				if (dokl.HasValue)
				{
					double valueOrDefault6 = dokl.GetValueOrDefault();
					if (item12.predk > 0.5)
					{
						a = valueOrDefault6 * Math.PI / 180.0;
						StreamGeometry streamGeometry2 = new StreamGeometry();
						using (StreamGeometryContext streamGeometryContext2 = streamGeometry2.Open())
						{
							streamGeometryContext2.BeginFigure(O(26.0, 0.0), isFilled: true, isClosed: true);
							int num8 = 2;
							List<Point> list5 = new List<Point>(num8);
							CollectionsMarshal.SetCount(list5, num8);
							Span<Point> span2 = CollectionsMarshal.AsSpan(list5);
							int num9 = 0;
							span2[num9] = O(15.0, 0.55);
							num9++;
							span2[num9] = O(15.0, -0.55);
							streamGeometryContext2.PolyLineTo(list5, isStroked: true, isSmoothJoin: true);
						}
						d.DrawGeometry(Motyw.B(k), new Pen(Motyw.B("Tlo0"), 1.0), streamGeometry2);
					}
				}
			}
			string text5 = D.Je(D.O(item12.konto)?.jednostka)?.kolor;
			SolidColorBrush solidColorBrush = ((text5 != null) ? Symbol.Pedzel(text5) : Motyw.B(k));
			d.DrawEllipse(solidColorBrush, new Pen(Motyw.B("Tlo0"), 5.0), s, 13.0, 13.0);
			d.DrawEllipse(null, new Pen(Motyw.B(k), 2.5), s, 14.0, 14.0);
			FormattedText formattedText2 = Tk(D.O(item12.konto)?.Inicjaly ?? "?", 13.0, (0.299 * (double)(int)solidColorBrush.Color.R + 0.587 * (double)(int)solidColorBrush.Color.G + 0.114 * (double)(int)solidColorBrush.Color.B > 130.0) ? Brushes.Black : Brushes.White);
			d.DrawText(formattedText2, new Point(s.X - formattedText2.Width / 2.0, s.Y - formattedText2.Height / 2.0));
			podpisy.Add(((!flag4) ? 1 : 0, item12.znak + (flag3 ? "" : (", " + Geo.Hm(item12.pozczas.Value))), new Point(s.X, s.Y + 26.0), flag3 ? "Tekst" : "Mut", 13.0, 46.0));
			Point O(double r, double da)
			{
				return new Point(s.X + r * Math.Sin(a + da), s.Y - r * Math.Cos(a + da));
			}
		}
		foreach (RozkazD ro in D.rozkazy)
		{
			if (ro.lat.HasValue && !ro.odwolany.HasValue && (D.odpowiedzi.Any((OdpD o) =>
			{
				bool flag5 = o.rozkaz == ro.id;
				if (flag5)
				{
					string stan = o.stan;
					bool flag6 = ((stan == "wykonany" || stan == "odmowa") ? true : false);
					flag5 = !flag6;
				}
				return flag5;
			}) || !D.odpowiedzi.Any((OdpD o) => o.rozkaz == ro.id)))
			{
				Romb(Na(ro.lat.Value, ro.lon.Value), (ro.pilnosc == "rutynowy") ? "Bursztyn" : "Czerwony", U.Kod(ro.rodzaj, ro.numer), nowy: false);
			}
		}
		foreach (ZglD zgloszenium in D.zgloszenia)
		{
			if (zgloszenium.stan == "czeka" && zgloszenium.lat.HasValue)
			{
				Point center3 = Na(zgloszenium.lat.Value, zgloszenium.lon.Value);
				d.DrawEllipse(Motyw.B("Tlo0", 0.75), new Pen(Motyw.B((zgloszenium.pilne == 1) ? "Czerwony" : "Swoj"), (Wybrany == zgloszenium.id) ? 4.0 : 2.5)
				{
					DashStyle = new DashStyle(new double[2] { 2.0, 1.4 }, 0.0)
				}, center3, 17.0, 17.0);
				FormattedText formattedText3 = Tk("?", 19.0, Motyw.B((zgloszenium.pilne == 1) ? "Czerwony" : "Swoj"));
				d.DrawText(formattedText3, new Point(center3.X - formattedText3.Width / 2.0, center3.Y - formattedText3.Height / 2.0));
				podpisy.Add((0, zgloszenium.sluzbanazwa + ": " + zgloszenium.Tytul + " (czeka)", new Point(center3.X, center3.Y + 28.0), "Swoj", 13.0, 56.0));
			}
		}
		if (CelRozkazu.HasValue)
		{
			Romb(Na(CelRozkazu.Value.la, CelRozkazu.Value.lo), "Bursztyn", "CEL ROZKAZU", nowy: true);
		}
		if (Znalezione.HasValue)
		{
			Point center4 = Na(Znalezione.Value.la, Znalezione.Value.lo);
			Pen pen = new Pen(Motyw.B("Tlo0", 0.8), 6.0);
			Pen pen2 = new Pen(Motyw.B("Bursztyn"), 2.5);
			Pen[] array = new Pen[2] { pen, pen2 };
			foreach (Pen pen3 in array)
			{
				d.DrawEllipse(null, pen3, center4, 15.0, 15.0);
				(int, int)[] array2 = new (int, int)[4]
				{
					(0, -1),
					(1, 0),
					(0, 1),
					(-1, 0)
				};
				for (int num11 = 0; num11 < array2.Length; num11++)
				{
					var (num12, num13) = array2[num11];
					d.DrawLine(pen3, new Point(center4.X + (double)(num12 * 9), center4.Y + (double)(num13 * 9)), new Point(center4.X + (double)(num12 * 25), center4.Y + (double)(num13 * 25)));
				}
			}
			d.DrawEllipse(Motyw.B("Bursztyn"), null, center4, 3.0, 3.0);
			podpisy.Add((0, Znalezione.Value.n, new Point(center4.X, center4.Y + 38.0), "Bursztyn", 15.0, 76.0));
		}
		foreach (AlarmD item13 in D.alarmy)
		{
			if (!item13.odwolano.HasValue)
			{
				double? lat4 = item13.lat;
				if (lat4.HasValue)
				{
					double valueOrDefault7 = lat4.GetValueOrDefault();
					Point center5 = Na(valueOrDefault7, item13.lon.Value);
					d.DrawEllipse(Motyw.B("Czerwony", 0.25), new Pen(Motyw.B("Czerwony"), 3.0), center5, 30.0, 30.0);
					d.DrawEllipse(null, new Pen(Motyw.B("Czerwony", 0.6), 2.0), center5, 44.0, 44.0);
					podpisy.Add((0, "SOS " + item13.nazwa, new Point(center5.X, center5.Y - 54.0), "Czerwony", 15.0, 0.0));
				}
			}
		}
		Podpisy(d);
		void Romb(Point rp, string rk, string rt, bool nowy)
		{
			StreamGeometry streamGeometry3 = new StreamGeometry();
			using (StreamGeometryContext streamGeometryContext3 = streamGeometry3.Open())
			{
				streamGeometryContext3.BeginFigure(new Point(rp.X, rp.Y - 13.0), isFilled: true, isClosed: true);
				streamGeometryContext3.PolyLineTo(new Point[3]
				{
					new Point(rp.X + 13.0, rp.Y),
					new Point(rp.X, rp.Y + 13.0),
					new Point(rp.X - 13.0, rp.Y)
				}, isStroked: true, isSmoothJoin: false);
			}
			if (nowy)
			{
				d.DrawEllipse(null, new Pen(Motyw.B(rk), 2.0), rp, 24.0, 24.0);
			}
			d.DrawGeometry(Motyw.B(rk), new Pen(Motyw.B("Tlo0"), 2.0), streamGeometry3);
			podpisy.Add(((!nowy) ? 2 : 0, rt, new Point(rp.X, rp.Y + (nowy ? 36.0 : 25.0)), rk, 13.0, 52.0));
		}
	}

	private void Szkicuj(DrawingContext d)
	{
		if (Szkic.Count == 0)
		{
			return;
		}
		List<double[]> list = Szkic.ToList();
		Point? point = mysz;
		if (point.HasValue)
		{
			Point valueOrDefault = point.GetValueOrDefault();
			if (!ciagnie)
			{
				(double, double) tuple = Z(valueOrDefault);
				list.Add(new double[2] { tuple.Item1, tuple.Item2 });
			}
		}
		if (list.Count > 1)
		{
			d.DrawGeometry(Mierzy ? null : Motyw.B("Bursztyn", 0.15), new Pen(Motyw.B("Tlo0", 0.7), 5.0), Wiel(list, !Mierzy));
			d.DrawGeometry(null, new Pen(Motyw.B("Bursztyn"), 2.5)
			{
				DashStyle = new DashStyle(new double[2] { 5.0, 3.0 }, 0.0)
			}, Wiel(list, !Mierzy));
		}
		foreach (double[] item in Szkic)
		{
			d.DrawEllipse(Motyw.B("Bursztyn"), new Pen(Motyw.B("Tlo0"), 1.5), Na(item[0], item[1]), 5.0, 5.0);
		}
	}
}
