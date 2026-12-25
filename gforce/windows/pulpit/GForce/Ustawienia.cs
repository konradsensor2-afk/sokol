using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GForce;

public static class Ustawienia
{
	private static string Plik => Path.Combine(Klient.KatUzytkownika, "ustawienia.txt");

	private static Dictionary<string, string> W()
	{
		try
		{
			return File.Exists(Plik) ? (from l in File.ReadAllLines(Plik)
				select l.Split('=', 2) into x
				where x.Length == 2
				group x by x[0]).ToDictionary((IGrouping<string, string[]> g) => g.Key, (IGrouping<string, string[]> g) => g.Last()[1]) : new Dictionary<string, string>();
		}
		catch (IOException)
		{
			return new Dictionary<string, string>();
		}
	}

	public static string Czytaj(string k)
	{
		return W().GetValueOrDefault(k);
	}

	public static void Zapisz(string k, string v)
	{
		try
		{
			Dictionary<string, string> dictionary = W();
			dictionary[k] = v;
			Directory.CreateDirectory(Klient.KatUzytkownika);
			File.WriteAllLines(Plik, dictionary.Select((KeyValuePair<string, string> x) => x.Key + "=" + x.Value));
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
		}
	}
}
