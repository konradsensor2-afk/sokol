using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GForce.Wspolne;

namespace GForce;

public static class Klient
{
	public sealed class Lacze
	{
		public List<string> Adresy { get; set; } = new List<string>();

		public string Odcisk { get; set; }

		public string Zaproszenie { get; set; }
	}

	public sealed record Znaleziony(string Nazwa, List<string> Adresy, string Odcisk)
	{
		public string Numer => NumerSztabu(Odcisk);
	}

	public static readonly JsonSerializerOptions J = new JsonSerializerOptions(JsonSerializerDefaults.Web);

	public static int Port = 5190;

	public static string KatDanych = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SOKOL G-Force");

	public static string KatUzytkownika = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SOKOL G-Force");

	private static readonly HttpClient H = new HttpClient(new SocketsHttpHandler
	{
		UseProxy = false,
		UseCookies = false
	})
	{
		Timeout = TimeSpan.FromSeconds(20L)
	};

	public static string Token;

	public static string Rola = "glowny";

	private static Lacze lacze;

	private static HttpClient zd;

	private static string zdOdcisk;

	private static int ktory = -1;

	private static readonly string Brak = "Brak połączenia z serwerem.";

	private static readonly Dictionary<string, BitmapSource> foty = new Dictionary<string, BitmapSource>();

	private static readonly Dictionary<string, Action> trwa = new Dictionary<string, Action>();

	private static string PlikLacza => Path.Combine(KatUzytkownika, "serwery.json");

	public static Lacze Zdalny
	{
		get
		{
			if (lacze == null)
			{
				try
				{
					lacze = (File.Exists(PlikLacza) ? JsonSerializer.Deserialize<Lacze>(File.ReadAllText(PlikLacza)) : new Lacze());
				}
				catch (Exception ex) when (((ex is IOException || ex is JsonException) ? 1 : 0) != 0)
				{
					lacze = new Lacze();
				}
			}
			return lacze;
		}
	}

	public static bool MaLokalny => Rola != "sztabowiec";

	public static bool Polaczony
	{
		get
		{
			if (!MaLokalny)
			{
				return Zdalny.Adresy.Count > 0;
			}
			return true;
		}
	}

	public static bool Zdalnie => ktory >= 0;

	public static string Gdzie
	{
		get
		{
			if (ktory >= 0)
			{
				if (ktory >= Zdalny.Adresy.Count)
				{
					return "?";
				}
				return Zdalny.Adresy[ktory].Replace("https://", "");
			}
			return "ten komputer";
		}
	}

	public static string Urzadzenie
	{
		get
		{
			string path = Path.Combine(KatUzytkownika, "urzadzenie.txt");
			try
			{
				if (File.Exists(path))
				{
					string text = File.ReadAllText(path).Trim();
					if (text != null && text.Length >= 8)
					{
						return text;
					}
				}
				Directory.CreateDirectory(KatUzytkownika);
				string text2 = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
				File.WriteAllText(path, text2);
				return text2;
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
			{
				return "bez-zapisu-" + Environment.UserName.GetHashCode().ToString("x8");
			}
		}
	}

	private static void ZapiszLacze()
	{
		try
		{
			Directory.CreateDirectory(KatUzytkownika);
			File.WriteAllText(PlikLacza, JsonSerializer.Serialize(Zdalny));
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			App.Zapisz(ex);
		}
	}

	public static void UstawKod(string kod)
	{
		kod = string.Concat((kod ?? "").Where((char c) => !char.IsWhiteSpace(c)));
		try
		{
			if (!kod.StartsWith("SGF1."))
			{
				throw new FormatException();
			}
			string text = kod;
			string text2 = text.Substring(5, text.Length - 5).Replace('-', '+').Replace('_', '/');
			JsonElement jsonElement = JsonSerializer.Deserialize<JsonElement>(Convert.FromBase64String(text2 + new string('=', (4 - text2.Length % 4) % 4)));
			List<string> list = (from x in jsonElement.GetProperty("a").EnumerateArray().Select((JsonElement x) =>
				{
					JsonElement jsonElement2 = x;
					return jsonElement2.GetProperty("u").GetString();
				})
				where x.StartsWith("https://")
				select x).ToList();
			if (list.Count == 0)
			{
				throw new FormatException();
			}
			lacze = new Lacze
			{
				Adresy = list,
				Odcisk = jsonElement.GetProperty("p").GetString(),
				Zaproszenie = jsonElement.GetProperty("k").GetString()
			};
			ktory = (MaLokalny ? (-1) : 0);
		}
		catch (Exception ex) when (((ex is FormatException || ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			throw new BladApi(400, "To nie jest kod zaproszenia. Skopiuj go w całości, zaczyna się od SGF1.");
		}
	}

	public static string NumerSztabu(string odcisk)
	{
		if (odcisk == null)
		{
			return "?";
		}
		uint num = BinaryPrimitives.ReadUInt32BigEndian(SHA256.HashData(Encoding.ASCII.GetBytes(odcisk))) % 1000000;
		return $"{num / 1000:000} {num % 1000:000}";
	}

	public static async Task<List<Znaleziony>> Szukaj(string adres = null)
	{
		List<Znaleziony> w = new List<Znaleziony>();
		List<UdpClient> gn = new List<UdpClient>();
		Gniazdo(IPAddress.Any);
		HashSet<IPAddress> cele = new HashSet<IPAddress>();
		byte[] py = "SGF1?\n"u8.ToArray();
		if (adres != null)
		{
			string hostNameOrAddress = adres.Trim().Replace("https://", "").Split(':', '/')[0];
			try
			{
				IPAddress[] array = await Dns.GetHostAddressesAsync(hostNameOrAddress);
				foreach (IPAddress iPAddress in array)
				{
					if (iPAddress.AddressFamily == AddressFamily.InterNetwork)
					{
						cele.Add(iPAddress);
					}
				}
			}
			catch (Exception ex) when (((ex is SocketException || ex is ArgumentException) ? 1 : 0) != 0)
			{
				throw new BladApi(400, "Nie znam takiego adresu.");
			}
		}
		else
		{
			cele.Add(IPAddress.Broadcast);
			try
			{
				NetworkInterface[] allNetworkInterfaces = NetworkInterface.GetAllNetworkInterfaces();
				foreach (NetworkInterface networkInterface in allNetworkInterfaces)
				{
					if (networkInterface.OperationalStatus != OperationalStatus.Up)
					{
						continue;
					}
					foreach (UnicastIPAddressInformation unicastAddress in networkInterface.GetIPProperties().UnicastAddresses)
					{
						if (unicastAddress.Address.AddressFamily != AddressFamily.InterNetwork)
						{
							continue;
						}
						IPAddress iPv4Mask = unicastAddress.IPv4Mask;
						if (iPv4Mask != null)
						{
							Gniazdo(unicastAddress.Address);
							byte[] addressBytes = unicastAddress.Address.GetAddressBytes();
							byte[] mb = iPv4Mask.GetAddressBytes();
							cele.Add(new IPAddress(addressBytes.Select((byte x, int num4) => (byte)(x | ~mb[num4])).ToArray()));
						}
					}
				}
			}
			catch (NetworkInformationException)
			{
			}
			try
			{
				IPAddress[] array = await Dns.GetHostAddressesAsync(Dns.GetHostName());
				foreach (IPAddress iPAddress2 in array)
				{
					if (iPAddress2.AddressFamily == AddressFamily.InterNetwork)
					{
						Gniazdo(iPAddress2);
					}
				}
			}
			catch (SocketException)
			{
			}
		}
		DateTime kon = DateTime.UtcNow.AddMilliseconds(2400.0);
		Task<UdpReceiveResult>[] od = new Task<UdpReceiveResult>[gn.Count];
		try
		{
			int proba = 0;
			while (DateTime.UtcNow < kon)
			{
				if (proba % 3 == 0)
				{
					foreach (UdpClient u in gn)
					{
						foreach (IPAddress item in cele)
						{
							try
							{
								await u.SendAsync(py, new IPEndPoint(item, 5192));
							}
							catch (SocketException)
							{
							}
						}
					}
				}
				Task<UdpReceiveResult>[] array2;
				int num2;
				for (int num = 0; num < od.Length; num++)
				{
					array2 = od;
					num2 = num;
					if (array2[num2] == null)
					{
						array2[num2] = gn[num].ReceiveAsync();
					}
				}
				Task[] array3 = od;
				array2 = od;
				num2 = 0;
				Task[] array4 = new Task[1 + array2.Length];
				Task<UdpReceiveResult>[] array5 = array2;
				foreach (Task<UdpReceiveResult> task in array5)
				{
					array4[num2] = task;
					num2++;
				}
				array4[num2] = Task.Delay(300);
				Task[] array6 = array3;
				int ktoryU = Array.IndexOf(array6, await Task.WhenAny(new ReadOnlySpan<Task>(array4)));
				if (ktoryU >= 0)
				{
					try
					{
						UdpReceiveResult udpReceiveResult = await od[ktoryU];
						JsonElement jsonElement = JsonSerializer.Deserialize<JsonElement>(udpReceiveResult.Buffer);
						string o = jsonElement.GetProperty("p").GetString();
						string pierwszy = $"https://{udpReceiveResult.RemoteEndPoint.Address}:5191";
						if (w.All((Znaleziony x) => x.Odcisk != o))
						{
							string nazwa = jsonElement.GetProperty("n").GetString();
							List<string> list = new List<string>();
							list.Add(pierwszy);
							list.AddRange(from x in jsonElement.GetProperty("a").EnumerateArray().Select((JsonElement x) =>
								{
									JsonElement jsonElement2 = x;
									return jsonElement2.GetProperty("u").GetString();
								})
								where x != pierwszy && x.StartsWith("https://")
								select x);
							w.Add(new Znaleziony(nazwa, list, o));
						}
						if (adres != null)
						{
							break;
						}
					}
					catch (Exception ex5) when (((ex5 is SocketException || ex5 is JsonException || ex5 is KeyNotFoundException || ex5 is InvalidOperationException) ? 1 : 0) != 0)
					{
					}
					od[ktoryU] = null;
				}
				proba++;
			}
		}
		finally
		{
			foreach (UdpClient item2 in gn)
			{
				item2.Dispose();
			}
			Task<UdpReceiveResult>[] array7 = od;
			for (int num3 = 0; num3 < array7.Length; num3++)
			{
				array7[num3]?.ContinueWith((Task<UdpReceiveResult> x) => x.Exception, TaskContinuationOptions.OnlyOnFaulted);
			}
		}
		return w;
		void Gniazdo(IPAddress a)
		{
			if (gn.Any((UdpClient g) => ((IPEndPoint)g.Client.LocalEndPoint).Address.Equals(a)))
			{
				return;
			}
			try
			{
				gn.Add(new UdpClient(new IPEndPoint(a, 0))
				{
					EnableBroadcast = true
				});
			}
			catch (SocketException)
			{
			}
		}
	}

	public static void UstawSztab(Znaleziony z)
	{
		lacze = new Lacze
		{
			Adresy = z.Adresy,
			Odcisk = z.Odcisk
		};
		ktory = 0;
	}

	public static void Zapamietaj()
	{
		ZapiszLacze();
	}

	public static void UstawLacze(List<string> a, string odcisk)
	{
		if (!(Zdalny.Odcisk == odcisk) || Zdalny.Adresy.Count <= 0)
		{
			lacze = new Lacze
			{
				Adresy = a,
				Odcisk = odcisk
			};
			ZapiszLacze();
		}
	}

	public static void ZapomnijLacze()
	{
		lacze = new Lacze();
		ktory = -1;
		ZapiszLacze();
	}

	private static void Ucz(Dane d)
	{
		if (d.odcisk == null)
		{
			return;
		}
		List<string> serwery = d.serwery;
		if (serwery != null && serwery.Count > 0 && (Zdalny.Odcisk == null || !(Zdalny.Odcisk != d.odcisk) || !Zdalnie) && (!(Zdalny.Odcisk == d.odcisk) || !Zdalny.Adresy.SequenceEqual(d.serwery)))
		{
			string text = (Zdalnie ? Zdalny.Adresy[ktory] : null);
			Zdalny.Odcisk = d.odcisk;
			Lacze zdalny = Zdalny;
			List<string> list;
			if (text != null && !d.serwery.Contains(text))
			{
				serwery = d.serwery;
				int num = 1 + serwery.Count;
				list = new List<string>(num);
				CollectionsMarshal.SetCount(list, num);
				Span<string> span = CollectionsMarshal.AsSpan(list);
				int num2 = 0;
				Span<string> span2 = CollectionsMarshal.AsSpan(serwery);
				span2.CopyTo(span.Slice(num2, span2.Length));
				num2 += span2.Length;
				span[num2] = text;
			}
			else
			{
				list = d.serwery;
			}
			zdalny.Adresy = list;
			if (text != null)
			{
				ktory = Zdalny.Adresy.IndexOf(text);
			}
			ZapiszLacze();
		}
	}

	private static HttpClient Zd()
	{
		if (zd != null && zdOdcisk == Zdalny.Odcisk)
		{
			return zd;
		}
		zdOdcisk = Zdalny.Odcisk;
		byte[] od = Z64(zdOdcisk);
		HttpClient result = new HttpClient(new SocketsHttpHandler
		{
			UseProxy = false,
			UseCookies = false,
			ConnectTimeout = TimeSpan.FromSeconds(4L),
			SslOptions = 
			{
				RemoteCertificateValidationCallback = (object _, X509Certificate? c, X509Chain? _, SslPolicyErrors _) => c is X509Certificate2 x509Certificate && CryptographicOperations.FixedTimeEquals(od, SHA256.HashData(x509Certificate.PublicKey.ExportSubjectPublicKeyInfo()))
			}
		})
		{
			Timeout = TimeSpan.FromSeconds(25L)
		};
		zd = result;
		return result;
	}

	private static byte[] Z64(string s)
	{
		s = s.Replace('-', '+').Replace('_', '/');
		return Convert.FromBase64String(s + new string('=', (4 - s.Length % 4) % 4));
	}

	private static bool Zly(HttpRequestException x)
	{
		if ((uint)(x.HttpRequestError - 1) <= 2u)
		{
			return true;
		}
		return false;
	}

	private static async Task<(int kod, byte[] b)> Slij(string p, byte[] cialo, bool lokalnie = false)
	{
		List<int> list = new List<int>();
		if (lokalnie)
		{
			list.Add(-1);
		}
		else
		{
			list.Add(ktory);
			if (MaLokalny && ktory != -1)
			{
				list.Add(-1);
			}
			if (Zdalny.Odcisk != null)
			{
				for (int i = 0; i < Zdalny.Adresy.Count; i++)
				{
					if (i != ktory)
					{
						list.Add(i);
					}
				}
			}
			if (!MaLokalny)
			{
				list.Remove(-1);
			}
		}
		(int, byte[])? nieczynny = null;
		foreach (int i2 in list)
		{
			if (i2 >= Zdalny.Adresy.Count)
			{
				continue;
			}
			using HttpRequestMessage r = new HttpRequestMessage((cialo == null) ? HttpMethod.Get : HttpMethod.Post, ((i2 < 0) ? $"http://127.0.0.1:{Port}" : Zdalny.Adresy[i2]) + "/api/" + p);
			r.Headers.Add("X-Sokol-GForce", "1");
			if (Token != null)
			{
				r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
			}
			if (cialo != null)
			{
				ByteArrayContent byteArrayContent = new ByteArrayContent(cialo);
				byteArrayContent.Headers.ContentType = new MediaTypeHeaderValue("application/json");
				r.Content = byteArrayContent;
			}
			try
			{
				using HttpResponseMessage q = await ((i2 < 0) ? H : Zd()).SendAsync(r);
				byte[] item = await q.Content.ReadAsByteArrayAsync();
				if (q.StatusCode == HttpStatusCode.ServiceUnavailable && !lokalnie)
				{
					nieczynny = (503, item);
					continue;
				}
				if (!lokalnie)
				{
					ktory = i2;
				}
				return (kod: (int)q.StatusCode, b: item);
			}
			catch (HttpRequestException x) when (cialo == null || Zly(x))
			{
				goto end_IL_0157;
			}
			catch (TaskCanceledException) when (cialo == null)
			{
				goto end_IL_0157;
			}
			end_IL_0157:;
		}
		return nieczynny ?? throw new HttpRequestException("brak serwera");
	}

	public static Task<JsonElement> Api(string p, object d = null)
	{
		return Zad(p, d, lokalnie: false);
	}

	public static Task<JsonElement> Lokalnie(string p, object d = null)
	{
		return Zad(p, d, lokalnie: true);
	}

	private static async Task<JsonElement> Zad(string p, object d, bool lokalnie)
	{
		try
		{
			var (num, array) = await Slij(p, (d == null) ? null : JsonSerializer.SerializeToUtf8Bytes(d, d.GetType()), lokalnie);
			using JsonDocument jsonDocument = JsonDocument.Parse((ReadOnlyMemory<byte>)((array.Length == 0) ? "{}"u8.ToArray() : array), default(JsonDocumentOptions));
			JsonElement result = jsonDocument.RootElement.Clone();
			if (num >= 200 && num < 300)
			{
				return result;
			}
			JsonElement value;
			JsonElement value2;
			throw new BladApi(num, result.TryGetProperty("blad", out value) ? value.GetString() : "Błąd serwera", result.TryGetProperty("szczegoly", out value2) ? value2 : default(JsonElement));
		}
		catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException) ? 1 : 0) != 0)
		{
			throw new BladApi(0, MaLokalny ? (Brak + " Sprawdź zakładkę Łączność.") : (Brak + " Sprawdź sieć i czy komputer z serwerem jest włączony."));
		}
	}

	public static async Task<byte[]> Plik(string id)
	{
		try
		{
			var (num, result) = await Slij("plik/" + id, null);
			if (num != 200)
			{
				throw new BladApi(num, "Nie ma tego pliku.");
			}
			return result;
		}
		catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException) ? 1 : 0) != 0)
		{
			throw new BladApi(0, Brak);
		}
	}

	public static async Task<Dane> PobierzDane(long od)
	{
		Dane dane = (await Api("dane?od=" + od)).Deserialize<Dane>(J);
		if (!dane.bezzmian)
		{
			Ucz(dane);
		}
		return dane;
	}

	public static async Task<StanUslugi> Stan(bool lokalnie = false)
	{
		string n = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
		StanUslugi s = null;
		BladApi bl = null;
		if (MaLokalny)
		{
			try
			{
				s = (await Lokalnie("stan?proba=" + n)).Deserialize<StanUslugi>(J);
				string path = Path.Combine(KatDanych, "usluga.pub");
				if (File.Exists(path))
				{
					using Podpis podpis = Podpis.Publiczny(File.ReadAllText(path));
					if (!podpis.Sprawdz(Encoding.UTF8.GetBytes(n), Convert.FromBase64String(s.podpis ?? "")))
					{
						throw new BladApi(1, "Na porcie serwera odpowiada inny program. Nie wpisuj hasła. Uruchom ponownie komputer albo napraw instalację.");
					}
				}
			}
			catch (BladApi bladApi) when (bladApi.Kod == 0)
			{
				bl = bladApi;
			}
		}
		if ((s?.prowadzi ?? false) | lokalnie)
		{
			ktory = ((s != null) ? (-1) : ktory);
			return s ?? throw bl;
		}
		if (Zdalny.Odcisk == null)
		{
			return s ?? throw bl ?? new BladApi(0, "Program nie jest jeszcze połączony ze sztabem.");
		}
		foreach (int i in from num in Enumerable.Range(0, Zdalny.Adresy.Count)
			orderby (num != ktory) ? 1 : 0
			select num)
		{
			try
			{
				using HttpRequestMessage r = new HttpRequestMessage(HttpMethod.Get, Zdalny.Adresy[i] + "/api/stan");
				r.Headers.Add("X-Sokol-GForce", "1");
				using HttpResponseMessage q = await Zd().SendAsync(r);
				StanUslugi stanUslugi = JsonSerializer.Deserialize<StanUslugi>(await q.Content.ReadAsByteArrayAsync(), J);
				if (stanUslugi.prowadzi)
				{
					ktory = i;
					return stanUslugi;
				}
			}
			catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException) ? 1 : 0) != 0)
			{
			}
		}
		return s ?? throw bl ?? new BladApi(0, "Serwer sztabu nie odpowiada. Sprawdź, czy jest włączony i czy ten komputer jest w tej samej sieci.");
	}

	public static BitmapSource Foto(Osoba o, Action gotowe)
	{
		if (o == null || o.mafoto != 1)
		{
			return null;
		}
		string k = o.id + ":" + o.fotowersja;
		if (foty.TryGetValue(k, out var value))
		{
			return value;
		}
		if (trwa.ContainsKey(k))
		{
			Dictionary<string, Action> dictionary = trwa;
			string key = k;
			dictionary[key] = (Action)Delegate.Combine(dictionary[key], gotowe);
		}
		else
		{
			trwa[k] = gotowe;
			Pobierz();
		}
		return null;
		async Task Pobierz()
		{
			try
			{
				var (num, b) = await Slij("foto/" + o.id, null);
				if (num == 200)
				{
					foty[k] = Obraz(b);
					trwa.Remove(k, out var value2);
					value2?.Invoke();
				}
			}
			catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException || ex is NotSupportedException || ex is IOException) ? 1 : 0) != 0)
			{
			}
			finally
			{
				trwa.Remove(k);
			}
		}
	}

	public static BitmapSource Obraz(byte[] b)
	{
		BitmapImage bitmapImage = new BitmapImage();
		bitmapImage.BeginInit();
		bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
		bitmapImage.StreamSource = new MemoryStream(b);
		bitmapImage.EndInit();
		bitmapImage.Freeze();
		return bitmapImage;
	}

	public static byte[] Przytnij(string plik)
	{
		BitmapSource bitmapSource = Obraz(File.ReadAllBytes(plik));
		int num = Math.Min(bitmapSource.PixelWidth, bitmapSource.PixelHeight);
		CroppedBitmap croppedBitmap = new CroppedBitmap(bitmapSource, new Int32Rect((bitmapSource.PixelWidth - num) / 2, (int)((double)(bitmapSource.PixelHeight - num) * 0.3), num, num));
		double num2 = Math.Min(1.0, 512.0 / (double)num);
		BitmapSource source = ((num2 < 1.0) ? ((BitmapSource)new TransformedBitmap(croppedBitmap, new ScaleTransform(num2, num2))) : ((BitmapSource)croppedBitmap));
		int num3 = 90;
		while (true)
		{
			JpegBitmapEncoder jpegBitmapEncoder = new JpegBitmapEncoder
			{
				QualityLevel = num3
			};
			jpegBitmapEncoder.Frames.Add(BitmapFrame.Create(source));
			using (MemoryStream memoryStream = new MemoryStream())
			{
				jpegBitmapEncoder.Save(memoryStream);
				if (memoryStream.Length < 380000 || num3 < 40)
				{
					return memoryStream.ToArray();
				}
			}
			num3 -= 12;
		}
	}
}
