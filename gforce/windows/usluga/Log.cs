using System;
using System.IO;

public static class Log
{
	private static readonly object brama = new object();

	private static string plik;

	public static string Plik => plik;

	public static void Otworz(string dane)
	{
		string text = Path.Combine(dane, "dziennik");
		Directory.CreateDirectory(text);
		plik = Path.Combine(text, "usluga.log");
		if (File.Exists(plik) && new FileInfo(plik).Length > 5000000)
		{
			File.Move(plik, plik + ".1", overwrite: true);
		}
	}

	public static void Pisz(string t)
	{
		lock (brama)
		{
			try
			{
				if (plik != null)
				{
					File.AppendAllText(plik, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {t}{Environment.NewLine}");
				}
			}
			catch (IOException)
			{
			}
		}
	}
}
