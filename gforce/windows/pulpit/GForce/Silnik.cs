using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace GForce;

public sealed class Silnik(string rola, string folder, bool pulpit)
{
	[ComImport]
	[Guid("00021401-0000-0000-C000-000000000046")]
	private class ShellLink
	{
	}

	[ComImport]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	[Guid("000214F9-0000-0000-C000-000000000046")]
	private interface IShellLinkW
	{
		void GetPath(nint a, int b, nint c, uint d);

		void GetIDList(out nint p);

		void SetIDList(nint p);

		void GetDescription(nint a, int b);

		void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);

		void GetWorkingDirectory(nint a, int b);

		void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);

		void GetArguments(nint a, int b);

		void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);

		void GetHotkey(out short k);

		void SetHotkey(short k);

		void GetShowCmd(out int c);

		void SetShowCmd(int c);

		void GetIconLocation(nint a, int b, out int i);

		void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);

		void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r);

		void Resolve(nint h, uint f);

		void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
	}

	private const string Uk = "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\SokolGForce";

	private const string Nazwa = "SOKÓŁ G-Force";

	private const string Exe = "SokolGForce.exe";

	private const string UslugaExe = "SokolGForce.Usluga.exe";

	public Action<int, double> Postep;

	private int etap;

	private string stara;

	private string komunikat;

	public bool Cofnieto;

	private static string sprzataj;

	public static string Dane => Klient.KatDanych;

	private bool Serwer => rola != "sztabowiec";

	private static RegistryKey Hklm => RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);

	public static string Domyslny => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "SOKOL G-Force");

	private string Nowa => Path.Combine(folder, "nowa");

	private string Program => Path.Combine(folder, "program");

	private string Stara => Path.Combine(folder, "stara");

	public static (string wersja, string folder, string rola) Zainstalowana()
	{
		using RegistryKey registryKey = Hklm;
		using RegistryKey registryKey2 = registryKey.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\SokolGForce");
		return (registryKey2 == null) ? (wersja: null, folder: null, rola: null) : (wersja: registryKey2.GetValue("DisplayVersion") as string, folder: registryKey2.GetValue("InstallLocation") as string, rola: (registryKey2.GetValue("Rola") as string) ?? "glowny");
	}

	public static string[] Kroki(string rola)
	{
		if (!(rola == "sztabowiec"))
		{
			return new string[6] { "Sprawdzam komputer", "Kopiuję program", "Przygotowuję bazę danych", "Instaluję serwer", "Uruchamiam serwer", "Tworzę skróty" };
		}
		return new string[4] { "Sprawdzam komputer", "Kopiuję program", "Instaluję program", "Tworzę skróty" };
	}

	private void Krok(string exe, string co)
	{
		string tempFileName = Path.GetTempFileName();
		try
		{
			using Process process = Process.Start(new ProcessStartInfo(exe)
			{
				ArgumentList = 
				{
					"--instalacja",
					co,
					"--dane",
					Dane,
					"--port",
					Klient.Port.ToString(),
					"--rola",
					rola,
					"--komunikat",
					tempFileName
				},
				UseShellExecute = false,
				CreateNoWindow = true
			});
			if (!process.WaitForExit(180000))
			{
				process.Kill(entireProcessTree: true);
				throw new IOException("Krok „" + co + "” trwał zbyt długo.");
			}
			if (process.ExitCode != 0)
			{
				string text = File.ReadAllText(tempFileName).Trim();
				throw new IOException((text != "") ? text : $"Krok „{co}” nie powiódł się (kod {process.ExitCode}).");
			}
		}
		finally
		{
			try
			{
				File.Delete(tempFileName);
			}
			catch (IOException)
			{
			}
		}
	}

	private static void Usun(string d)
	{
		Probuj(20, delegate
		{
			if (Directory.Exists(d))
			{
				Directory.Delete(d, recursive: true);
			}
		});
	}

	/// <summary>Windows zwalnia pliki z opóźnieniem (antywirus, zamykany program), dlatego kilka prób co 0,4 s.</summary>
	private static void Probuj(int razy, Action co)
	{
		for (int i = 0; ; i++)
		{
			try
			{
				co();
				return;
			}
			catch (Exception ex) when (i < razy && (ex is IOException || ex is UnauthorizedAccessException))
			{
				Thread.Sleep(400);
			}
		}
	}


	private static void Przenies(string a, string b)
	{
		Probuj(25, delegate
		{
			Directory.Move(a, b);
		});
	}


	[DllImport("kernel32", SetLastError = true)]
	private static extern nint OpenProcess(uint prawa, bool dziedzicz, int id);

	[DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool QueryFullProcessImageNameW(nint p, uint f, StringBuilder s, ref int n);

	[DllImport("kernel32")]
	private static extern bool CloseHandle(nint h);

	/// <summary>Zamiast Process.MainModule: ten w procesie 32-bitowym nie widzi programów 64-bitowych, a stara wersja 1.0.0 jest 64-bitowa.</summary>
	private static string Sciezka(Process p)
	{
		nint h = OpenProcess(0x1000u, dziedzicz: false, p.Id);
		if (h == 0)
		{
			return null;
		}
		try
		{
			StringBuilder s = new StringBuilder(1024);
			int n = s.Capacity;
			return QueryFullProcessImageNameW(h, 0u, s, ref n) ? s.ToString() : null;
		}
		finally
		{
			CloseHandle(h);
		}
	}

	private static void Zamknij(string kat)
	{
		Process[] array = Process.GetProcessesByName("SokolGForce").Concat(Process.GetProcessesByName("SokolGForce.Obraz")).ToArray();
		foreach (Process process in array)
		{
			using (process)
			{
				try
				{
					if (process.Id == Environment.ProcessId)
					{
						continue;
					}
					if (Sciezka(process)?.StartsWith(kat, StringComparison.OrdinalIgnoreCase) == true)
					{
						process.CloseMainWindow();
						if (!process.WaitForExit(4000))
						{
							process.Kill();
							process.WaitForExit(5000);
						}
					}
				}
				catch (Exception ex) when (((ex is Win32Exception || ex is InvalidOperationException) ? 1 : 0) != 0)
				{
				}
			}
		}
	}

	public void Instaluj()
	{
		int n = Kroki(rola).Length;
		try
		{
			S(0, 0.0);
			stara = Zainstalowana().wersja;
			if (Environment.OSVersion.Version.Major < 10)
			{
				throw new IOException("Program wymaga Windows 10 lub 11.");
			}
			if (stara != null && Serwer && Upgrader.TrwaNaSerwerze() == true)
			{
				throw new IOException("Trwa operacja albo jest niepotwierdzony alarm. Aktualizacja zatrzymałaby serwer i odcięła telefony. Zakończ operację i spróbuj ponownie.");
			}
			if (stara != null && Zainstalowana().rola != rola)
			{
				throw new IOException("Na tym komputerze jest inny rodzaj programu. Najpierw go odinstaluj, dane zostaną.");
			}
			if (stara != null && Version.TryParse(stara, out Version result) && Version.TryParse(App.Wersja, out Version result2) && result > result2)
			{
				throw new IOException("Na tym komputerze jest nowsza wersja: " + stara + ".");
			}
			DriveInfo driveInfo = new DriveInfo(Path.GetPathRoot(folder));
			if (driveInfo.DriveType != DriveType.Fixed)
			{
				throw new IOException("Wybierz folder na dysku wbudowanym w ten komputer.");
			}
			if (driveInfo.AvailableFreeSpace < 600000000)
			{
				throw new IOException("Za mało miejsca na dysku " + driveInfo.Name + ". Potrzeba 600 MB.");
			}
			if (stara == null && Directory.Exists(Program) && !File.Exists(Path.Combine(Program, "SokolGForce.exe")))
			{
				throw new IOException("W tym folderze są pliki innego programu. Wybierz inny folder.");
			}
			string baseDirectory = AppContext.BaseDirectory;
			string[] files = Directory.GetFiles(baseDirectory, "*", SearchOption.AllDirectories);
			long num = Math.Max(1L, files.Sum((string f) => new FileInfo(f).Length));
			long num2 = 0L;
			etap = 1;
			S(1, 0.0);
			Usun(Nowa);
			Directory.CreateDirectory(Nowa);
			string[] array = files;
			foreach (string text in array)
			{
				string text2 = Path.Combine(Nowa, Path.GetRelativePath(baseDirectory, text));
				Directory.CreateDirectory(Path.GetDirectoryName(text2));
				File.Copy(text, text2, overwrite: true);
				num2 += new FileInfo(text).Length;
				S(1, (double)num2 / (double)num);
			}
			File.WriteAllText(Path.Combine(Nowa, "rola.txt"), rola);
			if (Serwer)
			{
				Krok(Path.Combine(Nowa, "SokolGForce.Usluga.exe"), "sprawdz");
			}
			int num4 = 2;
			if (Serwer)
			{
				S(num4, 0.0);
				etap = 3;
				string exe = Path.Combine(Nowa, "SokolGForce.Usluga.exe");
				Krok(exe, "zatrzymaj");
				Krok(exe, "port");
				S(num4, 0.3);
				etap = 4;
				Krok(exe, "przygotuj");
				S(num4, 0.8);
				Krok(exe, "rola");
				num4++;
			}
			S(num4, 0.0);
			Zamknij(folder);
			Usun(Stara);
			etap = 5;
			if (Directory.Exists(Program))
			{
				Przenies(Program, Stara);
			}
			Przenies(Nowa, Program);
			if (Serwer)
			{
				string exe2 = Path.Combine(Program, "SokolGForce.Usluga.exe");
				S(num4, 0.4);
				Krok(exe2, "usluga");
				S(num4, 0.7);
				Krok(exe2, "zapora");
				S(++num4, 0.0);
				Krok(exe2, "start");
			}
			S(++num4, 0.0);
			// skróty ze starszych wersji miały inną nazwę
			foreach (Environment.SpecialFolder sf in new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.CommonDesktopDirectory })
			{
				File.Delete(Path.Combine(Environment.GetFolderPath(sf), "SOKÓŁ G-Force.lnk"));
			}
			Skrot(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Sokół G-Force V12.lnk"), Path.Combine(Program, "SokolGForce.exe"), "Sztab dowodzenia Sokół G-Force V12");
			string text3 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "Sokół G-Force V12.lnk");
			if (pulpit)
			{
				Skrot(text3, Path.Combine(Program, "SokolGForce.exe"), "Sztab dowodzenia Sokół G-Force V12");
			}
			else if (File.Exists(text3))
			{
				File.Delete(text3);
			}
			using (RegistryKey registryKey = Hklm)
			{
				using RegistryKey registryKey2 = registryKey.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\SokolGForce");
				string text4 = Path.Combine(Program, "SokolGForce.exe");
				(string, string)[] array2 = new (string, string)[8]
				{
					("DisplayName", "Sokół G-Force V12"),
					("DisplayVersion", App.Wersja),
					("Publisher", "CCTVG Konrad Szewc"),
					("DisplayIcon", text4),
					("InstallLocation", folder),
					("Rola", rola),
					("UninstallString", "\"" + text4 + "\" --odinstaluj"),
					("QuietUninstallString", "\"" + text4 + "\" --odinstaluj --cicho")
				};
				for (int num5 = 0; num5 < array2.Length; num5++)
				{
					var (name, value) = array2[num5];
					registryKey2.SetValue(name, value);
				}
				registryKey2.SetValue("NoModify", 1, RegistryValueKind.DWord);
				registryKey2.SetValue("NoRepair", 1, RegistryValueKind.DWord);
				registryKey2.SetValue("EstimatedSize", (int)(num / 1024), RegistryValueKind.DWord);
			}
			Upgrader.Zarejestruj(folder);
			File.Delete(Path.Combine(folder, "Odinstaluj.exe"));
			try
			{
				Usun(Stara);
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
			{
				App.Zapisz(ex);
			}
			S(n - 1, 1.0);
		}
		catch (Exception ex2)
		{
			App.Zapisz(ex2);
			komunikat = ((ex2 is UnauthorizedAccessException) ? ("Brak uprawnień do folderu " + folder + ". Uruchom instalator jako administrator.") : ex2.Message);
			try
			{
				Wycofaj();
				Cofnieto = true;
			}
			catch (Exception x)
			{
				App.Zapisz(x);
			}
			throw new IOException(komunikat, ex2);
		}
		void S(int k, double c)
		{
			Postep?.Invoke(k, ((double)k + Math.Clamp(c, 0.0, 1.0)) / (double)n);
		}
	}

	private void Wycofaj()
	{
		if (Serwer && etap >= 3)
		{
			string text = (File.Exists(U(Nowa)) ? U(Nowa) : U(Program));
			Cicho(text, "zatrzymaj");
			if (etap >= 4)
			{
				Cicho(text, "cofnij");
			}
			if (etap >= 5 && stara == null)
			{
				Cicho(text, "usun");
			}
		}
		if (etap >= 5 && Directory.Exists(Stara))
		{
			Usun(Program);
			Przenies(Stara, Program);
		}
		Usun(Nowa);
		if (stara == null)
		{
			if (etap >= 5)
			{
				Usun(Program);
			}
			if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
			{
				Directory.Delete(folder);
			}
		}
		else if (Serwer && etap >= 3)
		{
			Cicho(U(Program), "usluga");
			Cicho(U(Program), "start");
		}
		void Cicho(string text2, string co)
		{
			try
			{
				if (File.Exists(text2))
				{
					Krok(text2, co);
				}
			}
			catch (IOException x)
			{
				App.Zapisz(x);
			}
		}
		static string U(string d)
		{
			return Path.Combine(d, "SokolGForce.Usluga.exe");
		}
	}

	internal static void Skrot(string lnk, string exe, string opis)
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(lnk));
			IShellLinkW shellLinkW = (IShellLinkW)new ShellLink();
			shellLinkW.SetPath(exe);
			shellLinkW.SetWorkingDirectory(Path.GetDirectoryName(exe));
			shellLinkW.SetDescription(opis);
			((IPersistFile)shellLinkW).Save(lnk, fRemember: true);
			Marshal.ReleaseComObject(shellLinkW);
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is COMException || ex is ArgumentException) ? 1 : 0) != 0)
		{
			App.Zapisz(ex);
		}
	}

	public static void Odinstaluj(bool zDanymi)
	{
		var (text, text2, text3) = Zainstalowana();
		if (text == null || text2 == null)
		{
			throw new IOException("Program nie jest zainstalowany.");
		}
		Silnik silnik = new Silnik(text3, text2, pulpit: false);
		Zamknij(text2);
		string text4 = Path.Combine(silnik.Program, "SokolGForce.Usluga.exe");
		if (text3 != "sztabowiec" && File.Exists(text4))
		{
			silnik.Krok(text4, "usun");
			if (zDanymi)
			{
				silnik.Krok(text4, "usundane");
			}
		}
		if (zDanymi)
		{
			try
			{
				Usun(Klient.KatUzytkownika);
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
			{
			}
		}
		Environment.SpecialFolder[] array = new Environment.SpecialFolder[2]
		{
			Environment.SpecialFolder.CommonPrograms,
			Environment.SpecialFolder.CommonDesktopDirectory
		};
		for (int i = 0; i < array.Length; i++)
		{
			File.Delete(Path.Combine(Environment.GetFolderPath(array[i]), "SOKÓŁ G-Force.lnk"));
			File.Delete(Path.Combine(Environment.GetFolderPath(array[i]), "Sokół G-Force V12.lnk"));
		}
		using RegistryKey registryKey = Hklm;
		registryKey.DeleteSubKeyTree("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\SokolGForce", throwOnMissingSubKey: false);
		Upgrader.Wyrejestruj();
		sprzataj = text2;
	}

	public static void PoZamknieciu()
	{
		if (sprzataj != null && File.Exists(Path.Combine(sprzataj, "program", "SokolGForce.exe")))
		{
			string value = Path.Combine(sprzataj, "program");
			Process.Start(new ProcessStartInfo("cmd.exe", $"/d /c \"for /l %i in (1,1,20) do @(if exist \"{value}\" (ping -n 2 127.0.0.1 >nul & rmdir /s /q \"{value}\" 2>nul)) & rmdir /s /q \"{sprzataj}\\nowa\" 2>nul & rmdir /s /q \"{sprzataj}\\stara\" 2>nul & rmdir \"{sprzataj}\"\"")
			{
				UseShellExecute = false,
				CreateNoWindow = true,
				WorkingDirectory = Environment.SystemDirectory
			});
		}
	}
}
