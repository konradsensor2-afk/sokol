using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace GForce.Usluga;

public sealed class Siec
{
	private readonly string plik;

	private readonly string pfx;

	private readonly object brama = new object();

	private readonly ConcurrentDictionary<string, (int etap, long czas)> proby = new ConcurrentDictionary<string, (int, long)>();

	private UdpClient ogl;

	public UstSerwera U { get; private set; }

	public X509Certificate2 Certyfikat { get; private set; }

	public string Blad { get; private set; }

	public byte[] Pfx => File.ReadAllBytes(pfx);

	public string Odcisk
	{
		get
		{
			if (Certyfikat != null)
			{
				return B64(SHA256.HashData(Certyfikat.PublicKey.ExportSubjectPublicKeyInfo()));
			}
			return null;
		}
	}

	public bool Czynny => U.Stan == "czynny";

	public Siec(string dane)
	{
		plik = Path.Combine(dane, "klucze", "serwer.json");
		pfx = Path.Combine(dane, "klucze", "siec.pfx");
		U = (File.Exists(plik) ? JsonSerializer.Deserialize<UstSerwera>(File.ReadAllText(plik)) : new UstSerwera());
		if (!U.Siec)
		{
			return;
		}
		try
		{
			Certyfikat = (File.Exists(pfx) ? Wczytaj(File.ReadAllBytes(pfx)) : Nowy());
		}
		catch (CryptographicException ex)
		{
			Blad = "Nie udało się przygotować szyfrowania: " + ex.Message;
			Log.Pisz("BŁĄD sieci: " + Blad);
		}
	}

	public void Proba(string ip, int etap)
	{
		if (ip == "127.0.0.1" || ip == null)
		{
			return;
		}
		long num = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		bool num2 = !proby.TryGetValue(ip, out (int, long) value) || value.Item1 != etap || num - value.Item2 > 600000;
		proby[ip] = (etap, num);
		if (num2 && etap < 3)
		{
			Log.Pisz("Sieć: " + ip + ", " + Etap(etap));
		}
		if (proby.Count <= 200)
		{
			return;
		}
		foreach (KeyValuePair<string, (int, long)> item in proby.OrderBy((KeyValuePair<string, (int etap, long czas)> x) => x.Value.czas).Take(100))
		{
			proby.TryRemove(item.Key, out (int, long) _);
		}
	}

	private static string Etap(int e)
	{
		return e switch
		{
			0 => "szuka sztabu", 
			1 => "połączenie bez szyfrowania", 
			2 => "szyfrowanie gotowe", 
			_ => "połączony", 
		};
	}

	public object Proby()
	{
		return proby.OrderByDescending((KeyValuePair<string, (int etap, long czas)> x) => x.Value.czas).Take(8).Select((KeyValuePair<string, (int etap, long czas)> x) =>
		{
			KeyValuePair<string, (int, long)> keyValuePair = x;
			string key = keyValuePair.Key;
			keyValuePair = x;
			int item = keyValuePair.Value.Item1;
			keyValuePair = x;
			string opis = Etap(keyValuePair.Value.Item1);
			keyValuePair = x;
			return new
			{
				ip = key,
				etap = item,
				opis = opis,
				czas = keyValuePair.Value.Item2
			};
		})
			.ToList();
	}

	public async Task Sprawdz()
	{
		if (Certyfikat == null)
		{
			return;
		}
		string opis = null;
		X509KeyStorageFlags[] array = new X509KeyStorageFlags[4]
		{
			X509KeyStorageFlags.DefaultKeySet,
			X509KeyStorageFlags.MachineKeySet,
			X509KeyStorageFlags.MachineKeySet | X509KeyStorageFlags.PersistKeySet,
			X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.PersistKeySet
		};
		X509KeyStorageFlags[] array2 = array;
		foreach (X509KeyStorageFlags x509KeyStorageFlags in array2)
		{
			if (opis != null)
			{
				try
				{
					Certyfikat = X509CertificateLoader.LoadPkcs12(File.ReadAllBytes(pfx), null, X509KeyStorageFlags.Exportable | x509KeyStorageFlags);
				}
				catch (CryptographicException)
				{
					continue;
				}
			}
			try
			{
				using HttpClient h = Klient(Odcisk, 8);
				using (await h.GetAsync($"https://127.0.0.1:{U.Port}/t/ping"))
				{
					Blad = null;
					Log.Pisz("Sieć gotowa: szyfrowane połączenie działa" + ((opis == null) ? "" : " po zmianie sposobu wczytania klucza"));
					return;
				}
			}
			catch (Exception ex2) when (((ex2 is HttpRequestException || ex2 is TaskCanceledException) ? 1 : 0) != 0)
			{
				_ = ex2.InnerException;
				opis = ex2.Message;
				Log.Pisz("BŁĄD szyfrowania: " + opis);
				if (!OperatingSystem.IsWindows())
				{
					break;
				}
			}
		}
		Blad = "Szyfrowane połączenie nie działa: " + opis;
	}

	private static X509Certificate2 Wczytaj(byte[] b)
	{
		try
		{
			return X509CertificateLoader.LoadPkcs12(b, null, X509KeyStorageFlags.Exportable);
		}
		catch (CryptographicException) when (OperatingSystem.IsWindows())
		{
			return X509CertificateLoader.LoadPkcs12(b, null, X509KeyStorageFlags.MachineKeySet | X509KeyStorageFlags.Exportable);
		}
	}

	private X509Certificate2 Nowy()
	{
		using RSA key = RSA.Create(3072);
		using X509Certificate2 x509Certificate = new CertificateRequest("CN=SOKOL G-Force", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
		{
			CertificateExtensions = { (X509Extension)new X509BasicConstraintsExtension(certificateAuthority: false, hasPathLengthConstraint: false, 0, critical: true) }
		}.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2.0), DateTimeOffset.UtcNow.AddYears(25));
		byte[] array = x509Certificate.Export(X509ContentType.Pfx);
		File.WriteAllBytes(pfx, array);
		return Wczytaj(array);
	}

	public void Zablokuj(string powod)
	{
		Blad = powod;
		Certyfikat = null;
	}

	public void Przejmij(byte[] b)
	{
		X509Certificate2 certyfikat = Wczytaj(b);
		File.WriteAllBytes(pfx, b);
		Certyfikat = certyfikat;
	}

	public void Zapisz(Action<UstSerwera> z)
	{
		lock (brama)
		{
			z(U);
			File.WriteAllText(plik + ".tmp", JsonSerializer.Serialize(U));
			File.Move(plik + ".tmp", plik, overwrite: true);
		}
	}

	public static string B64(byte[] b)
	{
		return Convert.ToBase64String(b).Replace('+', '-').Replace('/', '_')
			.TrimEnd('=');
	}

	public static byte[] Z64(string s)
	{
		s = s.Replace('-', '+').Replace('_', '/');
		return Convert.FromBase64String(s + new string('=', (4 - s.Length % 4) % 4));
	}

	private static bool Wirtualna(NetworkInterface n)
	{
		string o = n.Description + " " + n.Name;
		return new string[7] { "Hyper-V", "vEthernet", "VirtualBox", "VMware", "WSL", "Npcap", "Bluetooth" }.Any((string x) => o.Contains(x, StringComparison.OrdinalIgnoreCase));
	}

	public List<string> Adresy()
	{
		List<string> list = new List<string>();
		foreach (string item in U.Adresy)
		{
			list.Add("https://" + (item.Contains(':') ? item : (item + ":" + U.Port)));
		}
		try
		{
			foreach (NetworkInterface item2 in from n in NetworkInterface.GetAllNetworkInterfaces()
				where n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && !Wirtualna(n)
				orderby (n.GetIPProperties().GatewayAddresses.Count <= 0) ? 1 : 0
				select n)
			{
				foreach (UnicastIPAddressInformation item3 in item2.GetIPProperties().UnicastAddresses.Where((UnicastIPAddressInformation a) => a.Address.AddressFamily == AddressFamily.InterNetwork && !a.Address.ToString().StartsWith("169.254.")))
				{
					list.Add($"https://{item3.Address}:{U.Port}");
				}
			}
		}
		catch (NetworkInformationException)
		{
		}
		return list.Distinct().Take(6).ToList();
	}

	public IEnumerable<string> Wszystkie()
	{
		return Adresy().Concat((U.Rola == "glowny") ? U.ZapasAdresy : U.GlownyAdresy).Distinct();
	}

	public static string Numer(string odcisk)
	{
		if (odcisk == null)
		{
			return null;
		}
		uint num = BinaryPrimitives.ReadUInt32BigEndian(SHA256.HashData(Encoding.ASCII.GetBytes(odcisk))) % 1000000;
		return $"{num / 1000:000} {num % 1000:000}";
	}

	public static bool Prywatny(IPAddress a)
	{
		a = a.MapToIPv4();
		byte[] addressBytes = a.GetAddressBytes();
		if (!IPAddress.IsLoopback(a) && addressBytes[0] != 10 && (addressBytes[0] != 192 || addressBytes[1] != 168))
		{
			if (addressBytes[0] == 172)
			{
				byte b = addressBytes[1];
				if (b >= 16 && b < 32)
				{
					goto IL_0079;
				}
			}
			if (addressBytes[0] == 100)
			{
				byte b2 = addressBytes[1];
				if (b2 >= 64 && b2 < 128)
				{
					goto IL_0079;
				}
			}
			if (addressBytes[0] == 169)
			{
				return addressBytes[1] == 254;
			}
			return false;
		}
		goto IL_0079;
		IL_0079:
		return true;
	}

	public void Oglaszaj(Func<string> nazwa)
	{
		if (Certyfikat == null)
		{
			return;
		}
		UdpClient u;
		try
		{
			u = new UdpClient(new IPEndPoint(IPAddress.Any, U.Port + 1));
		}
		catch (SocketException ex)
		{
			Log.Pisz("Wyszukiwanie w sieci nie działa: " + ex.Message);
			return;
		}
		ogl = u;
		Task.Run(async () =>
		{
			while (ogl != null)
			{
				try
				{
					UdpReceiveResult udpReceiveResult = await u.ReceiveAsync();
					if (udpReceiveResult.Buffer.Length == 6 && !(Encoding.ASCII.GetString(udpReceiveResult.Buffer) != "SGF1?\n") && Prywatny(udpReceiveResult.RemoteEndPoint.Address) && Czynny)
					{
						string text = nazwa();
						if (text != null)
						{
							Proba(udpReceiveResult.RemoteEndPoint.Address.ToString(), 0);
							byte[] array = JsonSerializer.SerializeToUtf8Bytes(new
							{
								sgf = 1,
								n = text,
								a = from x in Adresy()
									select new
									{
										u = x
									},
								p = Odcisk
							});
							await u.SendAsync(array, udpReceiveResult.RemoteEndPoint);
						}
					}
				}
				catch (ObjectDisposedException)
				{
					break;
				}
				catch (Exception ex3) when (((ex3 is SocketException || ex3 is InvalidOperationException) ? 1 : 0) != 0)
				{
					await Task.Delay(50);
				}
				catch (Exception ex4)
				{
					Log.Pisz("BŁĄD wyszukiwania: " + ex4.Message);
					await Task.Delay(1000);
				}
			}
		});
	}

	public void Zamknij()
	{
		UdpClient udpClient = ogl;
		ogl = null;
		udpClient?.Dispose();
	}

	public static HttpClient Klient(string odcisk, int sek = 15)
	{
		return new HttpClient(new SocketsHttpHandler
		{
			UseProxy = false,
			ConnectTimeout = TimeSpan.FromSeconds(5L),
			SslOptions = 
			{
				RemoteCertificateValidationCallback = (object _, X509Certificate? c, X509Chain? _, SslPolicyErrors _) => c is X509Certificate2 x509Certificate && CryptographicOperations.FixedTimeEquals(Z64(odcisk), SHA256.HashData(x509Certificate.PublicKey.ExportSubjectPublicKeyInfo()))
			}
		})
		{
			Timeout = TimeSpan.FromSeconds(sek)
		};
	}
}
