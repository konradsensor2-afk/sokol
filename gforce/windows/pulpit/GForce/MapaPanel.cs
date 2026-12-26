using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace GForce;

public sealed class MapaPanel : Grid
{
	public readonly Mapa M = new Mapa();

	private readonly TextBlock mgrs = U.Mono("", 17.0, "Aktywny");

	private readonly TextBlock geo = U.Mono("", 12.0, "Mut");

	private readonly TextBlock skala = U.T("", 13.0, "Tekst", gruby: true, zawin: false);

	private readonly TextBlock pod = U.T("", 16.0, "Tekst", gruby: true);

	private readonly TextBlock pom = U.T("", 16.0, "Bursztyn", gruby: true);

	private readonly Rectangle kresl = new Rectangle
	{
		Height = 5.0
	};

	private readonly Border pasek;

	private readonly Border brak;

	public readonly StackPanel Narz;

	private readonly Przycisk cof;

	private readonly Przycisk got;

	private readonly Przycisk miarka;

	private readonly Przycisk siat;

	private readonly Przycisk war;

	private readonly StackPanel nakl = new StackPanel
	{
		Width = 312.0
	};

	private readonly ContentControl zgl = new ContentControl();

	private readonly ContentControl roz = new ContentControl();

	private RozkazMini mini;

	private string slad;

	public readonly SzukajMapa Szukaj;

	private readonly Przycisk pel;

	private readonly Border hud;

	private readonly StackPanel gora = new StackPanel();

	private readonly TextBlock wars = U.T("", 12.0, "Mut", gruby: false, zawin: false);

	public bool Przeniesiona { get; private set; }

	public MapaPanel()
	{
		Children.Add(M);
		ClipToBounds = true;
		miarka = Nz("miarka", "Zmierz odległość", M.Mierz);
		siat = Nz("siatka", "Siatka MGRS", () =>
		{
			M.SiatkaMgrs = !M.SiatkaMgrs;
			M.InvalidateVisual();
			Stan();
		});
		war = Nz("warstwy", "Zmień podkład: ortofotomapa lub topograficzna", () =>
		{
			M.Warstwa = ((M.Warstwa == "orto") ? "topo" : "orto");
		});
		pel = Nz("pelny", "Duża mapa (M)", Pelna);
		Narz = U.Pion(pel, war, siat, miarka, Nz("cel", "Wyśrodkuj na rejonie operacji (Spacja)", Rejon), Nz("plus", "Przybliż", () =>
		{
			M.Zblizenie(0.6);
		}), Nz("minus", "Oddal", () =>
		{
			M.Zblizenie(-0.6);
		}), Nz("klucz2", "Skróty wojskowe i klawisze (F1)", Slownik));
		Narz.Poz(HorizontalAlignment.Right, VerticalAlignment.Top).M(0.0, 12.0, 12.0);
		Children.Add(Narz);
		kresl.SetResourceReference(Shape.StrokeProperty, "Tekst");
		kresl.StrokeThickness = 1.5;
		kresl.HorizontalAlignment = HorizontalAlignment.Left;
		Border border = (hud = U.Ramka(U.Siatka("auto,auto", null, U.Pion(mgrs, geo).M(0.0, 0.0, 18.0), U.Pion(skala, kresl, wars).Srodek()), "Tlo1", "Linia", 8.0));
		border.Poz(HorizontalAlignment.Left, VerticalAlignment.Bottom).M(12.0, 0.0, 12.0, 12.0);
		Children.Add(border);
		cof = U.P("Cofnij punkt", null, M.Cofnij);
		got = U.P("Gotowe", "ok", M.Zakoncz, Rodzaj.Glowny);
		Przycisk przycisk = U.P("Anuluj", null, M.Anuluj);
		pasek = U.Ramka(U.Zawin(pod.Srodek(), pom.Srodek(), cof, got, przycisk), "Tlo1", "Bursztyn", 10.0);
		pasek.HorizontalAlignment = HorizontalAlignment.Center;
		pasek.Wid(w: false);
		Szukaj = new SzukajMapa(M);
		gora.Children.Add(Szukaj);
		gora.Children.Add(pasek.M(0.0, 8.0));
		gora.Poz(HorizontalAlignment.Center, VerticalAlignment.Top).M(64.0, 12.0, 64.0);
		Children.Add(gora);
		brak = U.Ramka(U.Pion(U.T("Brak podkładu mapy", 16.0, "Bursztyn", gruby: true), U.T("Serwer map GUGiK nie odpowiada albo nie ma internetu. Siatka, rozstawienie i konta działają dalej.", 14.0).Wmax(360.0)), "Tlo1", "Bursztyn", 10.0, "Bursztyn");
		brak.Margin = new Thickness(0.0, 0.0, 0.0, 8.0);
		brak.Wid(w: false);
		nakl.Children.Add(zgl);
		nakl.Children.Add(roz);
		nakl.Children.Add(brak);
		nakl.Poz(HorizontalAlignment.Left, VerticalAlignment.Top).M(12.0, 12.0);
		Children.Add(nakl);
		M.Klik += (string r, string i) =>
		{
			mini?.Klik(r, i, M.OstKlik.la, M.OstKlik.lo);
		};
		M.Prawy += (double a, double o) =>
		{
			Menu(a, o);
		};
		M.DwaKlik += (double a, double o) =>
		{
			if (Okno.Ja.Sztab.Teraz != "mapa")
			{
				Pelna();
			}
			else
			{
				M.Zblizenie(1.0, M.Na(a, o));
			}
		};
		M.StanZmieniony += Stan;
		M.Ruch += (double a, double o) =>
		{
			mgrs.Text = Geo.Mgrs(a, o);
			geo.Text = Geo.Dd(a, o);
			Skala();
		};
		SizeChanged += delegate
		{
			Szukaj.Width = Math.Clamp(ActualWidth - ((ActualWidth > 1100.0) ? 760.0 : 150.0), 200.0, 480.0);
			Szukaj.Wid(ActualWidth > 330.0);
			wars.TextWrapping = TextWrapping.Wrap;
			wars.MaxWidth = ((ActualWidth < 480.0) ? Math.Max(70.0, ActualWidth - 270.0) : 400.0);
			Skala();
			mgrs.Text = Geo.Mgrs(M.Lat, M.Lon);
			geo.Text = Geo.Dd(M.Lat, M.Lon);
		};
		Stan();
	}

	private static Przycisk Nz(string i, string t, Action k)
	{
		Przycisk przycisk = U.P("", i, k).Dymek(t);
		double num = (przycisk.Height = 42.0);
		double width = num;
		przycisk.Width = width;
		przycisk.Margin = new Thickness(0.0, 0.0, 0.0, 5.0);
		return przycisk;
	}

	private void Skala()
	{
		double num = M.MetryNaPx * 110.0;
		double num2 = Math.Pow(10.0, Math.Floor(Math.Log10(Math.Max(1.0, num))));
		double num3;
		if (num / num2 >= 5.0)
		{
			num3 = 5.0 * num2;
		}
		else
		{
			num3 = ((num / num2 >= 2.0) ? (2.0 * num2) : num2);
		}
		skala.Text = Geo.M(num3).Replace(",00", "");
		kresl.Width = num3 / M.MetryNaPx;
	}

	private void Stan()
	{
		pasek.Wid(M.Podpowiedz != null);
		pod.Text = M.Podpowiedz ?? "";
		pom.Text = ((M.Rysuje || M.Mierzy) ? M.Pomiar : "");
		cof.Wid(M.Rysuje || M.Mierzy);
		got.Wid(M.Rysuje);
		miarka.Aktywny = M.Mierzy;
		siat.Aktywny = M.SiatkaMgrs;
		brak.Wid(M.BrakPodkladu && M.Podpowiedz == null);
		wars.Text = ((M.Warstwa == "orto") ? "Ortofotomapa" : "Topograficzna") + " © GUGiK, geoportal.gov.pl";
	}

	public void Wycentruj()
	{
		int r = M.Ruchy;
		Operacja operacja = M.D?.operacja;
		if (operacja == null || !operacja.lat.HasValue)
		{
			return;
		}
		Dispatcher.BeginInvoke((Action)(() =>
		{
			if (M.Ruchy == r)
			{
				Rejon();
			}
		}), DispatcherPriority.Background);
	}

	private static void Pelna()
	{
		if (Okno.Ja.Sztab.Teraz != "mapa")
		{
			Okno.Ja.Sztab.Idz("mapa");
		}
		else
		{
			Okno.Ja.PelnyEkran = !Okno.Ja.PelnyEkran;
		}
	}

	public void Tryb(bool duza)
	{
		((Ikona)pel.Content).Nazwa = "pelny";
		pel.Dymek(duza ? "Cały ekran (F11)" : "Duża mapa (M)");
	}

	private void Menu(double a, double o)
	{
		StackPanel l = new StackPanel
		{
			MinWidth = 230.0
		};
		Popup p = new Popup
		{
			Placement = PlacementMode.MousePoint,
			StaysOpen = false,
			AllowsTransparency = true,
			Child = U.Ramka(l, "Tlo1", "Linia", 3.0, "Bursztyn")
		};
		((FrameworkElement)p.Child).LayoutTransform = new ScaleTransform(Okno.Skala, Okno.Skala);
		l.Children.Add(U.Mono(Geo.Mgrs(a, o), 15.0, "Aktywny").M(12.0, 6.0, 12.0, 6.0));
		if (Sztab.D.Dowodzi && M.D?.operacja != null)
		{
			if (M.D.operacja.stan == "trwa")
			{
				W("rozkazy", "Wydaj rozkaz w to miejsce", () =>
				{
					RozkazMini.Otworz(null, null, a, o);
				});
			}
			W("punkt", "Dodaj punkt", () =>
			{
				MapaW.PunktDialog("punkt", a, o);
			});
			if (M.D.jednostki.Count > 0)
			{
				W("jednostki", "Ustaw tu formację", () =>
				{
					MapaW.JednostkaDialog(a, o);
				});
			}
		}
		W("mapa", "Zapisz mapę na wyjazd", StrazW.Wyjazd);
		W("kopiuj", "Kopiuj współrzędne", () =>
		{
			try
			{
				Clipboard.SetText(Geo.Mgrs(a, o) + "  (" + Geo.Dd(a, o) + ")");
				Okno.Ja.Komunikat("Skopiowano: " + Geo.Mgrs(a, o));
			}
			catch (ExternalException)
			{
			}
		});
		p.IsOpen = true;
		void W(string i, string t, Action k)
		{
			Przycisk przycisk = U.P(t, i, () =>
			{
				p.IsOpen = false;
				k();
			}, Rodzaj.Wiersz);
			przycisk.HorizontalContentAlignment = HorizontalAlignment.Left;
			przycisk.MinHeight = 38.0;
			l.Children.Add(przycisk);
		}
	}

	public static void Slownik()
	{
		(string, string)[] z = new (string, string)[9]
		{
			("M", "duża mapa"),
			("F11", "cały ekran"),
			("Ctrl+F", "szukaj ulicy"),
			("R", "wydaj rozkaz"),
			("P", "dodaj punkt"),
			("Spacja", "środek na rejonie operacji"),
			("+  −", "przybliż, oddal"),
			("F9", "tryb nocny"),
			("Esc", "zamknij okienko, wróć")
		};
		Okno.Ja.Dialog("Skróty wojskowe i klawisze", "tarcza", U.Siatka("1.45*,22,1*", null, L("NA MAPIE I W ROZKAZACH", Wojsko.Slownik, 82.0), null, L("KLAWISZE NA MAPIE", z, 66.0)), 860.0);
		static StackPanel L(string t, IEnumerable<(string, string)> enumerable, double w)
		{
			StackPanel stackPanel = U.Pion(U.T(t, 14.0, "Bursztyn", gruby: true).M(0.0, 0.0, 0.0, 6.0));
			foreach (var (t2, t3) in enumerable)
			{
				stackPanel.Children.Add(U.Siatka("auto,*", null, U.T(t2, 15.0, "Aktywny", gruby: true, zawin: false).Wmin(w), U.T(t3, 15.0)).M(0.0, 2.0, 0.0, 2.0));
			}
			return stackPanel;
		}
	}

	public void Rejon()
	{
		Operacja operacja = M.D?.operacja;
		if (operacja != null)
		{
			double? lat = operacja.lat;
			if (lat.HasValue)
			{
				double valueOrDefault = lat.GetValueOrDefault();
				double? lon = operacja.lon;
				if (lon.HasValue)
				{
					double valueOrDefault2 = lon.GetValueOrDefault();
					double num = (double)operacja.promien / 111000.0;
					double num2 = num / Math.Cos(valueOrDefault * Math.PI / 180.0);
					M.Pokaz(new double[2][]
					{
						new double[2]
						{
							valueOrDefault - num,
							valueOrDefault2 - num2
						},
						new double[2]
						{
							valueOrDefault + num,
							valueOrDefault2 + num2
						}
					});
					return;
				}
			}
		}
		Okno.Ja.Komunikat("Nie ma jeszcze współrzędnych operacji.");
	}

	public void PokazRozkaz(string dla, string obszar, double? la, double? lo, string tresc)
	{
		if (mini == null)
		{
			mini = new RozkazMini(naMapie: true, ZamknijRozkaz);
			roz.Content = U.Ramka(U.Pion(U.Siatka("auto,*,auto", null, new Ikona("rozkazy", 20.0).Kol("Bursztyn").M(0.0, 0.0, 8.0), U.N("ROZKAZ", 16.0), U.P("", "x", ZamknijRozkaz, Rodzaj.Duch).Dymek("Zamknij (Esc)")).M(0.0, -6.0, -6.0, 4.0), mini), "Tlo1", "Linia", 12.0, "Bursztyn").M(0.0, 0.0, 0.0, 8.0);
			U.Pojaw(roz, 120.0);
		}
		mini.Ustaw(dla, obszar, la, lo, tresc);
	}

	public bool ZamknijRozkaz(bool _)
	{
		bool result = mini != null;
		ZamknijRozkaz();
		return result;
	}

	private void ZamknijRozkaz()
	{
		mini = null;
		roz.Content = null;
		M.CelRozkazu = null;
		M.InvalidateVisual();
	}

	public void Zgloszenia()
	{
		List<ZglD> list = (Sztab.D.Dowodzi ? Sztab.D.zgloszenia.FindAll((ZglD z) => z.stan == "czeka") : new List<ZglD>());
		list.Sort((ZglD a, ZglD b) => (a.pilne == b.pilne) ? a.czas.CompareTo(b.czas) : b.pilne.CompareTo(a.pilne));
		string text = ((list.Count == 0) ? "" : (list[0].id + list.Count)) + Motyw.Nocny;
		if (!(text == slad))
		{
			slad = text;
			zgl.Content = ((list.Count == 0) ? null : SluzbyW.Karta(list[0], mala: true, (list.Count > 1) ? ("1 z " + list.Count) : null).M(0.0, 0.0, 0.0, 8.0));
		}
	}

	public MapaPanel Do(Panel rodzic, double lewy = 12.0, double gorny = 66.0)
	{
		nakl.Margin = new Thickness(lewy, gorny, 0.0, 0.0);
		Przeniesiona = Parent != rodzic;
		if (Parent is Panel panel)
		{
			panel.Children.Remove(this);
		}
		rodzic.Children.Insert(0, this);
		return this;
	}
}
