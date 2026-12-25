using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows;

namespace GForce;

public static class Podniesione
{
	public static bool Administrator
	{
		get
		{
			using WindowsIdentity ntIdentity = WindowsIdentity.GetCurrent();
			return new WindowsPrincipal(ntIdentity).IsInRole(WindowsBuiltInRole.Administrator);
		}
	}

	private static string Wspolne => $"--port {Klient.Port} --dane \"{Klient.KatDanych}\"";

	public static Process Uruchom(string arg, string exe = null)
	{
		try
		{
			return Process.Start(new ProcessStartInfo(exe ?? Environment.ProcessPath, arg + ((exe == null) ? (" " + Wspolne) : ""))
			{
				UseShellExecute = true,
				Verb = "runas"
			});
		}
		catch (Win32Exception)
		{
			return null;
		}
	}

	public static string Klucz()
	{
		return File.ReadAllText(Path.Combine(Klient.KatDanych, "klucze", "obsluga.klucz")).Trim();
	}

	public static async Task Potwierdz(string zgoda)
	{
		int k = 0;
		try
		{
			await Klient.Lokalnie("sztab/potwierdz", new
			{
				klucz = Klucz(),
				zgoda = zgoda
			});
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is BladApi) ? 1 : 0) != 0)
		{
			App.Zapisz(ex);
			k = 3;
		}
		Application.Current.Shutdown(k);
	}
}
