using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GForce;

/// <summary>Film, zdjęcia i certyfikat leżą w folderze „materialy” obok programu. Bez nich wszystko działa dalej.</summary>
public static class Materialy
{
	/// <summary>Obok uruchomionego programu: w czasie instalacji to rozpakowany pakiet, potem folder programu.</summary>
	public static string Pakiet => Path.Combine(AppContext.BaseDirectory, "materialy");

	public static string Zainstalowane(string folder) => Path.Combine(folder, "program", "materialy");

	public static void Otworz(string kat, string plik)
	{
		string p = Path.Combine(kat, plik);
		if (!File.Exists(p))
		{
			Okno.Ja.Komunikat("Nie ma pliku „" + plik + "” w folderze programu.", blad: true);
			return;
		}
		try
		{
			// przez Eksploratora, żeby przeglądarka nie działała z prawami administratora instalatora
			Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + p + "\"")
			{
				UseShellExecute = false
			});
		}
		catch (Win32Exception x)
		{
			App.Zapisz(x);
			Okno.Ja.Komunikat("Nie udało się otworzyć pliku: " + p, blad: true);
		}
	}
}

/// <summary>Zdjęcia programu zmieniające się co 5 sekund. Gdy ich nie ma, pokazuje znak Sokoła.</summary>
public sealed class PokazZdjec : Grid
{
	private readonly string[] pliki;

	private readonly Dictionary<string, string> podpisy = new Dictionary<string, string>();

	private readonly DispatcherTimer zegar = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(5.0)
	};

	private int nr = -1;

	public PokazZdjec(string kat)
	{
		string z = Path.Combine(kat, "zdjecia");
		try
		{
			pliki = Directory.Exists(z) ? Directory.GetFiles(z, "*.jpg").OrderBy((string f) => f, StringComparer.Ordinal).ToArray() : Array.Empty<string>();
			string p = Path.Combine(z, "podpisy.txt");
			foreach (string w in File.Exists(p) ? File.ReadAllLines(p) : Array.Empty<string>())
			{
				string[] c = w.Split('|');
				if (c.Length == 2)
				{
					podpisy[c[0]] = c[1];
				}
			}
		}
		catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
		{
			pliki = Array.Empty<string>();
		}
		if (pliki.Length == 0)
		{
			Children.Add(new Sokol(200.0).Kol("Bursztyn"));
			return;
		}
		Nastepne();
		zegar.Tick += delegate
		{
			Nastepne();
		};
		Loaded += delegate
		{
			zegar.Start();
		};
		Unloaded += delegate
		{
			zegar.Stop();
		};
	}

	private void Nastepne()
	{
		nr = (nr + 1) % pliki.Length;
		BitmapImage b = new BitmapImage();
		try
		{
			b.BeginInit();
			b.CacheOption = BitmapCacheOption.OnLoad;
			b.DecodePixelWidth = 1100;
			b.UriSource = new Uri(pliki[nr]);
			b.EndInit();
			b.Freeze();
		}
		catch (Exception e) when (e is IOException || e is NotSupportedException || e is UnauthorizedAccessException)
		{
			zegar.Stop();
			return;
		}
		podpisy.TryGetValue(Path.GetFileName(pliki[nr]), out string podpis);
		Children.Clear();
		Image obraz = new Image
		{
			Source = b,
			Stretch = Stretch.Uniform,
			MaxHeight = 380.0
		};
		RenderOptions.SetBitmapScalingMode(obraz, BitmapScalingMode.HighQuality);
		Children.Add(U.Pion(U.Ramka(obraz, "Pole", "Bursztyn", 3.0), U.T(podpis ?? "", 16.0, "Mut").M(2.0, 8.0)));
		U.Pojaw(this, 500.0);
	}
}
