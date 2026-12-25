using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace GForce;

public static class Miejsca
{
	private static readonly Lazy<List<(string n, string k, double a, double o, string op)>> L = new Lazy<List<(string, string, double, double, string)>>(() =>
	{
		using StreamReader streamReader = new StreamReader(Application.GetResourceStream(new Uri("pack://application:,,,/Zasoby/miejsca.txt")).Stream);
		return (from l in streamReader.ReadToEnd().Split('\n')
			select l.Split('|') into p
			where p.Length >= 5
			select (p[0], Klucz(p[0]), double.Parse(p[1], CultureInfo.InvariantCulture), double.Parse(p[2], CultureInfo.InvariantCulture), p[3] + ", powiat " + p[4])).ToList();
	});

	private static string Klucz(string s)
	{
		return string.Concat(from c in s.ToLowerInvariant().Replace('ł', 'l').Normalize(NormalizationForm.FormD)
			where char.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark
			select c);
	}

	public static IEnumerable<(string n, string k, double a, double o, string op)> Szukaj(string t)
	{
		string k = Klucz(t.Trim());
		if (k.Length >= 2)
		{
			return L.Value.Where(((string n, string k, double a, double o, string op) x) => x.k.Contains(k)).OrderBy(((string n, string k, double a, double o, string op) x) =>
			{
				if (x.k == k)
				{
					return 0;
				}
				return x.k.StartsWith(k) ? 1 : 2;
			}).ThenBy(((string n, string k, double a, double o, string op) x) => x.n.Length)
				.Take(8);
		}
		return Array.Empty<(string, string, double, double, string)>();
	}

	public static bool Jest(string n)
	{
		string k = Klucz((n ?? "").Trim());
		if (k.Length >= 2)
		{
			return L.Value.Exists(((string n, string k, double a, double o, string op) x) => x.k == k);
		}
		return false;
	}

	public static string Najblizsza(double a, double o)
	{
		return L.Value.MinBy(((string n, string k, double a, double o, string op) x) => (x.a - a) * (x.a - a) + (x.o - o) * (x.o - o) * 0.4).n;
	}

	public static void Podpinaj(TextBox t, Action<double, double> wybrano)
	{
		StackPanel l = new StackPanel();
		Border border = new Border
		{
			Child = l,
			BorderThickness = new Thickness(1.0),
			MinWidth = 300.0
		};
		border.SetResourceReference(Border.BackgroundProperty, "Panel2");
		border.SetResourceReference(Border.BorderBrushProperty, "Aktywny");
		Popup p = new Popup
		{
			Child = border,
			PlacementTarget = t,
			StaysOpen = false,
			AllowsTransparency = true
		};
		bool cicho = false;
		t.TextChanged += delegate
		{
			if (!cicho && t.IsKeyboardFocused)
			{
				l.Children.Clear();
				foreach (var m in Szukaj(t.Text))
				{
					Przycisk przycisk = new Przycisk(Rodzaj.Wiersz)
					{
						HorizontalContentAlignment = HorizontalAlignment.Left,
						Padding = new Thickness(10.0, 5.0, 10.0, 5.0),
						Content = U.Poziom(U.T(m.n, 16.0, "Tekst", gruby: true), U.T("  " + m.op, 14.0, "Mut"))
					};
					przycisk.Click += delegate
					{
						cicho = true;
						t.Text = m.n;
						cicho = false;
						p.IsOpen = false;
						wybrano(m.a, m.o);
					};
					l.Children.Add(przycisk);
				}
				p.IsOpen = l.Children.Count > 0;
			}
		};
	}
}
