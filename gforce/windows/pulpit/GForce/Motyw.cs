using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GForce;

public static class Motyw
{
	public static readonly string[] Klucze = new string[20]
	{
		"Tlo0", "Tlo1", "Panel", "Panel2", "Pole", "Linia", "Oliwka", "OliwkaJ", "OliwkaC", "Aktywny",
		"NaAktywnym", "Bursztyn", "Tekst", "Mut", "Czerwony", "Zielony", "Zolty", "Czarny", "Swoj", "Blask"
	};

	private static readonly string[] Dzien = new string[20]
	{
		"#0B0E0B", "#111512", "#171C17", "#1E251D", "#0D110D", "#323D2B", "#48582B", "#6C823A", "#2C371F", "#A7B843",
		"#12170A", "#F3B632", "#F2F4EC", "#A3AB94", "#E0533C", "#8FC93A", "#F3C532", "#8A8F86", "#7FC8F0", "#FFFFFF"
	};

	private static readonly string[] Noc = new string[20]
	{
		"#000300", "#010702", "#031006", "#06190B", "#000500", "#0D3F1D", "#0C4A20", "#15702F", "#07270F", "#35F06A",
		"#001A07", "#B9FF63", "#93FFAE", "#45B565", "#E6FF4A", "#35F06A", "#B9FF63", "#1E6B35", "#5CFF8C", "#7CFFA0"
	};

	private static readonly Dictionary<string, SolidColorBrush> P = new Dictionary<string, SolidColorBrush>();

	private static readonly Dictionary<string, BitmapSource> obrazy = new Dictionary<string, BitmapSource>();

	private static readonly Dictionary<(string, double), SolidColorBrush> polk = new Dictionary<(string, double), SolidColorBrush>();

	private static readonly Dictionary<(string, string), Brush> grad = new Dictionary<(string, string), Brush>();

	private static readonly List<Color> Paleta = Zrob();

	public static bool Nocny { get; private set; }

	public static event Action Zmieniony;

	public static void Ustaw(bool noc)
	{
		Nocny = noc;
		polk.Clear();
		grad.Clear();
		string[] array = (noc ? Noc : Dzien);
		ResourceDictionary resources = Application.Current.Resources;
		for (int i = 0; i < Klucze.Length; i++)
		{
			Color color = (Color)ColorConverter.ConvertFromString(array[i]);
			SolidColorBrush solidColorBrush = new SolidColorBrush(color);
			solidColorBrush.Freeze();
			P[Klucze[i]] = solidColorBrush;
			resources[Klucze[i]] = solidColorBrush;
			resources["K" + Klucze[i]] = color;
		}
		resources["CzcionkaTekst"] = Czcionki.Tekst;
		resources["Kamuflaz"] = Obraz("kamuflaz.jpg");
		resources["Teren"] = Obraz("teren.jpg");
		Zmieniony?.Invoke();
	}

	public static void Sledz(FrameworkElement e)
	{
		Action a = e.InvalidateVisual;
		e.Loaded += delegate
		{
			Zmieniony -= a;
			Zmieniony += a;
			e.InvalidateVisual();
		};
		e.Unloaded += delegate
		{
			Zmieniony -= a;
		};
	}

	public static SolidColorBrush B(string k)
	{
		return P[k];
	}

	public static Color C(string k)
	{
		return P[k].Color;
	}

	public static SolidColorBrush B(string k, double krycie)
	{
		if (polk.TryGetValue((k, krycie), out var value))
		{
			return value;
		}
		SolidColorBrush solidColorBrush = new SolidColorBrush(C(k));
		solidColorBrush.Opacity = krycie;
		solidColorBrush.Freeze();
		return polk[(k, krycie)] = solidColorBrush;
	}

	public static Brush Gradient(string a, string b)
	{
		if (grad.TryGetValue((a, b), out var value))
		{
			return value;
		}
		LinearGradientBrush linearGradientBrush = new LinearGradientBrush(C(a), C(b), 90.0);
		linearGradientBrush.Freeze();
		return grad[(a, b)] = linearGradientBrush;
	}

	public static string Stan(string s)
	{
		return s switch
		{
			"zielony" => "Zielony", 
			"zolty" => "Zolty", 
			"czerwony" => "Czerwony", 
			_ => "Czarny", 
		};
	}

	private static ImageBrush Obraz(string n)
	{
		string key = n + Nocny;
		if (!obrazy.TryGetValue(key, out var value))
		{
			value = new BitmapImage(new Uri("pack://application:,,,/Zasoby/" + n));
			if (Nocny)
			{
				value = Zielen(value);
			}
			obrazy[key] = value;
		}
		ImageBrush imageBrush = new ImageBrush(value);
		imageBrush.Stretch = Stretch.UniformToFill;
		imageBrush.Freeze();
		return imageBrush;
	}

	public static BitmapSource Zielen(BitmapSource s)
	{
		FormatConvertedBitmap formatConvertedBitmap = new FormatConvertedBitmap(s, PixelFormats.Gray8, null, 0.0);
		int pixelWidth = formatConvertedBitmap.PixelWidth;
		int pixelHeight = formatConvertedBitmap.PixelHeight;
		byte[] pixels = new byte[pixelWidth * pixelHeight];
		formatConvertedBitmap.CopyPixels(pixels, pixelWidth, 0);
		BitmapSource bitmapSource = BitmapSource.Create(pixelWidth, pixelHeight, 96.0, 96.0, PixelFormats.Indexed8, new BitmapPalette(Paleta), pixels, pixelWidth);
		bitmapSource.Freeze();
		return bitmapSource;
	}

	private static List<Color> Zrob()
	{
		return Enumerable.Range(0, 256).Select((int i) =>
		{
			double x = (double)i / 255.0;
			return Color.FromRgb((byte)(255.0 * Math.Pow(x, 2.6) * 0.55), (byte)(255.0 * Math.Pow(x, 1.05) * 0.92), (byte)(255.0 * Math.Pow(x, 2.1) * 0.5));
		}).ToList();
	}
}
