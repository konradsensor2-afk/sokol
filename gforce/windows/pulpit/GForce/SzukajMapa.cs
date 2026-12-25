using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace GForce;

public sealed class SzukajMapa : StackPanel
{
	private readonly TextBox t = U.Tx("", "Ulica i numer, miejscowość lub MGRS", 120);

	private readonly StackPanel l = new StackPanel();

	private readonly Border lb;

	private readonly Mapa m;

	private readonly DispatcherTimer cz = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(650L)
	};

	private CancellationTokenSource k;

	private List<(string n, string op, double a, double o)> w = new List<(string, string, double, double)>();

	private int wyb = -1;

	private readonly Przycisk x;

	public SzukajMapa(Mapa m)
	{
		SzukajMapa szukajMapa = this;
		this.m = m;
		Width = 420.0;
		t.BorderThickness = new Thickness(0.0);
		t.Background = Brushes.Transparent;
		x = U.P("", "x", Wyczysc, Rodzaj.Duch).Dymek("Wyczyść");
		x.MinHeight = 34.0;
		x.Padding = new Thickness(4.0);
		x.Wid(w: false);
		Children.Add(U.Ramka(U.Siatka("auto,*,auto", null, new Ikona("szukaj", 20.0).Kol("Bursztyn").M(10.0, 0.0, 4.0), t, x), "Tlo1", "Linia", 1.0, "Bursztyn"));
		lb = U.Ramka(l, "Tlo1", "Linia", 2.0);
		lb.Wid(w: false);
		Children.Add(lb);
		cz.Tick += (object? _, EventArgs _) =>
		{
			szukajMapa.cz.Stop();
			szukajMapa.Szukaj(osm: false);
		};
		t.TextChanged += (object _, TextChangedEventArgs _) =>
		{
			szukajMapa.x.Wid(szukajMapa.t.Text != "" || m.Znalezione.HasValue);
			if (szukajMapa.t.IsKeyboardFocused)
			{
				szukajMapa.wyb = -1;
				szukajMapa.cz.Stop();
				szukajMapa.Lokalne();
				if (szukajMapa.t.Text.Trim().Length >= 3)
				{
					szukajMapa.cz.Start();
				}
			}
		};
		t.PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return)
			{
				e.Handled = true;
				szukajMapa.cz.Stop();
				if (szukajMapa.w.Count > 0 && (szukajMapa.wyb >= 0 || szukajMapa.w[0].op != "miejscowość"))
				{
					szukajMapa.Wybierz(szukajMapa.w[Math.Max(0, szukajMapa.wyb)]);
				}
				else
				{
					szukajMapa.Szukaj(osm: true);
				}
			}
			else
			{
				Key key = e.Key;
				bool flag = ((key == Key.Up || key == Key.Down) ? true : false);
				if (flag && szukajMapa.w.Count > 0)
				{
					e.Handled = true;
					szukajMapa.wyb = (szukajMapa.wyb + ((e.Key == Key.Down) ? 1 : (-1)) + szukajMapa.w.Count) % szukajMapa.w.Count;
					szukajMapa.Lista(null);
				}
				else if (e.Key == Key.Escape)
				{
					e.Handled = true;
					szukajMapa.Zwin();
					m.Focus();
				}
			}
		};
		IsKeyboardFocusWithinChanged += (object _, DependencyPropertyChangedEventArgs _) =>
		{
			if (!szukajMapa.IsKeyboardFocusWithin)
			{
				szukajMapa.Zwin();
			}
		};
	}

	public void Pisz()
	{
		t.Focus();
		t.SelectAll();
	}

	private void Zwin()
	{
		cz.Stop();
		lb.Wid(w: false);
	}

	public void Wyczysc()
	{
		k?.Cancel();
		t.Text = "";
		w.Clear();
		Zwin();
		m.Znalezione = null;
		m.InvalidateVisual();
		x.Wid(w: false);
		m.Focus();
	}

	private void Lokalne()
	{
		w.Clear();
		(double, double)? tuple = Geo.Czytaj(t.Text);
		if (tuple.HasValue)
		{
			var (num, num2) = tuple.GetValueOrDefault();
			w.Add((Geo.Mgrs(num, num2), "współrzędne", num, num2));
		}
		else
		{
			w.AddRange(from z in Miejsca.Szukaj(t.Text).Take(4)
				select (z.n + ", " + z.op, "miejscowość", a: z.a, o: z.o));
		}
		Lista(null);
	}

	private async void Szukaj(bool osm)
	{
		string q = t.Text.Trim();
		if (q.Length < 3 || Geo.Czytaj(q).HasValue)
		{
			if ((w.Count > 0) & osm)
			{
				Wybierz(w[0]);
			}
			return;
		}
		k?.Cancel();
		CancellationTokenSource mk = (k = new CancellationTokenSource());
		Lista("Szukam adresu…");
		string text = (Sztab.D.operacja?.miejsce ?? "").Split(',')[0].Trim();
		if (!Miejsca.Jest(text))
		{
			text = Miejsca.Najblizsza(m.Lat, m.Lon);
		}
		try
		{
			var (list, flag) = await Adresy.Szukaj(q, text, (la: m.Lat, lo: m.Lon), osm, mk.Token);
			if (mk.IsCancellationRequested || q != t.Text.Trim())
			{
				return;
			}
			w.RemoveAll(((string n, string op, double a, double o) z) => z.op != "miejscowość");
			w.InsertRange(0, list.Select(((string n, double a, double o) z) => (n: z.n, "adres", a: z.a, o: z.o)));
			if (osm && list.Count == 1 && t.IsKeyboardFocused)
			{
				Wybierz(w[0]);
				return;
			}
			SzukajMapa szukajMapa = this;
			string kom;
			if (list.Count > 0)
			{
				kom = null;
			}
			else if (flag)
			{
				kom = (osm ? "Nie znalazłem tego adresu. Sprawdź pisownię." : "Naciśnij Enter, aby szukać dokładniej.");
			}
			else
			{
				kom = "Wyszukiwarka adresów nie odpowiada. Możesz wpisać współrzędne.";
			}
			szukajMapa.Lista(kom);
		}
		catch (OperationCanceledException)
		{
		}
	}

	private void Lista(string kom)
	{
		l.Children.Clear();
		for (int i = 0; i < w.Count; i++)
		{
			(string n, string op, double a, double o) z = w[i];
			Przycisk przycisk = new Przycisk(Rodzaj.Wiersz)
			{
				Aktywny = (i == wyb),
				HorizontalContentAlignment = HorizontalAlignment.Stretch,
				Padding = new Thickness(10.0, 5.0, 10.0, 6.0),
				Focusable = false
			};
			przycisk.Content = U.Siatka("auto,*,auto", null, new Ikona((z.op == "miejscowość") ? "dom" : "punkt", 18.0).Kol("Aktywny").M(0.0, 0.0, 9.0), U.T(z.n, 16.0, "Tekst", gruby: true, zawin: false), U.T(z.op, 13.0, "Mut", gruby: false, zawin: false).M(8.0));
			przycisk.Click += (object _, RoutedEventArgs _) =>
			{
				Wybierz(z);
			};
			l.Children.Add(przycisk);
		}
		if (kom != null)
		{
			l.Children.Add(U.T(kom, 14.0, "Mut").M(10.0, 7.0, 10.0, 8.0));
		}
		lb.Wid(l.Children.Count > 0);
	}

	private void Wybierz((string n, string op, double a, double o) z)
	{
		k?.Cancel();
		m.Znalezione = (z.a, z.o, z.n);
		m.Idz(z.a, z.o, (z.op == "miejscowość") ? 14.5 : 17.0);
		t.Text = z.n;
		x.Wid(w: true);
		m.Focus();
		Zwin();
	}
}
