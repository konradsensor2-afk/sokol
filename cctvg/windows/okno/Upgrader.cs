using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

/// <summary>
/// Współpraca z CCTVG Upgraderem (umowa: UPGRADER.md). Sokół sam niczego nie pobiera ani nie instaluje:
/// zostawia plik o sobie i woła Upgradera. Bez Upgradera, bez internetu i w trakcie akcji nic się nie dzieje.
/// </summary>
internal static class Upgrader
{
	public const string Kod = "sokol-cctvg";

	private static Timer zegar;

	public static string Wersja => Assembly.GetExecutingAssembly().GetName().Version.ToString(3);

	private static string Katalog => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "CCTVG", "Upgrader", "programy");

	public static string PlikProgramu => Path.Combine(Katalog, Kod + ".json");

	/// <summary>Tylko z Program Files: tam zwykły użytkownik nie podmieni pliku.</summary>
	private static string Program_
	{
		get
		{
			foreach (Environment.SpecialFolder f in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles })
			{
				string k = Environment.GetFolderPath(f);
				string p = string.IsNullOrEmpty(k) ? null : Path.Combine(k, "CCTVG", "Upgrader", "CCTVG_Upgrader.exe");
				if (p != null && File.Exists(p))
				{
					return p;
				}
			}
			// CCTVG Programy: instaluje je u siebie każdy użytkownik (także instalator Sokoła), bez praw administratora
			string u = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "CCTVG Programy", "CCTVG Programy.exe");
			return File.Exists(u) ? u : null;
		}
	}

	/// <summary>Sprawdza minutę po starcie i potem raz na dobę. Gdy trwa akcja, pyta ponownie za pół godziny.</summary>
	public static void Pilnuj()
	{
		zegar = new Timer(_ =>
		{
			bool zrobione = false;
			try
			{
				zrobione = Program_ == null || (Trwa() == false && Uruchom(Program_, recznie: false));
			}
			catch (Exception)
			{
			}
			try
			{
				zegar.Change(zrobione ? TimeSpan.FromHours(24) : TimeSpan.FromMinutes(30), Timeout.InfiniteTimeSpan);
			}
			catch (Exception)
			{
			}
		}, null, TimeSpan.FromMinutes(1), Timeout.InfiniteTimeSpan);
	}

	/// <summary>Przycisk „Aktualizacje”. Zwraca tekst dla człowieka albo null, gdy Upgrader ruszył.</summary>
	public static string Recznie()
	{
		string p = Program_;
		if (p == null)
		{
			return "Masz SOKÓŁ CCTVG " + Wersja + ".\n\nNa tym komputerze nie ma programu CCTVG Programy, więc nowe wersje trzeba instalować ręcznie.";
		}
		bool? trwa = Trwa();
		if (trwa == true)
		{
			return "Trwa akcja. Aktualizacja zamyka program i odcina telefony, dlatego będzie możliwa dopiero po zakończeniu akcji.";
		}
		if (trwa == null)
		{
			return "Nie mogę sprawdzić, czy trwa akcja, bo serwer nie odpowiada. Spróbuj za chwilę.";
		}
		return Uruchom(p, recznie: true) ? null : "Nie udało się uruchomić programu do aktualizacji.";
	}

	private static bool Uruchom(string p, bool recznie)
	{
		// CCTVG Programy: bez parametru otwiera okno, z „--sprawdz” pokazuje dymek tylko wtedy, gdy jest nowa wersja
		string arg = Path.GetFileName(p) == "CCTVG_Upgrader.exe" ? "--program " + Kod : recznie ? "" : "--sprawdz";
		try
		{
			using (Process.Start(new ProcessStartInfo(p, arg) { UseShellExecute = false }))
			{
				return true;
			}
		}
		catch (Exception)
		{
			return false;
		}
	}

	/// <summary>Czy trwa akcja: tak, nie albo null, gdy nie wiadomo. „Nie wiadomo” też wstrzymuje aktualizację.</summary>
	private static bool? Trwa()
	{
		try
		{
			if (Program.Home == null)
			{
				return null;
			}
			int i = Program.Home.IndexOf("/#k=", StringComparison.Ordinal);
			if (i < 0)
			{
				return false; // sam tryb szkolenia, bez serwera
			}
			HttpWebRequest r = (HttpWebRequest)WebRequest.Create(Program.Home.Substring(0, i) + "/api/admin/trwa");
			r.Timeout = 8000;
			r.AllowAutoRedirect = false;
			r.Headers["X-Sokol-Admin"] = Uri.UnescapeDataString(Program.Home.Substring(i + 4));
			CentreCode zdalny = Program.Remote;
			if (zdalny == null)
			{
				r.Proxy = null;
			}
			else
			{
				r.ServerCertificateValidationCallback = (o, c, l, b) => c != null && CentreCode.PinOf("-----BEGIN CERTIFICATE-----\n" + Convert.ToBase64String(c.GetRawCertData()) + "\n-----END CERTIFICATE-----") == zdalny.Pin;
			}
			using (WebResponse w = r.GetResponse())
			using (StreamReader s = new StreamReader(w.GetResponseStream(), Encoding.UTF8))
			{
				Dictionary<string, object> d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(s.ReadToEnd());
				return d["trwa"] is bool t ? t : (bool?)null;
			}
		}
		catch (Exception)
		{
			return null;
		}
	}

	/// <summary>Treść pliku programu, pola według architektury Upgradera, część B3.</summary>
	public static string Opis(string folder)
	{
		return new JavaScriptSerializer().Serialize(new Dictionary<string, object>
		{
			["kod"] = Kod,
			["nazwa"] = "Sokół CCTVG",
			["wersja"] = Wersja,
			["folder"] = folder,
			["plik_startowy"] = "Sokol.exe",
			["typ_instalatora"] = "nsis",
			["folder_modulow"] = "",
			["instalacja"] = "uzytkownik",
			["blokada"] = "SokolCCTVG_CommandCenter"
		});
	}

	/// <summary>Wywoływane przez instalator z prawami administratora: Sokol.exe --zarejestruj. Kod 0 = zrobione.</summary>
	public static int Zarejestruj(string folder)
	{
		try
		{
			Directory.CreateDirectory(Katalog);
			if (Environment.OSVersion.Platform == PlatformID.Win32NT)
			{
				Zamknij(Katalog);
			}
			string nowy = PlikProgramu + ".nowy";
			File.Delete(nowy);
			File.WriteAllText(nowy, Opis(folder.TrimEnd('\\', '/')), new UTF8Encoding(false));
			File.Delete(PlikProgramu);
			File.Move(nowy, PlikProgramu);
			return 0;
		}
		catch (Exception)
		{
			return 1;
		}
	}

	public static int Wyrejestruj()
	{
		try
		{
			File.Delete(PlikProgramu);
			return 0;
		}
		catch (Exception)
		{
			return 1;
		}
	}

	/// <summary>Folder zmienia tylko administrator, reszta czyta. Inaczej ktoś mógłby podmienić ścieżkę programu.</summary>
	private static void Zamknij(string katalog)
	{
		SecurityIdentifier admini = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
		DirectorySecurity s = new DirectorySecurity();
		s.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
		s.SetOwner(admini);
		InheritanceFlags dalej = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
		foreach (WellKnownSidType t in new[] { WellKnownSidType.BuiltinAdministratorsSid, WellKnownSidType.LocalSystemSid })
		{
			s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(t, null), FileSystemRights.FullControl, dalej, PropagationFlags.None, AccessControlType.Allow));
		}
		s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), FileSystemRights.ReadAndExecute, dalej, PropagationFlags.None, AccessControlType.Allow));
		Directory.SetAccessControl(katalog, s);
	}
}
