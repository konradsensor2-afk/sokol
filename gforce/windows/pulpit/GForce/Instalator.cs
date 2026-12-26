using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace GForce;

public sealed class Instalator : Grid
{
	private sealed class Pasek : FrameworkElement
	{
		private double ile;

		public double Ile
		{
			get
			{
				return ile;
			}
			set
			{
				ile = value;
				InvalidateVisual();
			}
		}

		public Pasek()
		{
			Height = 30.0;
			Motyw.Sledz(this);
		}

		protected override void OnRender(DrawingContext d)
		{
			double actualWidth = ActualWidth;
			double actualHeight = ActualHeight;
			d.DrawRectangle(Motyw.B("Pole"), new Pen(Motyw.B("Linia"), 1.5), new Rect(0.0, 0.0, actualWidth, actualHeight));
			int num = 48;
			double num2 = (actualWidth - 8.0) / (double)num;
			for (int i = 0; (double)i < (double)num * ile; i++)
			{
				d.DrawRectangle(Motyw.B(((double)i > (double)num * ile - 3.0 && ile < 1.0) ? "Bursztyn" : "Aktywny"), null, new Rect(4.0 + (double)i * num2 + 1.0, 4.0, Math.Max(1.0, num2 - 2.0), actualHeight - 8.0));
			}
		}
	}

	private readonly bool usuwanie;

	private string rola = "glowny";

	private string folder;

	private bool pulpit = true;

	private bool danePrecz;

	private readonly (string wersja, string folder, string rola) byla = Silnik.Zainstalowana();

	private readonly Grid srodek = new Grid();

	private readonly StackPanel kroki = new StackPanel
	{
		Orientation = Orientation.Horizontal
	};

	private readonly Border dol = new Border();

	public static bool Pracuje;

	private bool maKonto;

	private static readonly (string r, string ikona, string opis, string[] punkty)[] Rodzaje = new (string, string, string, string[])[3]
	{
		("glowny", "serwer", "Komputer, który prowadzi sztab.", new string[3] { "Konta, operacje i mapy", "Łączą się z nim telefony i komputery", "Tylko jeden w całym sztabie" }),
		("zapasowy", "tarcza", "Drugi komputer z kopią danych.", new string[3] { "Kopiuje dane z serwera głównego", "Przejmuje pracę, gdy główny padnie", "Osobny komputer w tej samej sieci" }),
		("sztabowiec", "sztab", "Program do pracy w sztabie.", new string[3] { "Sam znajduje serwer główny", "Zakładasz konto: login i hasło", "Dowolna liczba komputerów" })
	};

	private bool zalozone;

	private string[] Nazwy
	{
		get
		{
			if (!usuwanie)
			{
				if (rola == "glowny" && (!maKonto || zalozone))
				{
					return new string[5] { "Start", "Ustawienia", "Instalacja", "Konto", "Gotowe" };
				}
				return new string[4] { "Start", "Ustawienia", "Instalacja", "Gotowe" };
			}
			return new string[2] { "Usuwanie", "Gotowe" };
		}
	}

	public Instalator(string r, bool usuwanie)
	{
		this.usuwanie = usuwanie;
		rola = r ?? byla.rola ?? "glowny";
		string item = byla.folder;
		folder = ((item != null && item.Length > 0) ? item : Silnik.Domyslny);
		SetResourceReference(Panel.BackgroundProperty, "Teren");
		Border border = new Border
		{
			Opacity = 0.35
		};
		border.SetResourceReference(Border.BackgroundProperty, "Tlo0");
		Children.Add(border);
		StackPanel stackPanel = U.Poziom(new Sokol(120.0).Kol("Tekst").M(0.0, 0.0, 24.0).Srodek(), U.Pion(U.Poziom(U.N("SOKÓŁ ", 46.0), U.N("G-FORCE", 46.0, "Bursztyn")), U.T("SZTAB DOWODZENIA", 19.0, "Mut", gruby: true)).Srodek());
		Grid e = U.Siatka("auto,*,auto", null, stackPanel, null, U.Pion(U.T(usuwanie ? "ODINSTALOWANIE" : "INSTALATOR", 17.0, "Mut", gruby: true, zawin: false).Poz(HorizontalAlignment.Right), U.Mono("V12  •  WERSJA " + App.Wersja, 15.0, "Mut").Poz(HorizontalAlignment.Right)).Srodek());
		Grid grid = new Grid
		{
			Children = 
			{
				(UIElement)new PlytaTlo
				{
					Nag = false
				},
				(UIElement)U.Siatka("*", "*,auto", srodek.M(44.0, 34.0, 44.0, 20.0), dol.M(44.0, 0.0, 44.0, 30.0))
			}
		};
		Grid grid2 = U.Siatka("*", "auto,auto,auto,*", e.M(0.0, 0.0, 0.0, 22.0), new PasOstrzegawczy(8.0), kroki.M(0.0, 22.0, 0.0, 18.0), grid);
		grid2.MaxWidth = 1260.0;
		grid2.MaxHeight = 860.0;
		grid2.Margin = new Thickness(40.0, 26.0, 40.0, 34.0);
		Children.Add(grid2);
		if (usuwanie)
		{
			Usuwanie();
		}
		else
		{
			Witaj();
		}
	}

	private void Witaj()
	{
		StackPanel l = U.Pion();
		foreach (var (i, t, o) in new (string, string, string)[4] { ("mapa", "Mapa, ludzie i rozkazy", "Wszystko na jednym ekranie sztabu"), ("telefon", "Telefony zespołu", "Aplikacja, SOS i Strażnik Połączenia"), ("logistyka", "Magazyn i apteczki", "Terminy, przeglądy, wydania"), ("dziennik", "Raport i odtwarzanie", "Wydruk i protokół dla służb") })
		{
			l.Children.Add(U.Siatka("auto,*", null, new Ikona(i, 34.0).Kol("Bursztyn").M(0.0, 0.0, 16.0), U.Pion(U.T(t, 19.0, "Tekst", gruby: true), U.T(o, 16.0, "Mut")).Srodek()).M(0.0, 0.0, 0.0, 18.0));
		}
		Ekran(0, "Witaj w Sokół G-Force V12", "Sztab dowodzenia dla zespołów poszukiwawczych i ratowniczych.", U.Siatka("1.45*,36,1*", null, new PokazZdjec(Materialy.Pakiet), null, l.Srodek()), Anuluj(), U.P("Film", "start", () =>
		{
			Materialy.Otworz(Materialy.Pakiet, "film.html");
		}), U.P("Zdjęcia", "foto", () =>
		{
			Materialy.Otworz(Materialy.Pakiet, "index.html");
		}), U.P("Certyfikat", "tarcza", () =>
		{
			Materialy.Otworz(Materialy.Pakiet, "Certyfikat.pdf");
		}), Dalej("Zaczynamy", Rodzaj1));
	}

	private void Ekran(int nr, string tytul, string opis, UIElement e, params UIElement[] guziki)
	{
		kroki.Children.Clear();
		string[] nazwy = Nazwy;
		for (int i = 0; i < nazwy.Length; i++)
		{
			bool flag = i < nr;
			bool flag2 = i == nr;
			Grid grid = new Grid
			{
				Width = 34.0,
				Height = 34.0
			};
			Ellipse ellipse = new Ellipse
			{
				StrokeThickness = 2.0
			};
			ellipse.SetResourceReference(Shape.StrokeProperty, (flag | flag2) ? "Bursztyn" : "Linia");
			ellipse.SetResourceReference(Shape.FillProperty, flag2 ? "Bursztyn" : "Tlo1");
			grid.Children.Add(ellipse);
			grid.Children.Add(flag ? ((FrameworkElement)new Ikona("ok", 18.0).Kol("Bursztyn").Poz(HorizontalAlignment.Center, VerticalAlignment.Center)) : ((FrameworkElement)U.T((i + 1).ToString(), 17.0, flag2 ? "NaAktywnym" : "Mut", gruby: true, zawin: false).Poz(HorizontalAlignment.Center, VerticalAlignment.Center)));
			kroki.Children.Add(grid);
			kroki.Children.Add(U.T(nazwy[i], 17.0, flag2 ? "Tekst" : "Mut", gruby: true, zawin: false).M(10.0, 0.0, (i < nazwy.Length - 1) ? 14 : 0).Srodek());
			if (i < nazwy.Length - 1)
			{
				Border border = new Border
				{
					Width = 46.0,
					Height = 2.0,
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness(0.0, 0.0, 14.0, 0.0)
				};
				border.SetResourceReference(Border.BackgroundProperty, flag ? "Bursztyn" : "Linia");
				kroki.Children.Add(border);
			}
		}
		srodek.Children.Clear();
		srodek.Children.Add(U.Siatka("*", "auto,*", U.Pion(U.N(tytul, 34.0), (opis == null) ? null : U.T(opis, 18.0, "Mut").M(0.0, 4.0)).M(0.0, 0.0, 0.0, 24.0), U.Przewin(e)));
		foreach (Przycisk item in guziki.OfType<Przycisk>())
		{
			item.MinHeight = 52.0;
			item.MinWidth = 150.0;
			item.FontSize = 18.0;
		}
		UIElement[] source = ((guziki.Length > 1) ? guziki[..^1] : Array.Empty<UIElement>());
		dol.Child = ((guziki.Length == 0) ? null : U.Siatka("*,auto", null, U.Poziom(source.Select((UIElement x) =>
		{
			if (x is FrameworkElement frameworkElement)
			{
				frameworkElement.Margin = new Thickness(0.0, 0.0, 10.0, 0.0);
			}
			return x;
		}).ToArray()), guziki[^1]));
		U.Pojaw(srodek);
	}

	private static Przycisk Dalej(string t, Action k)
	{
		Przycisk przycisk = U.P(t, "prawo", k, Rodzaj.Glowny);
		przycisk.MinWidth = 220.0;
		przycisk.IsDefault = true;
		return przycisk;
	}

	private static Przycisk Anuluj()
	{
		return U.P("Anuluj", null, () =>
		{
			Okno.Ja.Close();
		});
	}

	private static string Naz(string r)
	{
		if (!(r == "zapasowy"))
		{
			if (r == "sztabowiec")
			{
				return "Program sztabowca";
			}
			return "Serwer główny";
		}
		return "Serwer zapasowy";
	}

	private static ControlTemplate Goly()
	{
		FrameworkElementFactory visualTree = new FrameworkElementFactory(typeof(ContentPresenter));
		return new ControlTemplate(typeof(Button))
		{
			VisualTree = visualTree
		};
	}

	private void Wybor()
	{
		Grid g = new Grid();
		for (int i = 0; i < 3; i++)
		{
			g.ColumnDefinitions.Add(new ColumnDefinition());
		}
		List<Button> ks = new List<Button>();
		for (int j = 0; j < 3; j++)
		{
			string r = Rodzaje[j].r;
			Button button = new Button
			{
				Template = Goly(),
				Cursor = Cursors.Hand,
				FocusVisualStyle = null,
				HorizontalContentAlignment = HorizontalAlignment.Stretch,
				Margin = new Thickness((j != 0) ? 9 : 0, 0.0, (j != 2) ? 9 : 0, 0.0)
			};
			AutomationProperties.SetName(button, Naz(r));
			button.Click += delegate
			{
				Wez();
			};
			button.GotKeyboardFocus += delegate
			{
				Wez();
			};
			Grid.SetColumn(button, j);
			ks.Add(button);
			g.Children.Add(button);
			void Wez()
			{
				if (!(rola == r))
				{
					rola = r;
					Ekran(0, "Co instalujemy na tym komputerze?", null, g, Anuluj(), Dalej("Dalej", Ustawienia1));
					Rysuj();
				}
			}
		}
		Rysuj();
		Ekran(0, "Co instalujemy na tym komputerze?", null, g, Anuluj(), Dalej("Dalej", Ustawienia1));
		void Rysuj()
		{
			for (int k = 0; k < 3; k++)
			{
				(string r, string ikona, string opis, string[] punkty) tuple = Rodzaje[k];
				string item = tuple.r;
				string item2 = tuple.ikona;
				string item3 = tuple.opis;
				string[] item4 = tuple.punkty;
				bool flag = item == rola;
				StackPanel stackPanel = U.Pion(U.Siatka("*,auto", null, new Ikona(item2, 60.0).Kol(flag ? "Bursztyn" : "Mut").Poz(HorizontalAlignment.Left), flag ? new Ikona("ok", 34.0).Kol("Bursztyn").Poz(HorizontalAlignment.Right, VerticalAlignment.Top) : null), U.T(Naz(item), 24.0, "Tekst", gruby: true).M(0.0, 10.0, 0.0, 2.0), U.T(item3, 17.0, "Mut").M(0.0, 0.0, 0.0, 12.0));
				string[] array = item4;
				foreach (string t in array)
				{
					stackPanel.Children.Add(U.Siatka("auto,*", null, new Ikona("ok", 18.0).Kol(flag ? "Bursztyn" : "Mut").M(0.0, 0.0, 10.0), U.T(t)).M(0.0, 0.0, 0.0, 8.0));
				}
				Border border = new Border
				{
					Child = stackPanel,
					Padding = new Thickness(22.0, 16.0, 18.0, 10.0),
					BorderThickness = new Thickness((!flag) ? 1 : 3),
					Margin = new Thickness((!flag) ? 2 : 0)
				};
				border.SetResourceReference(Border.BackgroundProperty, flag ? "Panel2" : "Pole");
				border.SetResourceReference(Border.BorderBrushProperty, flag ? "Bursztyn" : "Linia");
				ks[k].Content = border;
			}
		}
	}

	private void Rodzaj1()
	{
		if (byla.wersja == null)
		{
			Wybor();
			return;
		}
		if (byla.wersja != null && byla.rola != rola)
		{
			Ekran(0, "To inny instalator", null, U.Ramka(U.Pion(U.T($"Na tym komputerze jest już: {Naz(byla.rola)}. Ten instalator to: {Naz(rola)}.", 20.0, "Tekst", gruby: true), U.T("Użyj właściwego instalatora albo najpierw odinstaluj program w ustawieniach Windows. Konta i operacje zostaną.", 18.0, "Mut").M(0.0, 10.0)), "Panel2", "Linia", 26.0, "Bursztyn"), Anuluj());
			return;
		}
		string text = rola;
		(string, string, string[]) valueTuple;
		if (text == "zapasowy")
		{
			valueTuple = ("tarcza", "Drugi komputer, który trzyma kopię danych.", new string[3] { "Kopiuje konta, operacje i zdjęcia z serwera głównego", "Sam przejmuje pracę, gdy główny przestanie działać", "Instalujesz go na osobnym komputerze w tej samej sieci" });
		}
		else
		{
			valueTuple = ((!(text == "sztabowiec")) ? ("serwer", "Komputer, który prowadzi sztab.", new string[3] { "Tu są konta, operacje i mapy", "Łączą się z nim telefony i komputery sztabu", "Na końcu zakładasz konto administratora" }) : ("sztab", "Program do pracy w sztabie.", new string[3] { "Sam znajduje serwer główny w sieci", "Zakładasz konto: login i hasło", "Zaczynasz pracę, gdy sztab zatwierdzi konto" }));
		}
		string item = valueTuple.Item1;
		string item2 = valueTuple.Item2;
		string[] item3 = valueTuple.Item3;
		StackPanel stackPanel = U.Pion(U.T(item2, 21.0, "Tekst", gruby: true).M(0.0, 0.0, 0.0, 20.0));
		string[] array = item3;
		foreach (string t in array)
		{
			stackPanel.Children.Add(U.Siatka("auto,*", null, new Ikona("ok", 24.0).Kol("Bursztyn").M(0.0, 0.0, 16.0), U.T(t, 19.0)).M(0.0, 0.0, 0.0, 14.0));
		}
		if (byla.wersja != null)
		{
			stackPanel.Children.Add(U.Ramka(U.T($"Jest już wersja {byla.wersja}. Instalator wgra {App.Wersja}. Konta i operacje zostają.", 17.0, "Tekst", gruby: true), "Panel2", "Linia", 14.0, "Bursztyn").M(0.0, 10.0));
		}
		Ekran(0, Naz(rola), null, U.Siatka("auto,54,*", null, U.Ramka(new Ikona(item, 190.0).Kol("Bursztyn"), "Pole", "Linia", 38.0), null, stackPanel.Srodek()), Anuluj(), Dalej("Dalej", Ustawienia1));
	}

	private void Ustawienia1()
	{
		TextBox f = U.Tx(folder, "", 200);
		f.IsReadOnly = byla.wersja != null;
		f.MinHeight = 46.0;
		Przycisk przycisk = U.P("Zmień", "plik", () =>
		{
			OpenFolderDialog openFolderDialog = new OpenFolderDialog
			{
				InitialDirectory = (Directory.Exists(folder) ? folder : null)
			};
			if (openFolderDialog.ShowDialog() == true)
			{
				f.Text = (openFolderDialog.FolderName.EndsWith("SOKOL G-Force") ? openFolderDialog.FolderName : System.IO.Path.Combine(openFolderDialog.FolderName, "SOKOL G-Force"));
			}
		});
		przycisk.IsEnabled = byla.wersja == null;
		CheckBox c = U.Ptak("Skrót na pulpicie", pulpit);
		c.FontSize = 18.0;
		List<(string, string, string)> list = new List<(string, string, string)> { ("sztab", "Program", (rola == "sztabowiec") ? "Połączy się z serwerem sztabu" : "Sztab dowodzenia na tym komputerze") };
		if (rola != "sztabowiec")
		{
			list.Add(("serwer", "Serwer", "Włącza się razem z Windows"));
			list.Add(("baza", "Dane", Silnik.Dane));
			list.Add(("klodka", "Sieć", "Zapora Windows przepuści tylko sieć lokalną i VPN"));
		}
		StackPanel stackPanel = U.Pion();
		foreach (var (nazwa, t, t2) in list)
		{
			stackPanel.Children.Add(U.Siatka("auto,*", null, new Ikona(nazwa, 34.0).Kol("Bursztyn").M(0.0, 0.0, 18.0), U.Pion(U.T(t, 18.0, "Tekst", gruby: true), U.T(t2, 16.0, "Mut")).Srodek()).M(0.0, 0.0, 0.0, 16.0));
		}
		Ekran(1, "Ustawienia", "Sprawdź i naciśnij „Zainstaluj”.", U.Siatka("1.15*,46,1*", null, U.Pion(U.Pole("Folder programu", U.Siatka("*,8,auto", null, f, null, przycisk)), c.M(0.0, 12.0)), null, stackPanel), U.P("Wstecz", "lewo", Rodzaj1), Dalej((byla.wersja != null) ? "Aktualizuj" : "Zainstaluj", () =>
		{
			string text = f.Text.Trim().TrimEnd('\\');
			if (!System.IO.Path.IsPathFullyQualified(text) || text.Length < 4 || text.IndexOfAny(System.IO.Path.GetInvalidPathChars()) >= 0 || text.Contains('"'))
			{
				Okno.Ja.Komunikat("Podaj pełną ścieżkę folderu, na przykład D:\\SOKOL G-Force.", blad: true);
			}
			else
			{
				folder = text;
				pulpit = c.IsChecked == true;
				Instaluj();
			}
		}));
	}

	private async Task Instaluj()
	{
		Pracuje = true;
		string[] nz = Silnik.Kroki(rola);
		TextBlock proc = U.N("0%", 74.0, "Bursztyn");
		Pasek pas = new Pasek();
		(ContentControl i, TextBlock t)[] wi = nz.Select((string t) => (i: new ContentControl(), t: U.T(t, 20.0, "Mut", gruby: true))).ToArray();
		StackPanel stackPanel = U.Pion();
		(ContentControl, TextBlock)[] array = wi;
		for (int num = 0; num < array.Length; num++)
		{
			var (contentControl, e) = array[num];
			stackPanel.Children.Add(U.Siatka("44,*", null, contentControl, e.Srodek()).M(0.0, 0.0, 0.0, 16.0));
		}
		St(0, 0.0);
		Ekran(2, (byla.wersja != null) ? "Aktualizuję" : "Instaluję", "Nie wyłączaj komputera. To potrwa kilka minut.", U.Pion(U.Siatka("auto,30,*", null, proc, null, pas.Srodek()).M(0.0, 0.0, 0.0, 24.0), U.Siatka("1*,30,1.25*", null, stackPanel, null, new PokazZdjec(Materialy.Pakiet))));
		Silnik s = new Silnik(rola, folder, pulpit);
		long ost = 0L;
		s.Postep = (int k, double p) =>
		{
			if (!(p < 1.0) || Environment.TickCount64 - ost >= 40)
			{
				ost = Environment.TickCount64;
				Dispatcher.BeginInvoke((Action)(() =>
				{
					St(k, p);
				}));
			}
		};
		try
		{
			await Task.Run((Action)s.Instaluj);
			St(nz.Length - 1, 1.0);
			await Task.Delay(500);
		}
		catch (IOException ex)
		{
			Pracuje = false;
			Blad(ex.Message, s.Cofnieto);
			return;
		}
		Pracuje = false;
		Klient.Rola = rola;
		if (rola == "glowny")
		{
			try
			{
				maKonto = (await Klient.Stan(lokalnie: true)).skonfigurowany;
			}
			catch (BladApi bladApi)
			{
				Blad(bladApi.Message, cof: false);
				return;
			}
		}
		if (rola == "glowny" && !maKonto)
		{
			Konto();
		}
		else
		{
			Gotowe();
		}
		void St(int k, double p)
		{
			for (int i = 0; i < wi.Length; i++)
			{
				ContentControl item = wi[i].i;
				string nazwa;
				if (i < k || p >= 1.0)
				{
					nazwa = "ok";
				}
				else
				{
					nazwa = ((i == k) ? "start" : "kropki");
				}
				Ikona e2 = new Ikona(nazwa, 26.0);
				string k2;
				if (i < k || p >= 1.0)
				{
					k2 = "Zielony";
				}
				else
				{
					k2 = ((i == k) ? "Bursztyn" : "Mut");
				}
				item.Content = e2.Kol(k2).Poz(HorizontalAlignment.Left);
				wi[i].t.Kol((i <= k) ? "Tekst" : "Mut");
			}
			proc.Text = $"{p * 100.0:F0}%";
			pas.Ile = p;
		}
	}

	private void Blad(string t, bool cof)
	{
		Ekran(2, "Nie udało się", cof ? "Instalator cofnął zmiany. Dane są bezpieczne." : "Zmian nie udało się cofnąć do końca. Uruchom ponownie komputer i spróbuj jeszcze raz.", U.Ramka(U.Pion(U.T(t, 20.0, "Tekst", gruby: true), U.T("Dziennik: " + System.IO.Path.Combine(Silnik.Dane, "dziennik", "instalator.log"), 15.0, "Mut").M(0.0, 12.0)), "Panel2", "Linia", 24.0, "Czerwony"), Anuluj(), Dalej("Spróbuj ponownie", Rodzaj1));
	}

	private void Konto()
	{
		var (e, przycisk) = Start.FormularzAdmina(() =>
		{
			maKonto = true;
			zalozone = true;
			Gotowe();
		});
		Ekran(3, "Załóż konto administratora", "Administrator zatwierdza konta pozostałych osób. Może nim być tylko osoba, która prowadzi sztab.", e, U.P("Później, w programie", null, () =>
		{
			maKonto = false;
			Gotowe();
		}, Rodzaj.Duch), przycisk);
	}

	private void Gotowe()
	{
		StackPanel l = U.Pion();
		if (rola == "glowny")
		{
			W("serwer", "Serwer działa", "Włączy się sam razem z komputerem.");
			string t = (zalozone ? "Konto administratora gotowe" : "Konta");
			string o;
			if (zalozone)
			{
				o = "Zaloguj się loginem i hasłem, które przed chwilą podałeś.";
			}
			else
			{
				o = (maKonto ? "Zaloguj się w programie." : "Konto administratora założysz w programie.");
			}
			W("osoba", t, o);
			W("telefon", "Telefony i komputery", "Wystarczy ta sama sieć. Osoba zakłada konto, a Ty je zatwierdzasz w zakładce Zespół.");
		}
		else if (rola == "zapasowy")
		{
			W("tarcza", "Serwer zapasowy zainstalowany", "Uruchom program i połącz go z głównym.");
		}
		else
		{
			W("sztab", "Program zainstalowany", "Sam znajdzie serwer sztabu w Twojej sieci.");
			W("osoba", "Załóż konto", "Zaczniesz pracę, gdy sztab je zatwierdzi.");
		}
		CheckBox c = U.Ptak("Uruchom Sokół G-Force V12", v: true);
		c.FontSize = 18.0;
		Ekran(Nazwy.Length - 1, "Gotowe", null, U.Pion(l, c), U.P("Film instruktażowy", "start", () =>
		{
			Materialy.Otworz(Materialy.Zainstalowane(folder), "film.html");
		}), U.P("Zdjęcia i certyfikat", "foto", () =>
		{
			Materialy.Otworz(Materialy.Zainstalowane(folder), "index.html");
		}), Dalej("Zakończ", () =>
		{
			if (c.IsChecked == true)
			{
				try
				{
					Process.Start(new ProcessStartInfo(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + System.IO.Path.Combine(folder, "program", "SokolGForce.exe") + "\"")
					{
						UseShellExecute = false
					});
				}
				catch (Win32Exception x)
				{
					App.Zapisz(x);
				}
			}
			Okno.Ja.Close();
		}));
		void W(string i, string t2, string t3)
		{
			l.Children.Add(U.Siatka("auto,*", null, new Ikona(i, 44.0).Kol("Bursztyn").M(0.0, 0.0, 22.0), U.Pion(U.T(t2, 21.0, "Tekst", gruby: true), U.T(t3, 18.0, "Mut")).Srodek()).M(0.0, 0.0, 0.0, 24.0));
		}
	}

	private void Usuwanie()
	{
		CheckBox c = U.Ptak("Usuń też wszystkie dane: konta, operacje, zdjęcia i zapisy");
		c.FontSize = 18.0;
		c.Click += delegate
		{
			danePrecz = c.IsChecked == true;
		};
		Ekran(0, "Odinstalować program?", null, U.Pion(U.T((rola == "sztabowiec") ? "Program i skróty zostaną usunięte. Dane sztabu są na serwerze i zostają." : "Program, serwer i skróty zostaną usunięte. Konta i operacje zostają na komputerze i wrócą po ponownej instalacji.", 19.0).M(0.0, 0.0, 0.0, 22.0), (rola == "sztabowiec") ? null : c), Anuluj(), Przyc());
		Przycisk Przyc()
		{
			Przycisk przycisk = U.P("Odinstaluj", "kosz", null, Rodzaj.Grozny);
			przycisk.Click += delegate
			{
				if (danePrecz)
				{
					Okno.Ja.Zapytaj("Usunąć wszystkie dane?", "Znikną konta, operacje, zdjęcia i zapisy z tego komputera. Tego nie da się cofnąć.", "Usuń wszystko", delegate
					{
						Dispatcher.BeginInvoke((Func<Task>)(async () =>
						{
							await Rob();
						}));
						return Task.CompletedTask;
					}, grozne: true);
				}
				else
				{
					Rob();
				}
			};
			return przycisk;
		}
		async Task Rob()
		{
			Pracuje = true;
			Ekran(0, "Usuwam program", "Chwilę to potrwa.", new Pasek
			{
				Ile = 0.5
			});
			try
			{
				await Task.Run(() =>
				{
					Silnik.Odinstaluj(danePrecz);
				});
				Ekran(1, "Usunięto", null, U.T(danePrecz ? "Program i dane zostały usunięte z tego komputera." : ("Program został usunięty. Dane zostały w folderze " + Silnik.Dane + "."), 19.0), Dalej("Zakończ", () =>
				{
					Okno.Ja.Close();
				}));
			}
			catch (IOException ex)
			{
				Ekran(0, "Nie udało się", null, U.Ramka(U.T(ex.Message, 19.0, "Tekst", gruby: true), "Panel2", "Linia", 20.0, "Czerwony"), Anuluj(), Dalej("Spróbuj ponownie", Usuwanie));
			}
			Pracuje = false;
		}
	}
}
