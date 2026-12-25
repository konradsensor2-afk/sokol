using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GForce;

/// <summary>
/// Zdalne aktualizacje przez CCTVG Programy (umowa: UPGRADER.md). G-Force sam niczego nie pobiera: woła wspólny
/// program, który sprawdza, pobiera i uruchamia instalator. Nigdy w trakcie operacji ani przy niepotwierdzonym alarmie.
/// </summary>
public static class Upgrader
{
	public const string Kod = "sokol-gforce";

	private static Timer zegar;

	private static string Lokalne => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

	private static string Programy => Path.Combine(Lokalne, "Programs", "CCTVG Programy", "CCTVG Programy.exe");

	private static string Wpis => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "CCTVG", "Upgrader", "programy", Kod + ".json");

	private static string Aktualizator
	{
		get
		{
			foreach (Environment.SpecialFolder f in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles })
			{
				string p = Path.Combine(Environment.GetFolderPath(f), "CCTVG", "Upgrader", "CCTVG_Upgrader.exe");
				if (File.Exists(p))
				{
					return p;
				}
			}
			return File.Exists(Programy) ? Programy : null;
		}
	}

	/// <summary>Minutę po starcie i potem raz na dobę. Gdy trwa operacja albo nie wiadomo, pyta znowu za pół godziny.</summary>
	public static void Pilnuj()
	{
		// od razu, żeby Sokół był widoczny w CCTVG Programy zaraz po pierwszym uruchomieniu
		_ = Task.Run(() =>
		{
			try
			{
				Dolacz();
			}
			catch (Exception x)
			{
				App.Zapisz(x);
			}
		});
		zegar = new Timer(async _ =>
		{
			bool zrobione = false;
			try
			{
				Dolacz();
				string p = Aktualizator;
				zrobione = p == null || (await Trwa() == false && Uruchom(p, recznie: false));
			}
			catch (Exception x)
			{
				App.Zapisz(x);
			}
			zegar.Change(zrobione ? TimeSpan.FromHours(24) : TimeSpan.FromMinutes(30), Timeout.InfiniteTimeSpan);
		}, null, TimeSpan.FromMinutes(1), Timeout.InfiniteTimeSpan);
	}

	/// <summary>Przycisk „Aktualizacje” na górnej belce.</summary>
	public static async Task Recznie()
	{
		try
		{
			await Task.Run((Action)Dolacz);
			string p = Aktualizator;
			if (p == null)
			{
				Okno.Ja.Komunikat("Brakuje programu CCTVG Programy. Uruchom ponownie instalator SOKÓŁ G-Force.", blad: true);
				return;
			}
			bool? trwa = await Trwa();
			if (trwa == true)
			{
				Okno.Ja.Komunikat("Trwa operacja albo jest niepotwierdzony alarm. Aktualizacja będzie możliwa po zakończeniu.", blad: true);
			}
			else if (trwa == null)
			{
				Okno.Ja.Zapytaj("Serwer nie odpowiada", "Nie mogę sprawdzić, czy trwa operacja. Aktualizacja zatrzymuje serwer i odcina telefony.", "Nic nie trwa, aktualizuj", delegate
				{
					Okno.Ja.ZamknijDialog();
					Otworz(p);
					return Task.CompletedTask;
				}, grozne: true);
			}
			else
			{
				Otworz(p);
			}
		}
		catch (Exception x)
		{
			App.Zapisz(x);
			Okno.Ja.Komunikat("Nie udało się uruchomić programu do aktualizacji.", blad: true);
		}
	}

	private static void Otworz(string p)
	{
		if (!Uruchom(p, recznie: true))
		{
			Okno.Ja.Komunikat("Nie udało się uruchomić programu do aktualizacji.", blad: true);
		}
	}

	private static bool Uruchom(string p, bool recznie)
	{
		string arg = Path.GetFileName(p) == "CCTVG_Upgrader.exe" ? "--program " + Kod : recznie ? "" : "--sprawdz";
		try
		{
			using (Process.Start(new ProcessStartInfo(p, arg) { UseShellExecute = false }))
			{
				return true;
			}
		}
		catch (Exception x)
		{
			App.Zapisz(x);
			return false;
		}
	}

	/// <summary>Tak, nie albo null, gdy nie wiadomo. „Nie wiadomo” wstrzymuje sprawdzanie w tle.</summary>
	private static async Task<bool?> Trwa()
	{
		bool tu = App.Current.Dispatcher.Invoke(() =>
		{
			Dane d = Okno.Ja?.Sztab == null ? null : Sztab.D;
			return d?.operacja != null && (d.operacja.stan == "trwa" || d.operacja.odliczanie != null || d.alarmy.Any(a => a.potwierdzono == null && a.odwolano == null));
		});
		if (tu)
		{
			return true;
		}
		return Klient.MaLokalny ? await Task.Run(TrwaNaSerwerze) : false;
	}

	/// <summary>Pyta serwer na tym komputerze. Wersja 1.0.0 nie zna tego pola, wtedy null.</summary>
	public static bool? TrwaNaSerwerze()
	{
		try
		{
			using HttpClient h = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(8.0) };
			h.DefaultRequestHeaders.Add("X-Sokol-GForce", "1");
			using JsonDocument j = JsonDocument.Parse(h.GetStringAsync($"http://127.0.0.1:{Klient.Port}/api/stan").GetAwaiter().GetResult());
			return j.RootElement.TryGetProperty("trwa", out JsonElement t) && t.ValueKind is JsonValueKind.True or JsonValueKind.False ? t.GetBoolean() : null;
		}
		catch (Exception x) when (x is HttpRequestException || x is TaskCanceledException || x is JsonException)
		{
			return null;
		}
	}

	/// <summary>
	/// CCTVG Programy jest w koncie użytkownika, a instalator G-Force działa jako administrator (czasem z innego konta).
	/// Dlatego kopię z folderu programu wgrywa u siebie dopiero zwykły użytkownik. Nowszej wersji nie ruszamy.
	/// </summary>
	private static void Dolacz()
	{
		string z = Path.Combine(AppContext.BaseDirectory, "aktualizator");
		string exe = Path.Combine(z, "CCTVG Programy.exe"), lista = Path.Combine(z, "zespol.json");
		if (!File.Exists(exe) || !File.Exists(lista))
		{
			return;
		}
		if (Ustawienia.Czytaj("zespol") != App.Wersja)
		{
			string cel = Path.Combine(Lokalne, "CCTVG", "Programy", "zespol.json");
			Directory.CreateDirectory(Path.GetDirectoryName(cel));
			// lista z adresem aktualizacji jest zawsze ważniejsza od listy bez adresu
			if (!File.Exists(cel) || File.ReadAllText(lista).Contains("\"serwer\"") || !File.ReadAllText(cel).Contains("\"serwer\""))
			{
				File.Copy(lista, cel, overwrite: true);
			}
			Ustawienia.Zapisz("zespol", App.Wersja);
		}
		if (File.Exists(Programy) && Wer(Programy) >= Wer(exe))
		{
			return;
		}
		Directory.CreateDirectory(Path.GetDirectoryName(Programy));
		try
		{
			File.Copy(exe, Programy, overwrite: true);
		}
		catch (Exception x) when ((x is IOException || x is UnauthorizedAccessException) && File.Exists(Programy))
		{
			return; // otwarty; stara wersja działa dalej, następna próba przy kolejnym sprawdzeniu
		}
		Silnik.Skrot(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "CCTVG", "CCTVG Programy.lnk"), Programy, "Aktualizacje programów CCTVG");
	}

	private static Version Wer(string p)
	{
		FileVersionInfo f = FileVersionInfo.GetVersionInfo(p);
		return new Version(f.FileMajorPart, f.FileMinorPart, f.FileBuildPart, f.FilePrivatePart);
	}

	/// <summary>Wpis dla przyszłego CCTVG Upgradera; robi go instalator, bo folder zmienia tylko administrator. Brak wpisu niczego nie psuje.</summary>
	public static void Zarejestruj(string folder)
	{
		try
		{
			string kat = Path.GetDirectoryName(Wpis);
			Directory.CreateDirectory(kat);
			DirectorySecurity s = new DirectorySecurity();
			s.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
			s.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null));
			foreach ((WellKnownSidType k, FileSystemRights p) in new[] { (WellKnownSidType.BuiltinAdministratorsSid, FileSystemRights.FullControl), (WellKnownSidType.LocalSystemSid, FileSystemRights.FullControl), (WellKnownSidType.BuiltinUsersSid, FileSystemRights.ReadAndExecute) })
			{
				s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(k, null), p, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
			}
			new DirectoryInfo(kat).SetAccessControl(s);
			File.Delete(Wpis);
			File.WriteAllText(Wpis, JsonSerializer.Serialize(new Dictionary<string, object>
			{
				["kod"] = Kod,
				["nazwa"] = "Sokół G-Force",
				["wersja"] = App.Wersja,
				["folder"] = folder,
				["plik_startowy"] = "program\\SokolGForce.exe",
				["typ_instalatora"] = "nsis",
				["folder_modulow"] = "",
				["instalacja"] = "komputer",
				["blokada"] = "SOKOL-G-Force-" + Klient.Port
			}), new UTF8Encoding(false));
		}
		catch (Exception x)
		{
			App.Zapisz(x);
		}
	}

	public static void Wyrejestruj()
	{
		try
		{
			File.Delete(Wpis);
		}
		catch (Exception x)
		{
			App.Zapisz(x);
		}
	}
}
