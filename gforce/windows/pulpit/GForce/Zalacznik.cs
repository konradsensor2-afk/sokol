using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GForce;

public static class Zalacznik
{
	private static readonly Dictionary<string, BitmapSource> pam = new Dictionary<string, BitmapSource>();

	private static MediaPlayer gra;

	public static UIElement Z(string dod)
	{
		if (dod == null || dod.Length <= 2)
		{
			return null;
		}
		JsonElement d = JsonSerializer.Deserialize<JsonElement>(dod);
		StackPanel s = new StackPanel();
		string f = S("file");
		Image i;
		if (f != null && S("kind") == "foto")
		{
			i = new Image
			{
				MaxHeight = 220.0,
				Stretch = Stretch.Uniform,
				HorizontalAlignment = HorizontalAlignment.Left,
				Cursor = Cursors.Hand
			};
			if (pam.TryGetValue(f, out var value))
			{
				Ust(value);
			}
			else
			{
				Wez();
			}
			i.MouseLeftButtonUp += delegate
			{
				if (i.Source != null)
				{
					Okno.Ja.Dialog("Zdjęcie", "foto", new Image
					{
						Source = i.Source,
						Stretch = Stretch.Uniform,
						MaxHeight = 760.0
					}, 1100.0);
				}
			};
			s.Children.Add(i.M(0.0, 6.0));
		}
		else
		{
			string a = S("file");
			if (a != null)
			{
				s.Children.Add(U.Pa($"Odtwórz głos, {N("sec"):F0} s", "start", () => Graj(a)).Poz(HorizontalAlignment.Left).M(0.0, 6.0));
			}
		}
		double? num = N("la");
		if (num.HasValue)
		{
			double la = num.GetValueOrDefault();
			num = N("lo");
			if (num.HasValue)
			{
				double lo = num.GetValueOrDefault();
				s.Children.Add(U.P(Geo.Mgrs(la, lo, 4), "mapa", () =>
				{
					Okno.Ja.Sztab.Idz("mapa");
					Okno.Ja.Sztab.Mapa.M.Idz(la, lo, 16.0);
				}, Rodzaj.Duch).Poz(HorizontalAlignment.Left));
			}
		}
		return s;
		double? N(string n)
		{
			if (!d.TryGetProperty(n, out var value2) || value2.ValueKind != JsonValueKind.Number)
			{
				return null;
			}
			return value2.GetDouble();
		}
		string S(string n)
		{
			if (!d.TryGetProperty(n, out var value2) || value2.ValueKind != JsonValueKind.String)
			{
				return null;
			}
			return value2.GetString();
		}
		void Ust(BitmapSource b)
		{
			i.Source = (Motyw.Nocny ? Motyw.Zielen(b) : b);
		}
		async Task Wez()
		{
			try
			{
				string key = f;
				byte[] b = await Klient.Plik(f);
				BitmapSource bitmapSource = (pam[key] = Klient.Obraz(b));
				BitmapSource b2 = bitmapSource;
				Ust(b2);
			}
			catch (Exception ex) when (((ex is BladApi || ex is NotSupportedException || ex is IOException) ? 1 : 0) != 0)
			{
				s.Children.Add(U.T("Nie udało się wczytać zdjęcia.", 14.0, "Czerwony"));
			}
		}
	}

	private static async Task Graj(string id)
	{
		string p = Path.Combine(Path.GetTempPath(), "sokol-glos-" + id + ".m4a");
		if (!File.Exists(p))
		{
			string text = p;
			string path = text;
			await File.WriteAllBytesAsync(path, await Klient.Plik(id));
		}
		gra?.Close();
		gra = new MediaPlayer();
		gra.MediaFailed += delegate
		{
			Okno.Ja.Komunikat("Windows nie potrafi odtworzyć tego nagrania.", blad: true);
		};
		gra.MediaEnded += delegate
		{
			gra?.Close();
			gra = null;
			try
			{
				File.Delete(p);
			}
			catch (IOException)
			{
			}
		};
		gra.Open(new Uri(p));
		gra.Play();
	}
}
