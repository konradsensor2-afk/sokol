using System;
using System.Collections.Generic;
using System.Linq;
using System.Media;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace GForce;

public sealed class Sztab : Grid
{
	public static Dane D;

	public readonly MapaPanel Mapa = new MapaPanel();

	private readonly Grid tresc = new Grid();

	private readonly Dictionary<string, Widok> widoki = new Dictionary<string, Widok>();

	private readonly Dictionary<string, (Przycisk p, Border licz, TextBlock n)> menu = new Dictionary<string, (Przycisk, Border, TextBlock)>();

	public string Teraz;

	private readonly DispatcherTimer zegar = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(500L)
	};

	private readonly DispatcherTimer pob = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(1.5)
	};

	private bool trwa;

	private bool koniec;

	private int bledow;

	public bool Polaczony = true;

	private long przesuniecie;

	private readonly TextBlock godz = U.Mono("", 27.0, "Bursztyn");

	private readonly TextBlock dtg = U.Mono("", 12.0, "Mut");

	private readonly TextBlock opn = U.N("", 17.0);

	private readonly TextBlock ops = U.T("", 13.0, "Mut", gruby: true, zawin: false);

	private readonly TextBlock prawy1 = U.N("", 17.0);

	private readonly TextBlock prawy2 = U.T("", 13.0, "Mut", gruby: false, zawin: false);

	private readonly TextBlock kto = U.T("", 15.0, "Tekst", gruby: true, zawin: false);

	private readonly TextBlock rola = U.T("", 13.0, "Mut", gruby: false, zawin: false);

	private readonly TextBlock sztab = U.T("", 14.0, "Mut", gruby: true, zawin: false);

	private readonly TextBlock stan = U.T("", 13.0, "Mut", gruby: true, zawin: false);

	private readonly Ellipse lampka = U.Lampka("Zielony", 12.0);

	private readonly Portret foto = new Portret(44.0);

	private readonly Przycisk noc;

	private readonly Przycisk dzw;

	private Grid naglowek;

	private Border menuB;

	private Border naglK;

	public bool MenuNaMapie;

	private readonly StackPanel nawig = new StackPanel();

	private readonly HashSet<string> widziane = new HashSet<string>();

	private HashSet<string> odmowy;

	private static readonly (string k, string t, string i, int dla)[] Menu = new (string, string, string, int)[16]
	{
		("sztab", "Sztab", "sztab", 0),
		("mapa", "Mapa", "mapa", 0),
		("kamery", "Kamery", "kamera", 1),
		("sluzby", "Służby", "sluzby", 1),
		("misje", "Misje", "misje", 0),
		("operacja", "Operacja", "operacja", 1),
		("lobby", "Lobby", "lobby", 0),
		("jednostki", "Formacje", "jednostki", 1),
		("rozkazy", "Rozkazy", "rozkazy", 0),
		("meldunki", "Meldunki", "meldunki", 0),
		("telefony", "Telefony", "telefon", 1),
		("zespol", "Zespół", "zespol", 1),
		("logistyka", "Logistyka", "logistyka", 1),
		("lacznosc", "Łączność", "lacznosc", 0),
		("dziennik", "Dziennik", "dziennik", 1),
		("vr", "Gogle VR", "gogle", 1)
	};

	private readonly StackPanel alarmy = new StackPanel();

	private readonly DispatcherTimer syrena = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(2.2)
	};

	private long poz;

	private DateTime sladyO;

	private readonly HashSet<string> wiad = new HashSet<string>();

	private string faza;

	public static bool Cicho => Ustawienia.Czytaj("powiadomienia") != "wszystkie";

	public static long Czas => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + (Okno.Ja.Sztab?.przesuniecie ?? 0);

	public Sztab(Dane d)
	{
		D = d;
		Okno.Ja.Sztab = this;
		SetResourceReference(Panel.BackgroundProperty, "Tlo0");
		RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		RowDefinitions.Add(new RowDefinition());
		ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		ColumnDefinitions.Add(new ColumnDefinition());
		StackPanel marka = U.Poziom(new Sokol(58.0).Kol("Tekst").M(14.0, 0.0, 12.0).Srodek(), U.Pion(U.Poziom(U.N("SOKÓŁ ", 21.0), U.N("G-FORCE", 21.0, "Bursztyn")), sztab).Srodek());
		Grid grid = new Grid();
		PlytaTlo element = new PlytaTlo
		{
			Nag = false
		};
		grid.Children.Add(element);
		Grid grid2 = U.Siatka("auto,auto,auto", null, U.Pion(opn, ops).Srodek().M(18.0, 0.0, 18.0), U.Pion(godz.Poz(HorizontalAlignment.Center), dtg.Poz(HorizontalAlignment.Center)).M(18.0, 3.0, 18.0, 8.0), U.Pion(prawy1, prawy2).Srodek().M(18.0, 0.0, 18.0));
		int[] array = new int[2] { 1, 2 };
		foreach (int value in array)
		{
			Border border = new Border
			{
				Width = 1.0,
				HorizontalAlignment = HorizontalAlignment.Left,
				Margin = new Thickness(0.0, 8.0, 0.0, 12.0)
			};
			border.SetResourceReference(Border.BackgroundProperty, "Linia");
			Grid.SetColumn(border, value);
			grid2.Children.Add(border);
		}
		grid.Children.Add(grid2);
		grid.Children.Add(new PasOstrzegawczy(5.0).Poz(HorizontalAlignment.Stretch, VerticalAlignment.Bottom).M(1.0, 0.0, 10.0, 1.0));
		grid.Margin = new Thickness(10.0, 6.0, 10.0, 6.0);
		Przycisk przycisk = U.P("Alarm", "alarm", () =>
		{
			if (D.operacja == null)
			{
				Okno.Ja.Komunikat("Alarm działa podczas operacji.", blad: true);
			}
			else
			{
				NowyAlarm();
			}
		}, Rodzaj.Grozny).M(0.0, 0.0, 8.0).Srodek();
		noc = U.P("", "noc", Okno.Ja.Noc).Dymek("Tryb nocny (F9)").Srodek();
		Przycisk przycisk2 = new Przycisk(Rodzaj.Duch)
		{
			Padding = new Thickness(6.0, 3.0, 10.0, 3.0),
			Content = U.Poziom(foto.Srodek(), U.Pion(kto, rola).Srodek().M(10.0))
		};
		przycisk2.Click += delegate
		{
			Idz("karta");
		};
		przycisk2.Dymek("Moja karta");
		Grid grid3 = U.Siatka("auto,*,auto,*,auto", null, marka, null, grid, null, U.Poziom(U.Poziom(lampka, stan.M(7.0)).M(0.0, 0.0, 14.0), przycisk, dzw = U.P("", "dzwonek", Dzwonek).M(0.0, 0.0, 6.0).Srodek(), noc, U.P("", "wyloguj", () =>
		{
			Okno.Ja.Zapytaj("Wylogowanie", "Zakończyć pracę na tym komputerze?", "Wyloguj", async delegate
			{
				await Klient.Api("wyloguj", new { });
				Okno.Ja.PokazStart();
			});
		}).Dymek("Wyloguj").M(6.0, 0.0, 6.0)
			.Srodek(), przycisk2).M(0.0, 0.0, 10.0));
		grid3.SetResourceReference(Panel.BackgroundProperty, "Tlo1");
		grid3.MinHeight = 70.0;
		Grid.SetColumnSpan(grid3, 2);
		naglowek = grid3;
		Children.Add(grid3);
		Border border2 = new Border
		{
			Height = 1.0,
			VerticalAlignment = VerticalAlignment.Bottom
		};
		border2.SetResourceReference(Border.BackgroundProperty, "Linia");
		Grid.SetColumnSpan(border2, 2);
		naglK = border2;
		Children.Add(border2);
		(string, string, string, int)[] array2 = Menu;
		for (int num = 0; num < array2.Length; num++)
		{
			var (k, text, nazwa, num2) = array2[num];
			if ((num2 != 1 || d.Dowodzi) && (num2 != 2 || d.ja.super == 1))
			{
				TextBlock textBlock = U.T("", 12.0, "NaAktywnym", gruby: true, zawin: false).Poz(HorizontalAlignment.Center, VerticalAlignment.Center);
				Border border3 = new Border
				{
					Child = textBlock,
					MinWidth = 20.0,
					Height = 20.0,
					CornerRadius = new CornerRadius(10.0),
					Padding = new Thickness(5.0, 0.0, 5.0, 0.0)
				};
				border3.SetResourceReference(Border.BackgroundProperty, "Bursztyn");
				border3.Poz(HorizontalAlignment.Right, VerticalAlignment.Top);
				border3.Wid(w: false);
				Przycisk przycisk3 = new Przycisk(Rodzaj.Menu)
				{
					Padding = new Thickness(4.0, 5.0, 4.0, 5.0),
					HorizontalContentAlignment = HorizontalAlignment.Stretch
				};
				przycisk3.Content = new Grid
				{
					Children = 
					{
						(UIElement)U.Pion(new Ikona(nazwa, 25.0).Poz(HorizontalAlignment.Center), new TextBlock
						{
							Text = text,
							FontFamily = Czcionki.Tekst,
							FontSize = 14.0,
							HorizontalAlignment = HorizontalAlignment.Center,
							Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
						}),
						(UIElement)border3
					}
				};
				AutomationProperties.SetName(przycisk3, text);
				przycisk3.Click += delegate
				{
					Idz(k);
				};
				nawig.Children.Add(przycisk3);
				menu[k] = (przycisk3, border3, textBlock);
			}
		}
		Dzw();
		Border men = new Border
		{
			Child = U.Przewin(nawig),
			Width = 98.0,
			BorderThickness = new Thickness(0.0, 0.0, 1.0, 0.0)
		};
		men.SetResourceReference(Border.BackgroundProperty, "Tlo1");
		men.SetResourceReference(Border.BorderBrushProperty, "Linia");
		((ScrollViewer)men.Child).VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		Grid.SetRow(men, 1);
		menuB = men;
		Children.Add(men);
		Grid element2 = U.Siatka("*", "auto,*", alarmy, tresc);
		Grid.SetRow(element2, 1);
		Grid.SetColumn(element2, 1);
		Children.Add(element2);
		syrena.Tick += delegate
		{
			SystemSounds.Hand.Play();
		};
		foreach (WiadD item in d.wiadomosci)
		{
			wiad.Add(item.id);
		}
		przycisk.Wid(d.Dowodzi);
		SizeChanged += delegate
		{
			bool flag = ActualWidth < 1240.0;
			marka.Wid(ActualWidth > 1020.0);
			kto.Wid(!flag);
			rola.Wid(!flag);
			stan.Wid(!flag);
			men.Width = ((ActualHeight < 640.0) ? 84 : 98);
			double num4 = ((ActualHeight < 800.0) ? 0.0 : ((ActualHeight < 900.0) ? 1.0 : ((double)((ActualHeight < 960.0) ? 2 : 4))));
			foreach (Przycisk item2 in nawig.Children.OfType<Przycisk>())
			{
				item2.Padding = new Thickness(4.0, item2.IsEnabled ? num4 : Math.Min(num4, 2.0), 4.0, item2.IsEnabled ? num4 : Math.Min(num4, 2.0));
			}
			foreach (Przycisk item3 in nawig.Children.OfType<Przycisk>())
			{
				item3.MinHeight = 30.0;
			}
		};
		Mapa.M.D = d;
		double? num3 = d.operacja?.lat;
		if (num3.HasValue)
		{
			double valueOrDefault = num3.GetValueOrDefault();
			Mapa.M.Lat = valueOrDefault;
			Mapa.M.Lon = d.operacja.lon.Value;
		}
		odmowy = Odmowy();
		foreach (OdpD item4 in d.odpowiedzi.Where((OdpD o) => o.konto == d.ja.id && o.stan != "dostarczony"))
		{
			widziane.Add(item4.rozkaz);
		}
		przesuniecie = d.czas - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		zegar.Tick += delegate
		{
			Zegar();
		};
		zegar.Start();
		pob.Tick += async delegate
		{
			if (!trwa)
			{
				await Pobierz();
			}
		};
		pob.Start();
		Nasluch();
		Motyw.Zmieniony += Pasek;
		Unloaded += delegate
		{
			Koniec();
		};
		Dispatcher.BeginInvoke((Action)(() =>
		{
			Idz((LobbyW.Otwarte && !D.Dowodzi) ? "lobby" : "sztab");
			Nowe();
		}), DispatcherPriority.Loaded);
	}

	private async Task Nasluch()
	{
		while (!koniec)
		{
			try
			{
				long @int = (await Klient.Api("zmiana?od=" + D.wersja)).GetProperty("wersja").GetInt64();
				if (koniec)
				{
					break;
				}
				if (@int != D.wersja)
				{
					await Pobierz();
				}
				await Task.Delay(120);
			}
			catch (BladApi)
			{
				await Task.Delay(3000);
			}
			catch (Exception ex) when ((ex is KeyNotFoundException || ex is InvalidOperationException) ? true : false)
			{
				await Task.Delay(5000);
			}
		}
	}

	public void Koniec()
	{
		koniec = true;
		syrena.Stop();
		zegar.Stop();
		pob.Stop();
		Motyw.Zmieniony -= Pasek;
	}

	private void Dzwonek()
	{
		Ustawienia.Zapisz("powiadomienia", Cicho ? "wszystkie" : "wazne");
		Dzw();
		Okno.Ja.Komunikat(Cicho ? "Powiadomienia: tylko ważne." : "Powiadomienia: wszystkie.");
		if (Teraz == "sztab")
		{
			widoki[Teraz].Odswiez();
		}
	}

	private void Dzw()
	{
		dzw.Content = new Ikona(Cicho ? "dzwonekx" : "dzwonek");
		dzw.Dymek(Cicho ? "Powiadomienia: tylko ważne" : "Powiadomienia: wszystkie");
	}

	private static HashSet<string> Odmowy()
	{
		return (from o in D.odpowiedzi
			where o.stan == "odmowa"
			select o.rozkaz + o.konto).ToHashSet();
	}

	public void Idz(string k)
	{
		string key;
		if (!widoki.TryGetValue(k, out var value))
		{
			Dictionary<string, Widok> dictionary = widoki;
			key = k;
			Widok widok = k switch
			{
				"sztab" => (Widok)new SztabW(), 
				"mapa" => new MapaW(), 
				"kamery" => new KameryW(), 
				"sluzby" => new SluzbyW(), 
				"misje" => new MisjeW(), 
				"operacja" => new OperacjaW(), 
				"lobby" => new LobbyW(), 
				"jednostki" => new JednostkiW(), 
				"rozkazy" => new RozkazyW(), 
				"meldunki" => new MeldunkiW(), 
				"telefony" => new TelefonyW(), 
				"zespol" => new ZespolW(), 
				"logistyka" => new LogistykaW(), 
				"lacznosc" => new Lacznosc(), 
				"dziennik" => new DziennikW(), 
				"vr" => new VrW(), 
				_ => new KartaW(), 
			};
			Widok widok2 = (dictionary[key] = widok);
			value = widok2;
		}
		if (Teraz != null && Teraz != k && widoki.TryGetValue(Teraz, out var value2))
		{
			value2.Ukryto();
		}
		Teraz = k;
		foreach (KeyValuePair<string, (Przycisk, Border, TextBlock)> item in menu)
		{
			item.Deconstruct(out key, out var value3);
			string text = key;
			value3.Item1.Aktywny = text == k;
		}
		MenuNaMapie = false;
		Uklad();
		Mapa.M.Anuluj();
		if ((!(k == "sztab") && !(k == "mapa")) || 1 == 0)
		{
			Mapa.ZamknijRozkaz(_: true);
		}
		tresc.Children.Clear();
		tresc.Children.Add(value);
		value.Odswiez();
		value.Pokazano();
		U.Pojaw(value, 140.0);
	}

	public void Uklad()
	{
		bool flag = Teraz == "mapa";
		naglowek.Wid(!flag);
		naglK.Wid(!flag);
		menuB.Wid(!flag || MenuNaMapie);
		Mapa.Tryb(flag);
	}

	public bool Klawisz(KeyEventArgs e)
	{
		ModifierKeys modifiers = Keyboard.Modifiers;
		string teraz = Teraz;
		bool flag = ((teraz == "sztab" || teraz == "mapa") ? true : false);
		bool flag2 = flag;
		if (modifiers == ModifierKeys.Control && e.Key == Key.F)
		{
			if (!flag2)
			{
				Idz("mapa");
			}
			Dispatcher.BeginInvoke(new Action(Mapa.Szukaj.Pisz), DispatcherPriority.Input);
			return true;
		}
		flag = modifiers != ModifierKeys.None;
		if (!flag)
		{
			IInputElement focusedElement = Keyboard.FocusedElement;
			bool flag3 = ((focusedElement is TextBox || focusedElement is PasswordBox || focusedElement is ComboBox || focusedElement is ComboBoxItem) ? true : false);
			flag = flag3;
		}
		if (flag)
		{
			return false;
		}
		switch (e.Key)
		{
		case Key.M:
			Idz((Teraz == "mapa") ? "sztab" : "mapa");
			return true;
		case Key.R:
			if (flag2 && D.Dowodzi)
			{
				RozkazMini.Otworz();
				return true;
			}
			break;
		case Key.P:
			if (flag2 && D.Dowodzi && D.operacja != null)
			{
				MapaW.Punkt("punkt");
				return true;
			}
			break;
		case Key.Space:
			if (flag2 && !(Keyboard.FocusedElement is Przycisk))
			{
				Mapa.Rejon();
				return true;
			}
			break;
		case Key.Escape:
			if (Teraz == "mapa" && Mapa.M.Podpowiedz == null && !Okno.Ja.PelnyEkran)
			{
				Idz("sztab");
				return true;
			}
			break;
		}
		return false;
	}

	private StrazD straz = new StrazD();

	private DateTime strazO;

	private DateTime strazD;

	/// <summary>Strażnik ratowników i ludzie z radiem. Błąd nie zatrzymuje reszty programu.</summary>
	public async Task Straznik()
	{
		strazO = DateTime.Now;
		if (!D.Dowodzi || D.operacja?.stan != "trwa")
		{
			bool bylo = straz.ludzie.Count > 0;
			straz = new StrazD(); Mapa.M.Pokrycie = straz.pokrycie; Mapa.M.Radiowi = new List<RadioOsD>();
			if (bylo) Alarmy();
			return;
		}
		try
		{
			string bylo = string.Join("|", straz.ludzie.Select((StrazO x) => x.id + x.opis));
			straz = await StrazW.Pobierz();
			Mapa.M.Pokrycie = straz.pokrycie;
			if (bylo != string.Join("|", straz.ludzie.Select((StrazO x) => x.id + x.opis))) Alarmy();
			if (straz.ludzie.Any((StrazO x) => x.alarm == "cisza" || x.alarm == "bezruch") && DateTime.Now - strazD > TimeSpan.FromSeconds(60L))
			{
				strazD = DateTime.Now;
				SystemSounds.Exclamation.Play();
			}
		}
		catch (BladApi)
		{
		}
		try
		{
			Mapa.M.Radiowi = (await Klient.Api("radio")).Deserialize<RadioD>(Klient.J).ludzie;
		}
		catch (BladApi)
		{
			Mapa.M.Radiowi = new List<RadioOsD>(); // radia używa inny sztab albo serwer jest starszy
		}
		Mapa.M.InvalidateVisual();
	}

	private async Task Pozycje()
	{
		if (DateTime.Now - strazO > TimeSpan.FromSeconds(6L))
		{
			await Straznik();
		}
		if (!D.Dowodzi || D.telefony.Count == 0)
		{
			Mapa.M.Slady = new Dictionary<string, List<double[]>>();
			return;
		}
		JsonElement jsonElement = await Klient.Api("pozycje?od=" + poz);
		poz = jsonElement.GetProperty("v").GetInt64();
		bool flag = false;
		if (jsonElement.TryGetProperty("telefony", out var value))
		{
			D.telefony = value.Deserialize<List<TelD>>(Klient.J);
			flag = true;
			switch (Teraz)
			{
			case "telefony":
				widoki[Teraz].Odswiez();
				break;
			case "sztab":
				((SztabW)widoki[Teraz]).Pozycje();
				break;
			case "mapa":
				((MapaW)widoki[Teraz]).Karta();
				break;
			}
		}
		if (D.operacja?.stan != "trwa")
		{
			if (Mapa.M.Slady.Count > 0)
			{
				Mapa.M.Slady = new Dictionary<string, List<double[]>>();
				flag = true;
			}
		}
		else if (DateTime.Now - sladyO > TimeSpan.FromSeconds(12L))
		{
			sladyO = DateTime.Now;
			Mapa m = Mapa.M;
			Mapa mapa = m;
			mapa.Slady = (await Klient.Api("slady")).Deserialize<Dictionary<string, List<double[]>>>(Klient.J);
			flag = true;
		}
		if (flag)
		{
			Mapa.M.InvalidateVisual();
		}
	}

	private void Alarmy()
	{
		alarmy.Children.Clear();
		List<AlarmD> list = D.alarmy.Where((AlarmD a) => !a.odwolano.HasValue).ToList();
		foreach (AlarmD item in list)
		{
			alarmy.Children.Add(PasekAlarmu(item));
		}
		if (D.Dowodzi && D.operacja?.stan == "trwa")
		{
			foreach (StrazO item2 in straz.ludzie.Where((StrazO x) => x.alarm != "").OrderBy((StrazO x) => x.alarm == "zmiana" ? 1 : 0).Take(3))
			{
				alarmy.Children.Add(StrazW.Pasek(item2));
			}
		}
		AlarmD alarmD = list.LastOrDefault((AlarmD a) => !a.potwierdzono.HasValue && a.konto != D.ja.id && !widziane.Contains(a.id));
		if (list.Any((AlarmD a) => !a.potwierdzono.HasValue && a.konto != D.ja.id))
		{
			if (!syrena.IsEnabled)
			{
				SystemSounds.Hand.Play();
				syrena.Start();
			}
		}
		else
		{
			syrena.Stop();
		}
		if (alarmD != null)
		{
			widziane.Add(alarmD.id);
			if (!Mapa.M.Rysuje)
			{
				Okno.Ja.Dialog("ALARM", "alarm", KartaAlarmu(alarmD), 660.0);
			}
			if (Okno.Ja.WindowState == WindowState.Minimized)
			{
				Okno.Ja.WindowState = WindowState.Normal;
			}
			Okno.Ja.Activate();
		}
	}

	private UIElement PasekAlarmu(AlarmD a)
	{
		Border border = new Border();
		border.Padding = new Thickness(16.0, 7.0, 12.0, 8.0);
		UIElement[] array = new UIElement[3]
		{
			new Ikona("alarm", 28.0).Kol("NaAktywnym").M(0.0, 0.0, 14.0),
			null,
			null
		};
		UIElement[] array2 = new UIElement[2]
		{
			U.T("ALARM: " + a.nazwa, 18.0, "NaAktywnym", gruby: true, zawin: false),
			null
		};
		string text = a.tresc;
		string text2 = Geo.Hm(a.czas);
		string potwierdzil = a.potwierdzil;
		array2[1] = U.T(text + ", " + text2 + ((potwierdzil != null && potwierdzil.Length > 0) ? (". Odebrał: " + potwierdzil) : ""), 15.0, "NaAktywnym", gruby: true, zawin: false);
		array[1] = U.Pion(array2).Srodek();
		array[2] = U.Poziom(U.P("Szczegóły", "alarm", () =>
		{
			Okno.Ja.Dialog("ALARM", "alarm", KartaAlarmu(a), 660.0);
		}));
		border.Child = U.Siatka("auto,*,auto", null, array);
		border.SetResourceReference(Border.BackgroundProperty, "Czerwony");
		return border;
	}

	private UIElement KartaAlarmu(AlarmD a)
	{
		Osoba o = D.O(a.konto);
		UIElement[] array = new UIElement[6]
		{
			U.Siatka("*,auto", null, SztabW.Podpis(o, a.nazwa, 96.0), U.Mono(Geo.Hm(a.czas), 30.0, "Czerwony").Srodek()),
			null,
			null,
			null,
			null,
			null
		};
		string text = a.tresc;
		array[1] = U.T((text != null && text.Length > 0) ? text : "Wezwanie pomocy", 24.0, "Tekst", gruby: true).M(0.0, 14.0, 0.0, 8.0);
		double? lat = a.lat;
		TextBlock textBlock = ((!lat.HasValue) ? U.T("Telefon nie podał miejsca.", 16.0, "Bursztyn") : U.Mono(Geo.Mgrs(lat.GetValueOrDefault(), a.lon.Value), 20.0, "Bursztyn"));
		array[2] = textBlock;
		array[3] = U.T("Prawdziwe zagrożenie życia: zadzwoń pod 112.", 15.0, "Mut").M(0.0, 8.0, 0.0, 14.0);
		string potwierdzil = a.potwierdzil;
		array[4] = ((potwierdzil != null && potwierdzil.Length > 0) ? U.T("Odbiór potwierdził: " + potwierdzil + ", " + Geo.Hm(a.potwierdzono.Value), 15.0, "Zielony", gruby: true).M(0.0, 0.0, 0.0, 12.0) : null);
		UIElement[] array2 = new UIElement[3]
		{
			(D.Dowodzi && !a.potwierdzono.HasValue) ? U.Pa("Potwierdź odbiór", "ok", () => Z("potwierdz"), Rodzaj.Glowny) : null,
			null,
			null
		};
		lat = a.lat;
		object obj;
		if (lat.HasValue)
		{
			double x = lat.GetValueOrDefault();
			obj = U.P("Pokaż na mapie", "mapa", () =>
			{
				Okno.Ja.ZamknijDialog();
				Idz("mapa");
				Mapa.M.Idz(x, a.lon.Value, 16.5);
			});
		}
		else
		{
			obj = null;
		}
		array2[1] = (UIElement)obj;
		array2[2] = ((D.Dowodzi || a.konto == D.ja.id) ? U.Pa("Zakończ alarm", "x", () => Z("odwolaj"), Rodzaj.Grozny) : null);
		array[5] = U.Zawin(array2);
		return U.Pion(array);
		async Task Z(string co)
		{
			await Klient.Api("alarmy/" + a.id + "/" + co, new { });
			Okno.Ja.ZamknijDialog();
			await Pobierz();
		}
	}

	public void NowyAlarm()
	{
		Okno.Ja.Zapytaj("Ogłosić alarm?", "Alarm zadzwoni na wszystkich telefonach i komputerach w operacji.", "Ogłoś alarm", async (string v) =>
		{
			await Klient.Api("alarmy", new
			{
				tresc = v
			});
			await Pobierz();
		}, grozne: true, "Co się dzieje?", wymagane: true);
	}

	public void Rozmowa(string k)
	{
		Idz("sztab");
		((SztabW)widoki["sztab"]).Rozmowa(k);
	}

	public T W<T>(string k) where T : Widok
	{
		Idz(k);
		return (T)widoki[k];
	}

	public async Task Pobierz(bool pelne = false)
	{
		while (trwa)
		{
			await Task.Delay(25);
		}
		if (koniec)
		{
			return;
		}
		trwa = true;
		try
		{
			Dane dane = await Klient.PobierzDane(pelne ? 0 : D.wersja);
			if (koniec)
			{
				return;
			}
			przesuniecie = dane.czas - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
			bledow = 0;
			if (!Polaczony)
			{
				Polaczony = true;
				if (!Cicho)
				{
					Okno.Ja.Komunikat("Połączenie z serwerem wróciło.");
				}
				Pasek();
				if (Teraz == "lacznosc")
				{
					widoki[Teraz].Odswiez();
				}
			}
			if (!dane.bezzmian)
			{
				bool flag = dane.ja.rola != D.ja.rola;
				D = dane;
				Mapa.M.D = dane;
				if (flag)
				{
					Okno.Ja.Komunikat("Administrator zmienił Twoją rolę.");
					Okno.Ja.PokazSztab(dane);
					return;
				}
				Nowe();
			}
			Obraz.PilnujUsb(D.zrodla);
			await Pozycje();
		}
		catch (BladApi bladApi) when (bladApi.Kod == 401)
		{
			Okno.Ja.PokazStart(bladApi.Message);
		}
		catch (BladApi)
		{
			if (++bledow == 2)
			{
				Polaczony = false;
				Pasek();
				if (Teraz == "lacznosc")
				{
					widoki[Teraz].Odswiez();
				}
				Okno.Ja.Komunikat("Brak połączenia z serwerem. Próbuję ponownie.", blad: true);
			}
		}
		finally
		{
			trwa = false;
		}
	}

	private void Nowe()
	{
		Pasek();
		Alarmy();
		Mapa.Zgloszenia();
		foreach (ZglD zgloszenium in D.zgloszenia)
		{
			if (zgloszenium.stan == "czeka" && widziane.Add("zg" + zgloszenium.id))
			{
				SystemSounds.Exclamation.Play();
				bool flag;
				switch (Teraz)
				{
				case "sztab":
				case "mapa":
				case "sluzby":
					flag = true;
					break;
				default:
					flag = false;
					break;
				}
				if (!flag)
				{
					Okno.Ja.Komunikat(zgloszenium.sluzbanazwa + " przysyła zgłoszenie: " + zgloszenium.Tytul);
				}
			}
		}
		foreach (WiadD item in D.wiadomosci)
		{
			if (wiad.Add(item.id) && item.autor != D.ja.id && item.kanal.StartsWith("k:"))
			{
				SystemSounds.Asterisk.Play();
				if (!(Teraz == "sztab") || !(widoki["sztab"] is SztabW { CzatOtwarty: not false }))
				{
					Okno ja = Okno.Ja;
					string text = D.O(item.autor)?.Nazwa;
					string text2 = item.tresc;
					ja.Komunikat(text + ": " + ((text2 != null && text2.Length > 0) ? text2 : "przysyła plik"));
				}
			}
		}
		Mapa.M.InvalidateVisual();
		if (Teraz != null && widoki.TryGetValue(Teraz, out var value))
		{
			value.Odswiez();
		}
		string text3;
		if (D.operacja == null)
		{
			text3 = "";
		}
		else if (D.operacja.stan == "trwa")
		{
			text3 = "trwa";
		}
		else
		{
			text3 = (LobbyW.Otwarte ? "lobby" : "plan");
		}
		if (faza != null && text3 != faza)
		{
			if (text3 == "lobby" && D.lobby.All((LobD x) => x.konto != D.ja.id))
			{
				SystemSounds.Exclamation.Play();
				if (!Mapa.M.Wskazuje && !Mapa.M.Rysuje && !Okno.Ja.DialogOtwarty)
				{
					Idz("lobby");
				}
				Okno.Ja.Komunikat("Dowódca otworzył lobby operacji.");
			}
			else if (faza == "lobby" && text3 == "trwa")
			{
				SystemSounds.Exclamation.Play();
				if (Teraz == "lobby")
				{
					Idz("sztab");
				}
				if (!D.Dowodzi || !Cicho)
				{
					Okno.Ja.Komunikat("Operacja rozpoczęta.");
				}
			}
			else if (faza == "lobby" && !D.Dowodzi)
			{
				Okno.Ja.Komunikat("Dowódca zamknął lobby.");
			}
		}
		faza = text3;
		OglD oglD = D.ogloszenia.LastOrDefault((OglD x) => !x.odczytane && x.autor != D.ja.id && !widziane.Contains(x.id));
		if (oglD != null && D.Dowodzi && Cicho && oglD.rodzaj != "ważne")
		{
			widziane.Add(oglD.id);
		}
		else if (oglD != null && !Okno.Ja.DialogOtwarty && !Mapa.M.Wskazuje && !Mapa.M.Rysuje)
		{
			widziane.Add(oglD.id);
			SystemSounds.Asterisk.Play();
			Okno ja2 = Okno.Ja;
			string tytul;
			if (oglD.rodzaj == "ważne")
			{
				tytul = "Ważne ogłoszenie";
			}
			else
			{
				tytul = ((oglD.rodzaj == "ogłoszenie") ? "Ogłoszenie" : "Informacja");
			}
			ja2.Dialog(tytul, "rozkazy", LobbyW.Karta(oglD, Okno.Ja.ZamknijDialog), 600.0);
		}
		RozkazD rozkazD = (from x in D.rozkazy
			where !x.odwolany.HasValue && !widziane.Contains(x.id) && D.odpowiedzi.Any((OdpD o) =>
			{
				bool flag2 = o.rozkaz == x.id && o.konto == D.ja.id;
				if (flag2)
				{
					string text5 = o.stan;
					flag2 = ((text5 == "dostarczony" || text5 == "wysłany") ? true : false);
				}
				return flag2 && o.konto == D.ja.id && o.rozkaz == x.id;
			})
			orderby x.numer
			select x).FirstOrDefault();
		if (rozkazD != null && D.Dowodzi && Cicho)
		{
			widziane.Add(rozkazD.id);
			SystemSounds.Asterisk.Play();
		}
		else if (rozkazD != null && !Okno.Ja.DialogOtwarty && !Mapa.M.Wskazuje && !Mapa.M.Rysuje)
		{
			widziane.Add(rozkazD.id);
			SystemSounds.Exclamation.Play();
			Okno.Ja.Dialog((rozkazD.rodzaj == "komunikat") ? "Komunikat" : U.Kod(rozkazD.rodzaj, rozkazD.numer), "rozkazy", RozkazyW.KartaRozkazu(rozkazD, moj: true, Okno.Ja.ZamknijDialog), 640.0);
		}
		HashSet<string> hashSet = Odmowy();
		foreach (OdpD item2 in D.odpowiedzi.Where((OdpD o) => o.stan == "odmowa" && !odmowy.Contains(o.rozkaz + o.konto) && o.konto != D.ja.id))
		{
			SystemSounds.Hand.Play();
			Okno ja3 = Okno.Ja;
			string text4 = D.O(item2.konto)?.Nazwa;
			string powod = item2.powod;
			ja3.Komunikat(text4 + ": nie może wykonać rozkazu" + ((powod != null && powod.Length > 0) ? (" (" + item2.powod + ")") : ""), blad: true);
		}
		odmowy = hashSet;
	}

	private void Licz(string k, int n)
	{
		if (menu.TryGetValue(k, out (Przycisk, Border, TextBlock) value))
		{
			value.Item2.Wid(n > 0);
			value.Item3.Text = ((n > 99) ? "99+" : n.ToString());
			AutomationProperties.SetName(value.Item1, Menu.First(((string k, string t, string i, int dla) x) => x.k == k).t + ((n > 0) ? $", nowe: {n}" : ""));
		}
	}

	private void Pasek()
	{
		Operacja operacja = D.operacja;
		opn.Text = operacja?.kryptonim.ToUpper() ?? "BRAK OPERACJI";
		TextBlock textBlock = ops;
		string text;
		if (operacja == null)
		{
			text = "załóż operację";
		}
		else if (operacja.stan == "trwa")
		{
			text = "operacja trwa";
		}
		else
		{
			text = (LobbyW.Otwarte ? "lobby otwarte" : "planowana");
		}
		textBlock.Text = text;
		ops.Kol((operacja?.stan == "trwa") ? "Zielony" : "Bursztyn");
		sztab.Text = D.sztab.nazwa.ToUpper();
		kto.Text = D.ja.Nazwa;
		TextBlock textBlock2 = rola;
		object obj;
		if (D.ja.super != 1)
		{
			string stanowisko = D.ja.stanowisko;
			obj = ((stanowisko != null && stanowisko.Length > 0) ? stanowisko : U.Rola(D.ja.rola));
		}
		else
		{
			obj = "Administrator główny";
		}
		textBlock2.Text = (string)obj;
		foto.Inicjaly = D.ja.Inicjaly;
		foto.Foto = Klient.Foto(D.ja, Pasek);
		lampka.SetResourceReference(Shape.FillProperty, Polaczony ? "Zielony" : "Czerwony");
		TextBlock textBlock3 = stan;
		string text2;
		if (Polaczony)
		{
			text2 = ((D.serwer?.rola == "zapasowy") ? "Serwer zapasowy" : "Serwer działa");
		}
		else
		{
			text2 = "Brak serwera";
		}
		textBlock3.Text = text2;
		if (Polaczony && D.serwer?.rola == "zapasowy")
		{
			lampka.SetResourceReference(Shape.FillProperty, "Bursztyn");
		}
		noc.Aktywny = Motyw.Nocny;
		Licz("zespol", Enumerable.Count(D.konta, (Osoba k) => k.stan == "oczekuje"));
		Licz("telefony", Enumerable.Count(D.telefony, (TelD t) => t.zgoda == 0));
		Licz("meldunki", D.Dowodzi ? Enumerable.Count(D.meldunki, (MeldD m) => !m.przyjeto.HasValue) : 0);
		Licz("rozkazy", D.Dowodzi ? D.rozkazy.Where((RozkazD r) => !r.odwolany.HasValue).Sum((RozkazD r) => Enumerable.Count(D.odpowiedzi, (OdpD x) => x.rozkaz == r.id && x.stan == "odmowa")) : Enumerable.Count(D.odpowiedzi, (OdpD x) =>
		{
			bool flag = x.konto == D.ja.id;
			if (flag)
			{
				string text3 = x.stan;
				flag = ((text3 == "dostarczony" || text3 == "wysłany") ? true : false);
			}
			return flag;
		}));
		Licz("sluzby", Enumerable.Count(D.zgloszenia, (ZglD x) => x.stan == "czeka"));
		Licz("kamery", Enumerable.Count(D.zrodla, (ZrodloD x) => x.zywe) + Enumerable.Count(D.telefony, (TelD x) => x.kamera == "wlaczona"));
		Licz("lobby", LobbyW.Otwarte ? D.lobby.Count : 0);
		Zegar();
	}

	private void Zegar()
	{
		long czas = Czas;
		godz.Text = Geo.Czas(czas).ToString("HH:mm:ss");
		Operacja operacja = D.operacja;
		dtg.Text = "DTG " + Geo.Dtg(czas);
		MisjaD misjaD = operacja?.Misja;
		long? num = operacja?.start;
		if (num.HasValue)
		{
			long valueOrDefault = num.GetValueOrDefault();
			if (misjaD != null)
			{
				long num2 = valueOrDefault + (long)misjaD.limit * 60000L - czas;
				TimeSpan timeSpan = TimeSpan.FromMilliseconds(Math.Abs(num2));
				prawy1.Text = $"{((num2 < 0) ? "+" : "")}{(int)timeSpan.TotalHours}:{timeSpan.Minutes:D2}:{timeSpan.Seconds:D2}";
				TextBlock e = prawy1;
				string k;
				if (num2 < 0)
				{
					k = "Czerwony";
				}
				else
				{
					k = ((num2 < 600000) ? "Bursztyn" : "Tekst");
				}
				e.Kol(k);
				prawy2.Text = ((num2 < 0) ? "ĆWICZENIE: po czasie" : "ĆWICZENIE: do końca");
				goto IL_0298;
			}
		}
		num = operacja?.start;
		if (num.HasValue)
		{
			long valueOrDefault2 = num.GetValueOrDefault();
			TimeSpan timeSpan2 = TimeSpan.FromMilliseconds(czas - valueOrDefault2);
			prawy1.Kol("Tekst");
			prawy1.Text = $"{(int)timeSpan2.TotalHours}:{timeSpan2.Minutes:D2}:{timeSpan2.Seconds:D2}";
			prawy2.Text = "od rozpoczęcia";
		}
		else
		{
			prawy1.Kol("Tekst");
			prawy1.Text = Geo.Czas(czas).ToString("dd.MM.yyyy");
			prawy2.Text = ((misjaD != null) ? "ĆWICZENIE" : Geo.Czas(czas).ToString("dddd"));
		}
		goto IL_0298;
		IL_0298:
		if (Teraz == "sztab" && widoki.TryGetValue("sztab", out var value))
		{
			((SztabW)value).Tyk(czas);
		}
		if (Teraz == "mapa" && widoki.TryGetValue("mapa", out var value2))
		{
			((MapaW)value2).Tyk(opn.Text, dtg.Text, prawy1.Text, ops.Text);
		}
		if (Teraz == "lobby" && widoki.TryGetValue("lobby", out var value3))
		{
			((LobbyW)value3).Tyk(czas);
		}
	}
}
