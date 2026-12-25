using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace GForce.Usluga;

[SupportedOSPlatform("windows")]
public static class Instalacja
{
	public const string Nazwa = "SOKOLGForce";

	public const string Konto = "NT SERVICE\\SOKOLGForce";

	private const int Zatrzymana = 1;

	private const int Zatrzymuje = 3;

	private const int Pracuje = 4;

	private static bool Jest => NaUsludze(delegate
	{
	});

	[DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern nint OpenSCManagerW(string m, string d, uint a);

	[DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern nint CreateServiceW(nint m, string n, string d, uint a, uint t, uint s, uint e, string p, string g, nint tag, string dep, string u, string h);

	[DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern nint OpenServiceW(nint m, string n, uint a);

	[DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool ChangeServiceConfigW(nint s, uint t, uint st, uint e, string p, string g, nint tag, string dep, string u, string h, string d);

	[DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool ChangeServiceConfig2W(nint s, uint l, nint i);

	[DllImport("advapi32", SetLastError = true)]
	private static extern bool DeleteService(nint s);

	[DllImport("advapi32")]
	private static extern bool CloseServiceHandle(nint h);

	public static int Wykonaj(string krok, string dane, int port, List<string> arg)
	{
		Console.OutputEncoding = Encoding.UTF8;
		try
		{
			switch (krok)
			{
			case "port":
				Port(port);
				Port(5191);
				break;
			case "rola":
				Rola(dane, arg);
				break;
			case "zapora":
				Zapora(wlacz: true);
				break;
			case "zatrzymaj":
				Zatrzymaj();
				break;
			case "przygotuj":
				Przygotuj(dane);
				break;
			case "usluga":
				Zainstaluj(dane, port);
				break;
			case "start":
				try
				{
					Zapora(wlacz: true);
				}
				catch (Exception ex)
				{
					Pisz(dane, "zapora", "BŁĄD " + ex.Message);
				}
				Uruchom(port);
				break;
			case "cofnij":
				Cofnij(dane);
				break;
			case "usun":
				Usun();
				Zapora(wlacz: false);
				break;
			case "usundane":
				UsunDane(dane);
				break;
			default:
				throw new InvalidOperationException("Nieznany krok: " + krok);
			case "sprawdz":
				break;
			}
			Pisz(dane, krok, "OK");
			Komunikat(arg, "OK");
			return 0;
		}
		catch (Exception ex2)
		{
			Pisz(dane, krok, "BŁĄD " + ex2);
			string text = ((ex2 is Win32Exception ex3) ? $"{ex3.Message} (kod {ex3.NativeErrorCode})" : ex2.Message);
			Console.WriteLine(text);
			Komunikat(arg, text);
			return 1;
		}
	}

	private static void Komunikat(List<string> a, string t)
	{
		int num = a.IndexOf("--komunikat");
		if (num >= 0 && num + 1 < a.Count)
		{
			File.WriteAllText(a[num + 1], t.ReplaceLineEndings(" "), Encoding.Unicode);
		}
	}

	private static void Pisz(string dane, string krok, string t)
	{
		if (krok == "usundane")
		{
			return;
		}
		try
		{
			string text = Path.Combine(dane, "dziennik");
			Directory.CreateDirectory(text);
			File.AppendAllText(Path.Combine(text, "instalator.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {krok}: {t}{Environment.NewLine}");
		}
		catch
		{
		}
	}

	[DllImport("advapi32.dll", SetLastError = true)]
	private static extern bool QueryServiceStatus(nint s, [Out] int[] stan);

	[DllImport("advapi32.dll", SetLastError = true)]
	private static extern bool ControlService(nint s, int co, [Out] int[] stan);

	[DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool StartServiceW(nint s, int ile, nint arg);

	private static bool NaUsludze(Action<nint> co)
	{
		nint num = OpenSCManagerW(null, null, 1u);
		if (num == IntPtr.Zero)
		{
			throw new Win32Exception();
		}
		try
		{
			nint num2 = OpenServiceW(num, "SOKOLGForce", 52u);
			if (num2 == IntPtr.Zero)
			{
				int lastWin32Error = Marshal.GetLastWin32Error();
				if (lastWin32Error == 1060)
				{
					return false;
				}
				throw new Win32Exception(lastWin32Error);
			}
			try
			{
				co(num2);
				return true;
			}
			finally
			{
				CloseServiceHandle(num2);
			}
		}
		finally
		{
			CloseServiceHandle(num);
		}
	}

	private static int StanU(nint s)
	{
		int[] array = new int[7];
		if (!QueryServiceStatus(s, array))
		{
			throw new Win32Exception();
		}
		return array[1];
	}

	private static bool Czekaj(nint s, int stan, int sek)
	{
		for (int i = 0; i < sek * 4; i++)
		{
			if (StanU(s) == stan)
			{
				return true;
			}
			Thread.Sleep(250);
		}
		return StanU(s) == stan;
	}

	private static void Port(int port)
	{
		if (IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any((IPEndPoint e) => e.Port == port))
		{
			throw new InvalidOperationException($"Port {port} zajmuje inny program. Zamknij go i spróbuj ponownie.");
		}
	}

	private static void Zatrzymaj()
	{
		NaUsludze((nint s) =>
		{
			switch (StanU(s))
			{
			case 1:
				return;
			default:
				if (!ControlService(s, 1, new int[7]))
				{
					int lastWin32Error = Marshal.GetLastWin32Error();
					if (lastWin32Error != 1062)
					{
						throw new Win32Exception(lastWin32Error);
					}
				}
				break;
			case 3:
				break;
			}
			if (!Czekaj(s, 1, 40))
			{
				throw new InvalidOperationException("Usługa SOKÓŁ G-Force nie zatrzymała się w ciągu 40 s.");
			}
		});
	}

	private static SecurityIdentifier SidUslugi()
	{
		byte[] h = SHA1.HashData(Encoding.Unicode.GetBytes("SOKOLGForce".ToUpperInvariant()));
		return new SecurityIdentifier("S-1-5-80-" + string.Join("-", from i in Enumerable.Range(0, 5)
			select BitConverter.ToUInt32(h, i * 4)));
	}

	private static void Uprawnienia(string dir, bool czytajaWszyscy)
	{
		DirectorySecurity d = new DirectorySecurity();
		d.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
		R(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), FileSystemRights.FullControl);
		R(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), FileSystemRights.FullControl);
		R(SidUslugi(), FileSystemRights.Modify);
		if (czytajaWszyscy)
		{
			R(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), FileSystemRights.ReadAndExecute);
		}
		new DirectoryInfo(dir).SetAccessControl(d);
		void R(IdentityReference k, FileSystemRights p)
		{
			d.AddAccessRule(new FileSystemAccessRule(k, p, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
		}
	}

	private static void Przygotuj(string dane)
	{
		Directory.CreateDirectory(dane);
		if (new DirectoryInfo(dane).LinkTarget != null)
		{
			throw new InvalidOperationException("Katalog danych jest dowiązaniem. Usuń je i spróbuj ponownie: " + dane);
		}
		Uprawnienia(dane, czytajaWszyscy: true);
		(string, bool)[] array = new (string, bool)[4]
		{
			("baza", false),
			("kopie", false),
			("klucze", false),
			("dziennik", true)
		};
		for (int i = 0; i < array.Length; i++)
		{
			(string, bool) tuple = array[i];
			string item = tuple.Item1;
			bool item2 = tuple.Item2;
			string text = Path.Combine(dane, item);
			Directory.CreateDirectory(text);
			Uprawnienia(text, item2);
		}
		string text2 = Path.Combine(dane, "baza", "sokol.db");
		string path = Path.Combine(dane, "kopie", "ostatnia.txt");
		File.Delete(path);
		string text3 = Zapisy.PrzyStarcie(dane);
		if (text3 != null)
		{
			Console.WriteLine(text3);
		}
		if (File.Exists(text2))
		{
			string text4 = Path.Combine(dane, "kopie", $"sokol-przed-{Serwer.Wersja}-{DateTime.Now:yyyyMMdd-HHmmss}.db");
			using (Baza baza = new Baza(text2))
			{
				baza.Kopia(text4);
			}
			File.WriteAllText(path, text4);
			Console.WriteLine("Kopia bazy: " + text4);
			foreach (FileInfo item3 in (from f in new DirectoryInfo(Path.Combine(dane, "kopie")).GetFiles("sokol-przed-*.db")
				orderby f.CreationTimeUtc descending
				select f).Skip(10))
			{
				item3.Delete();
			}
		}
		using Baza b = new Baza(text2);
		Schemat.Aktualizuj(b, Path.Combine(dane, "kopie"));
	}

	private static void Cofnij(string dane)
	{
		Zatrzymaj();
		string path = Path.Combine(dane, "kopie", "ostatnia.txt");
		if (!File.Exists(path))
		{
			return;
		}
		string text = File.ReadAllText(path).Trim();
		string text2 = Path.Combine(dane, "baza", "sokol.db");
		if (!File.Exists(text))
		{
			return;
		}
		string[] array = new string[3] { "", "-wal", "-shm" };
		foreach (string text3 in array)
		{
			if (File.Exists(text2 + text3))
			{
				File.Move(text2 + text3, Path.Combine(dane, "kopie", $"nieudana-{DateTime.Now:yyyyMMdd-HHmmss}.db{text3}"), overwrite: true);
			}
		}
		File.Copy(text, text2);
		File.Delete(path);
	}

	private static void Rola(string dane, List<string> a)
	{
		int num = a.IndexOf("--rola");
		string text = ((num >= 0 && num + 1 < a.Count) ? a[num + 1] : "glowny");
		if (!(text == "glowny") && !(text == "zapasowy"))
		{
			throw new InvalidOperationException("Nieznany rodzaj serwera: " + text);
		}
		string path = Path.Combine(dane, "klucze", "serwer.json");
		UstSerwera ustSerwera = (File.Exists(path) ? JsonSerializer.Deserialize<UstSerwera>(File.ReadAllText(path)) : new UstSerwera
		{
			Rola = ""
		});
		if (ustSerwera.Rola != text)
		{
			ustSerwera.Rola = text;
			ustSerwera.Stan = ((text == "glowny") ? "czynny" : "czeka");
			ustSerwera.GlownyToken = null;
			ustSerwera.GlownyOdcisk = null;
			ustSerwera.GlownyAdresy = new List<string>();
			ustSerwera.OstatniaKopia = 0L;
			ustSerwera.ZapasSkrot = null;
			ustSerwera.ZapasAdresy = new List<string>();
		}
		ustSerwera.Siec = true;
		File.WriteAllText(path, JsonSerializer.Serialize(ustSerwera));
	}

	private static void Zapora(bool wlacz)
	{
		N("advfirewall firewall delete rule name=\"SOKOL G-Force\"", musi: false);
		N("advfirewall firewall delete rule name=all dir=in program=\"" + Environment.ProcessPath + "\"", musi: false);
		if (wlacz)
		{
			(string, int)[] array = new (string, int)[2]
			{
				("TCP", 5191),
				("UDP", 5192)
			};
			for (int i = 0; i < array.Length; i++)
			{
				var (value, value2) = array[i];
				N($"advfirewall firewall add rule name=\"SOKOL G-Force\" dir=in action=allow protocol={value} localport={value2} profile=any remoteip=LocalSubnet,10.0.0.0/8,172.16.0.0/12,192.168.0.0/16,100.64.0.0/10 program=\"{Environment.ProcessPath}\"", musi: true);
			}
			string value3 = Path.Combine(AppContext.BaseDirectory, "SokolGForce.Obraz.exe");
			N($"advfirewall firewall add rule name=\"SOKOL G-Force\" dir=in action=allow protocol=TCP localport={1935}-{1942} profile=any remoteip=LocalSubnet,10.0.0.0/8,172.16.0.0/12,192.168.0.0/16,100.64.0.0/10 program=\"{value3}\"", musi: false);
		}
		static void N(string arg, bool musi)
		{
			using Process process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netsh.exe"), arg)
			{
				UseShellExecute = false,
				CreateNoWindow = true
			});
			if (!process.WaitForExit(30000) || ((process.ExitCode != 0) & musi))
			{
				throw new InvalidOperationException("Nie udało się dodać reguły zapory Windows dla portu 5191.");
			}
		}
	}

	private static void Zainstaluj(string dane, int port)
	{
		string processPath = Environment.ProcessPath;
		string p = $"\"{processPath}\" --usluga --dane \"{dane}\" --port {port}";
		nint num = OpenSCManagerW(null, null, 983103u);
		if (num == IntPtr.Zero)
		{
			throw new Win32Exception();
		}
		nint num2 = IntPtr.Zero;
		try
		{
			num2 = OpenServiceW(num, "SOKOLGForce", 983551u);
			if (num2 == IntPtr.Zero)
			{
				num2 = CreateServiceW(num, "SOKOLGForce", "SOKÓŁ G-Force: serwer sztabu", 983551u, 16u, 2u, 1u, p, null, IntPtr.Zero, null, "NT SERVICE\\SOKOLGForce", null);
				if (num2 == IntPtr.Zero)
				{
					throw new Win32Exception();
				}
			}
			else if (!ChangeServiceConfigW(num2, 16u, 2u, 1u, p, null, IntPtr.Zero, null, "NT SERVICE\\SOKOLGForce", "", "SOKÓŁ G-Force: serwer sztabu"))
			{
				throw new Win32Exception();
			}
			nint val = Marshal.StringToHGlobalUni("Serwer SOKÓŁ G-Force: konta, sztaby i operacje. Przyjmuje szyfrowane połączenia telefonów i komputerów sztabu z sieci lokalnej.");
			nint num3 = Marshal.AllocHGlobal(IntPtr.Size);
			Marshal.WriteIntPtr(num3, val);
			ChangeServiceConfig2W(num2, 1u, num3);
			nint num4 = Marshal.AllocHGlobal(24);
			int[] array = new int[3] { 5000, 15000, 60000 };
			for (int i = 0; i < 3; i++)
			{
				Marshal.WriteInt32(num4, i * 8, 1);
				Marshal.WriteInt32(num4, i * 8 + 4, array[i]);
			}
			// SERVICE_FAILURE_ACTIONS: pola po wskaźnikach leżą gdzie indziej w procesie 32- i 64-bitowym
			int w = IntPtr.Size;
			nint num5 = Marshal.AllocHGlobal(5 * w);
			for (int j = 0; j < 5 * w; j++)
			{
				Marshal.WriteByte(num5, j, 0);
			}
			Marshal.WriteInt32(num5, 0, 86400);
			Marshal.WriteInt32(num5, 3 * w, 3);
			Marshal.WriteIntPtr(num5, 4 * w, num4);
			ChangeServiceConfig2W(num2, 2u, num5);
			nint num6 = Marshal.AllocHGlobal(4);
			Marshal.WriteInt32(num6, 1);
			ChangeServiceConfig2W(num2, 5u, num6);
		}
		finally
		{
			if (num2 != IntPtr.Zero)
			{
				CloseServiceHandle(num2);
			}
			CloseServiceHandle(num);
		}
	}

	private static void Uruchom(int port)
	{
		if (!NaUsludze((nint s) =>
		{
			if (StanU(s) != 4 && !StartServiceW(s, 0, IntPtr.Zero))
			{
				int lastWin32Error = Marshal.GetLastWin32Error();
				if (lastWin32Error != 1056)
				{
					throw new Win32Exception(lastWin32Error);
				}
			}
			if (!Czekaj(s, 4, 60))
			{
				throw new InvalidOperationException("Usługa nie uruchomiła się w ciągu 60 s.");
			}
		}))
		{
			throw new InvalidOperationException("Usługa SOKÓŁ G-Force nie jest zainstalowana. Uruchom instalator jeszcze raz.");
		}
		Console.WriteLine("Usługa działa");
		using HttpClient httpClient = new HttpClient
		{
			Timeout = TimeSpan.FromSeconds(5L)
		};
		httpClient.DefaultRequestHeaders.Add("X-Sokol-GForce", "1");
		string text = "";
		for (int num = 0; num < 30; num++)
		{
			try
			{
				using JsonDocument jsonDocument = JsonDocument.Parse(httpClient.GetStringAsync($"http://127.0.0.1:{port}/api/stan?pelny=1").Result);
				if (jsonDocument.RootElement.GetProperty("baza").GetBoolean())
				{
					Console.WriteLine("Baza gotowa");
					return;
				}
				text = "Baza nie jest gotowa.";
			}
			catch (Exception ex)
			{
				text = ex.InnerException?.Message ?? ex.Message;
			}
			Thread.Sleep(1000);
		}
		throw new InvalidOperationException("Usługa działa, ale nie odpowiada: " + text);
	}

	private static void Usun()
	{
		if (!Jest)
		{
			return;
		}
		Zatrzymaj();
		nint num = OpenSCManagerW(null, null, 983103u);
		if (num == IntPtr.Zero)
		{
			throw new Win32Exception();
		}
		try
		{
			nint num2 = OpenServiceW(num, "SOKOLGForce", 65536u);
			if (num2 == IntPtr.Zero)
			{
				throw new Win32Exception();
			}
			try
			{
				if (!DeleteService(num2))
				{
					throw new Win32Exception();
				}
			}
			finally
			{
				CloseServiceHandle(num2);
			}
		}
		finally
		{
			CloseServiceHandle(num);
		}
	}

	private static void UsunDane(string dane)
	{
		if (!File.Exists(Path.Combine(dane, "usluga.pub")) && !Directory.Exists(Path.Combine(dane, "baza")))
		{
			return;
		}
		string[] array = new string[4] { "baza", "kopie", "klucze", "dziennik" };
		foreach (string path in array)
		{
			string path2 = Path.Combine(dane, path);
			if (Directory.Exists(path2))
			{
				Directory.Delete(path2, recursive: true);
			}
		}
		File.Delete(Path.Combine(dane, "usluga.pub"));
		if (!Directory.EnumerateFileSystemEntries(dane).Any())
		{
			Directory.Delete(dane);
		}
	}
}
