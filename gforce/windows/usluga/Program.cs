using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Threading.Tasks;
using GForce.Usluga;

public class Program
{
	private static async Task<int> Main(string[] args)
	{
		List<string> arg = args.ToList();
		string text = Op("--dane") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SOKOL G-Force");
		int num = (int.TryParse(Op("--port"), out var result) ? result : 5190);
		if (arg.Contains("--wersja"))
		{
			Console.WriteLine(Serwer.Wersja);
			return 0;
		}
		if (arg.Contains("--instalacja"))
		{
			return Instalacja.Wykonaj(Op("--instalacja"), text, num, arg);
		}
		if (arg.Contains("--konsola"))
		{
			if (long.TryParse(Environment.GetEnvironmentVariable("SOKOL_GF_GODZINA_MS"), out var result2))
			{
				Rdzen.CzasGodziny = result2;
			}
			using Serwer s = new Serwer(text, num);
			s.Start();
			Console.WriteLine($"SOKÓŁ G-Force {Serwer.Wersja}: http://127.0.0.1:{num}, dane {text}");
			await s.Koniec();
			return 0;
		}
		if (!Environment.UserInteractive || arg.Contains("--usluga"))
		{
			ServiceBase.Run(new UslugaWindows(text, num));
			return 0;
		}
		Console.Error.WriteLine("Użycie: --konsola [--dane KATALOG] [--port N]");
		return 2;
		string Op(string n)
		{
			int num2 = arg.IndexOf(n);
			if (num2 < 0 || num2 + 1 >= arg.Count)
			{
				return null;
			}
			return arg[num2 + 1];
		}
	}
}
