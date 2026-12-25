using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace GForce;

public sealed class LobbyW : Widok
{
	private readonly StackPanel odp = new StackPanel();

	private readonly StackPanel skl = new StackPanel();

	private readonly StackPanel ster = new StackPanel();

	private readonly Czat czat = new Czat();

	private readonly TextBlock tyt = U.N("", 30.0);

	private readonly TextBlock pod = U.T("", 16.0, "Mut");

	private readonly TextBlock zeg = U.N("", 58.0, "Bursztyn");

	private readonly TextBlock zegO = U.T("", 14.0, "Mut", gruby: true, zawin: false);

	private readonly Grid pelne;

	private readonly Grid puste = new Grid();

	private string slad;

	private readonly StackPanel ogl = new StackPanel();

	private readonly Grid ogP;

	public static bool Otwarte
	{
		get
		{
			Operacja operacja = Widok.D.operacja;
			if (operacja != null && operacja.stan == "planowana")
			{
				return operacja.lobby.HasValue;
			}
			return false;
		}
	}

	public LobbyW()
	{
		ogP = U.Panel("Ogłoszenia", "rozkazy", ogl, Widok.D.Dowodzi ? U.P("Nowe", "plus", Nowe).M(0.0, 0.0, 6.0) : null);
		ogP.MaxHeight = 330.0;
		ogP.Margin = new Thickness(0.0, 0.0, 0.0, 8.0);
		Margin = new Thickness(8.0);
		Grid grid = new Grid
		{
			MinHeight = 128.0,
			ClipToBounds = true
		};
		grid.Children.Add(new PlytaTlo
		{
			Nag = false
		});
		Border border = new Border
		{
			Margin = new Thickness(1.0),
			Opacity = 0.9
		};
		border.SetResourceReference(Border.BackgroundProperty, "Teren");
		grid.Children.Add(border);
		grid.Children.Add(U.Siatka("auto,*,auto", null, new Sokol(118.0).Kol("Aktywny").M(22.0, 0.0, 22.0).Srodek(), U.Pion(U.T("LOBBY OPERACJI", 14.0, "Bursztyn", gruby: true), tyt, pod).Srodek(), U.Pion(zeg.Poz(HorizontalAlignment.Center), zegO.Poz(HorizontalAlignment.Center)).Srodek().M(20.0, 0.0, 28.0)));
		grid.Children.Add(new PasOstrzegawczy().Poz(HorizontalAlignment.Stretch, VerticalAlignment.Bottom).M(1.0, 0.0, 10.0, 1.0));
		pelne = U.Siatka("1.05*,8,1.35*,8,330", "auto,*", grid.M(0.0, 0.0, 0.0, 8.0));
		Grid.SetColumnSpan(grid, 5);
		U.Siatka("*", "auto,*", ogP, U.Panel("Odprawa", "rozkazy", odp, null, przewijaj: true, 16.0)).W(pelne, 1);
		U.Panel("Składy i gotowość", "zespol", U.Pion(ster, skl), null, przewijaj: true, 14.0).W(pelne, 1, 2);
		new Grid
		{
			Children = 
			{
				(UIElement)new PlytaTlo(),
				(UIElement)U.Siatka("*", "42,*", U.Poziom(new Ikona("czat", 20.0).Kol("Aktywny").M(12.0, 0.0, 10.0), U.N("CZAT LOBBY", 17.0)).Srodek(), czat)
			}
		}.W(pelne, 1, 4);
		Children.Add(pelne);
		Children.Add(puste);
		SizeChanged += delegate
		{
			pelne.ColumnDefinitions[4].Width = new GridLength((!(ActualWidth < 1050.0)) ? ((ActualWidth < 1300.0) ? 270 : 340) : 0);
		};
	}

	private static Task L(string co, object o = null)
	{
		return Widok.Api("lobby/" + co, o ?? new { });
	}

	public void Tyk(long t)
	{
		long? num = Widok.D.operacja?.odliczanie;
		if (num.HasValue)
		{
			long valueOrDefault = num.GetValueOrDefault();
			long num2 = Math.Max(0L, (valueOrDefault - t + 999) / 1000);
			zeg.Text = $"{num2 / 60}:{num2 % 60:D2}";
			zeg.Kol((num2 <= 10) ? "Czerwony" : "Bursztyn");
			zegO.Text = "do rozpoczęcia";
		}
		else
		{
			int num3 = Enumerable.Count(Widok.D.lobby, (LobD x) => x.gotowy == 1);
			zeg.Text = $"{num3}/{Widok.D.lobby.Count}";
			zeg.Kol((num3 == Widok.D.lobby.Count && num3 > 0) ? "Zielony" : "Bursztyn");
			zegO.Text = "zgłosiło gotowość";
		}
	}

	public override void Odswiez()
	{
		Operacja operacja = Widok.D.operacja;
		pelne.Wid(Otwarte);
		puste.Wid(!Otwarte);
		if (!Otwarte)
		{
			Puste();
			slad = null;
			return;
		}
		czat.Odswiez();
		Tyk(Sztab.Czas);
		tyt.Text = operacja.kryptonim.ToUpper();
		TextBlock textBlock = pod;
		string[] array = new string[4]
		{
			operacja.Misja?.nazwa,
			operacja.rodzaj,
			operacja.miejsce,
			null
		};
		double? lat = operacja.lat;
		object obj = ((!lat.HasValue) ? null : Geo.Mgrs(lat.GetValueOrDefault(), operacja.lon.Value, 3));
		array[3] = (string)obj;
		textBlock.Text = string.Join(", ", array.Where((string x) => x != null && x.Length > 0));
		string text = JsonSerializer.Serialize(new
		{
			lobby = Widok.D.lobby,
			ogloszenia = Widok.D.ogloszenia,
			odliczanie = operacja.odliczanie,
			rozkaz = operacja.rozkaz,
			braki = Widok.D.braki,
			j = Widok.D.jednostki.Select((Jednostka x) => x.nazwa),
			f = Widok.D.konta.Sum((Osoba x) => x.fotowersja),
			Nocny = Motyw.Nocny
		});
		if (!(text == slad))
		{
			slad = text;
			Ogloszenia();
			Odprawa(operacja);
			Sklady(operacja);
			Sterowanie(operacja);
		}
	}

	private void Puste()
	{
		puste.Children.Clear();
		Operacja operacja = Widok.D.operacja;
		StackPanel stackPanel = U.Pion(U.N("LOBBY JEST ZAMKNIĘTE", 28.0, "Bursztyn"), U.T((!Widok.D.Dowodzi) ? "Gdy dowódca otworzy lobby, ten ekran pokaże się sam. Poznasz zadanie, wybierzesz formację i zgłosisz gotowość." : ((operacja == null) ? "Lobby otworzysz, gdy założysz operację albo wczytasz scenariusz. Uczestnicy poznają zadanie, dołączą do formacji i zgłoszą gotowość." : ((operacja.stan == "trwa") ? "Operacja już trwa. Lobby działa przed rozpoczęciem." : ("Operacja „" + operacja.kryptonim + "” jest przygotowana. Otwórz lobby, aby uczestnicy poznali zadanie i zgłosili gotowość."))), 17.0).M(0.0, 8.0, 0.0, 18.0));
		if (Widok.D.Dowodzi && operacja?.stan != "trwa")
		{
			stackPanel.Children.Add((operacja == null) ? U.Zawin(U.P("Wybierz scenariusz", "misje", () =>
			{
				Widok.S.Idz("misje");
			}, Rodzaj.Glowny), U.P("Załóż operację", "operacja", () =>
			{
				Widok.S.Idz("operacja");
			})) : U.Zawin(U.Pa("Otwórz lobby", "start", () => L("otworz"), Rodzaj.Glowny), U.P("Plan operacji", "operacja", () =>
			{
				Widok.S.Idz("operacja");
			})));
		}
		puste.Children.Add(U.Ramka(stackPanel, "Tlo1", "Bursztyn", 28.0, "Bursztyn").Wmax(620.0).Poz(HorizontalAlignment.Center, VerticalAlignment.Center));
	}

	private void Ogloszenia()
	{
		ogl.Children.Clear();
		ogP.Wid(Widok.D.Dowodzi || Widok.D.ogloszenia.Count > 0);
		if (Widok.D.ogloszenia.Count == 0)
		{
			ogl.Children.Add(U.T("Napisz informację dla uczestników, na przykład o godzinie zbiórki lub wyposażeniu.", 15.0, "Mut"));
		}
		foreach (OglD ogloszenium in Widok.D.ogloszenia)
		{
			ogl.Children.Add(Karta(ogloszenium));
		}
	}

	private static string Kol(OglD x)
	{
		if (!(x.rodzaj == "ważne"))
		{
			if (!(x.rodzaj == "ogłoszenie"))
			{
				return "Swoj";
			}
			return "Bursztyn";
		}
		return "Czerwony";
	}

	public static UIElement Karta(OglD x, Action po = null)
	{
		Osoba o = Widok.D.O(x.autor);
		StackPanel stackPanel = U.Pion(U.Siatka("*,auto", null, SztabW.Podpis(o, Geo.Hm(x.czas) + ", dla: " + Widok.D.Adresat(x.dokogo).ToLower(), (po != null) ? 72 : 42), U.Plakietka(x.rodzaj.ToUpper(), Kol(x), x.rodzaj == "ważne").Poz(HorizontalAlignment.Right, VerticalAlignment.Top)), U.T(x.tresc, (po != null) ? 20 : 17, "Tekst", gruby: true).M(0.0, 8.0, 0.0, 6.0));
		if (Widok.D.Dowodzi && po == null)
		{
			List<string> list = (from l in Widok.D.lobby
				where l.konto != x.autor && (x.dokogo == "wszyscy" || x.dokogo == "j:" + l.jednostka)
				select l.konto).ToList();
			stackPanel.Children.Add(U.Siatka("*,auto", null, U.T($"Przeczytało: {Enumerable.Count(list, x.odczyty.Contains)} z {list.Count}", 14.0, "Mut", gruby: true), U.P("", "kosz", () =>
			{
				Okno.Ja.Zapytaj("Usunąć ogłoszenie?", x.tresc, "Usuń", (string _) => Widok.Api("ogloszenia/" + x.id + "/usun", new { }), grozne: true);
			}, Rodzaj.Duch).Dymek("Usuń ogłoszenie")));
		}
		else if (!x.odczytane && x.autor != Widok.D.ja.id)
		{
			stackPanel.Children.Add(U.Pa("Przeczytałem", "ok", async () =>
			{
				await Widok.Api("ogloszenia/" + x.id + "/odczyt", new { });
				po?.Invoke();
			}, Rodzaj.Glowny).Poz(HorizontalAlignment.Left));
		}
		return U.Ramka(stackPanel, "Panel2", "Linia", 12.0, Kol(x)).M(0.0, 0.0, 0.0, 8.0);
	}

	private static void Nowe()
	{
		ComboBox r = U.Lista(new (string, string)[3]
		{
			("informacja", "Informacja"),
			("ogłoszenie", "Ogłoszenie"),
			("ważne", "Ważne")
		});
		ComboBox dk = U.Lista((from x in Widok.D.Drzewo()
			select ("j:" + x.j.id, nazwa: x.j.nazwa)).Prepend(("wszyscy", "Wszyscy")), "wszyscy");
		TextBox t = U.Tx("", "np. Zbiórka o 18:45 przy szkole. Weźcie latarki.", 1000, wiele: true);
		t.MinHeight = 110.0;
		Okno.Ja.Dialog("Ogłoszenie dla lobby", "rozkazy", U.Pion(U.Siatka("*,12,*", null, U.Pole("Rodzaj", r), null, U.Pole("Dla kogo", dk)), U.Pole("Treść", t), U.Zawin(U.Pa("Ogłoś", "wyslij", async () =>
		{
			await Widok.Api("ogloszenia", new
			{
				rodzaj = r.Wyb(),
				dokogo = dk.Wyb(),
				tresc = t.Text
			});
			Okno.Ja.ZamknijDialog();
			Okno.Ja.Komunikat("Ogłoszenie wysłane.");
		}, Rodzaj.Glowny), U.P("Anuluj", null, Okno.Ja.ZamknijDialog))), 600.0);
	}

	private void Odprawa(Operacja o)
	{
		odp.Children.Clear();
		MisjaD misja = o.Misja;
		if (misja != null)
		{
			odp.Children.Add(U.Wiersz("Limit czasu", misja.limit + " min"));
			odp.Children.Add(U.Wiersz("Do zdobycia", misja.Max + " pkt"));
			odp.Children.Add(U.N("ZADANIA", 17.0, "Bursztyn").M(0.0, 10.0, 0.0, 2.0));
			int num = 1;
			foreach (ZadD zadanium in misja.zadania)
			{
				odp.Children.Add(U.Siatka("auto,*,auto", null, U.Mono((num++).ToString("D2"), 15.0, "Aktywny").M(0.0, 0.0, 11.0), U.T(zadanium.tekst), U.T(zadanium.pkt + " pkt", 15.0, "Bursztyn", gruby: true, zawin: false).M(10.0)).M(0.0, 4.0, 0.0, 4.0));
			}
		}
		odp.Children.Add(MisjeW.Rozkaz5(o.Rozkaz));
		if (o.rodzaj == "ćwiczenie")
		{
			odp.Children.Add(U.N("ZASADY BEZPIECZEŃSTWA", 17.0, "Czerwony").M(0.0, 14.0, 0.0, 4.0));
			string[] array = "Hasło STOP ĆWICZENIE natychmiast przerywa grę dla wszystkich. • Gra odbywa się pieszo, w dzień, na terenie za zgodą właściciela, z dala od dróg, torów i wody. • Niepełnoletni biorą udział za zgodą opiekunów i zawsze w parach z łącznością. • Tylko oznaczone rekwizyty: bez broni i jej replik, petard, niszczenia rzeczy, unieruchamiania pojazdów i wchodzenia na cudzy teren. • „Złapanie” to dotknięcie ramienia, bez szarpania. Złapany odlicza 5 minut w punkcie zbiórki. • Kierownik ma apteczkę, listę uczestników i telefon do służb. Przy większej grupie warto uprzedzić dyżurnego policji. • Prawdziwy wypadek zgłasza się słowami TO NIE ĆWICZENIE i numerem 112.".Split(" • ");
			foreach (string t in array)
			{
				odp.Children.Add(U.Siatka("auto,*", null, new Ikona("ok", 16.0).Kol("Zielony").M(0.0, 3.0, 9.0).Poz(HorizontalAlignment.Left, VerticalAlignment.Top), U.T(t, 15.0)).M(0.0, 2.0, 0.0, 3.0));
			}
		}
	}

	private void Sterowanie(Operacja o)
	{
		ster.Children.Clear();
		LobD ja = Widok.D.lobby.Find((LobD x) => x.konto == Widok.D.ja.id);
		if (ja == null)
		{
			ComboBox j = U.Lista((from x in Widok.D.Drzewo().Where(((Jednostka j, int p) x) =>
				{
					string szczebel = x.j.szczebel;
					return (szczebel == "druzyna" || szczebel == "sekcja") ? true : false;
				})
				select (id: x.j.id, nazwa: x.j.nazwa)).Prepend(("", "Dowódca mnie przydzieli")), "");
			string jednostka = Widok.D.ja.jednostka;
			string text = ((jednostka == null) ? null : Widok.D.Je(jednostka)?.nazwa);
			ster.Children.Add(U.Ramka(U.Pion(U.T("Dołącz do operacji", 19.0, "Tekst", gruby: true).M(0.0, 0.0, 0.0, 8.0), (text != null) ? ((UIElement)U.T("Twój przydział: " + text, 16.0, "Mut").M(0.0, 0.0, 0.0, 12.0)) : ((UIElement)U.Pole("Wybierz formację", j)), U.Pa("Dołącz", "ok", () => L("dolacz", new
			{
				jednostka = (j.Wyb() ?? "")
			}), Rodzaj.Glowny)), "Panel2", "Aktywny", 14.0, "Aktywny").M(0.0, 0.0, 0.0, 12.0));
		}
		else
		{
			Przycisk przycisk = U.Pa((ja.gotowy == 1) ? "Cofnij gotowość" : "Zgłaszam gotowość", (ja.gotowy == 1) ? "x" : "ok", () => L("gotowy", new
			{
				gotowy = (ja.gotowy != 1)
			}), (ja.gotowy != 1) ? Rodzaj.Glowny : Rodzaj.Zwykly);
			przycisk.MinHeight = 46.0;
			ster.Children.Add(U.Siatka(Widok.D.Dowodzi ? "*" : "*,8,auto", null, Widok.D.Dowodzi ? new UIElement[1] { przycisk } : new UIElement[3]
			{
				przycisk,
				null,
				U.P("Wyjdź", "wyloguj", () =>
				{
					Widok.Rob(() => L("wyjdz"));
				})
			}).M(0.0, 0.0, 0.0, 12.0));
		}
		if (!Widok.D.Dowodzi)
		{
			return;
		}
		foreach (string item in Widok.D.braki)
		{
			ster.Children.Add(U.Ramka(U.Siatka("auto,*,auto", null, new Ikona("alarm", 20.0).Kol("Bursztyn").M(0.0, 0.0, 10.0), U.T(item, 15.0), U.P("Uzupełnij", "prawo", () =>
			{
				Widok.S.Idz("operacja");
			})), "Panel2", "Linia", 8.0, "Bursztyn").M(0.0, 0.0, 0.0, 6.0));
		}
		int nie = Enumerable.Count(Widok.D.lobby, (LobD x) => x.gotowy != 1);
		if (o.odliczanie.HasValue)
		{
			ster.Children.Add(U.Pa("Zatrzymaj odliczanie", "stop", () => L("odliczanie", new { }), Rodzaj.Grozny).M(0.0, 0.0, 0.0, 12.0));
			return;
		}
		ster.Children.Add(U.Zawin(Start("Odliczaj 60 s", 60), Start("Odliczaj 10 s", 10), U.P("Zamknij lobby", "x", () =>
		{
			Okno.Ja.Zapytaj("Zamknąć lobby?", "Uczestnicy wyjdą z lobby. Plan operacji zostanie.", "Zamknij lobby", (string _) => L("zamknij"), grozne: true);
		}, Rodzaj.Grozny)).M(0.0, 0.0, 0.0, 12.0));
		Przycisk Start(string t, int s)
		{
			Przycisk przycisk2 = U.Pa(t, "start", async () =>
			{
				if (nie == 0)
				{
					await L("odliczanie", new
					{
						sekundy = s
					});
				}
				else
				{
					Okno.Ja.Zapytaj("Nie wszyscy są gotowi", $"Gotowości nie zgłosiło: {nie}. Rozpocząć odliczanie mimo to?", "Odliczaj", (string _) => L("odliczanie", new
					{
						sekundy = s,
						mimo = true
					}), grozne: true);
				}
			}, (s == 60) ? Rodzaj.Glowny : Rodzaj.Zwykly);
			przycisk2.IsEnabled = Widok.D.braki.Count == 0;
			return przycisk2;
		}
	}

	private void Sklady(Operacja o)
	{
		skl.Children.Clear();
		Dictionary<string, List<LobD>> gr = Widok.D.lobby.GroupBy((LobD x) =>
		{
			string jednostka = x.jednostka;
			return (jednostka != null && Widok.D.Je(jednostka) != null) ? jednostka : "";
		}).ToDictionary((IGrouping<string, LobD> g) => g.Key, (IGrouping<string, LobD> g) => g.ToList());
		foreach (var item2 in from x in Widok.D.Drzewo()
			where gr.ContainsKey(x.j.id)
			select x)
		{
			Jednostka item = item2.j;
			Grupa(item, gr[item.id]);
		}
		if (gr.TryGetValue("", out var value))
		{
			Grupa(null, value);
		}
		if (Widok.D.lobby.Count == 0)
		{
			skl.Children.Add(U.T("Czekamy na pierwszą osobę.", 16.0, "Mut"));
		}
	}

	private void Grupa(Jednostka j, List<LobD> l)
	{
		StackPanel stackPanel = U.Pion(U.Siatka("auto,*,auto", null, (j == null) ? ((FrameworkElement)new Ikona("osoba", 28.0).Kol("Mut")) : ((FrameworkElement)new Symbol(j, 38.0)), U.T(j?.nazwa ?? "Bez przydziału", 17.0, (j == null) ? "Bursztyn" : "Tekst", gruby: true).M(12.0), U.T($"{Enumerable.Count(l, (LobD lobD) => lobD.gotowy == 1)}/{l.Count}", 17.0, l.All((LobD lobD) => lobD.gotowy == 1) ? "Zielony" : "Bursztyn", gruby: true, zawin: false)).M(0.0, 0.0, 0.0, 6.0));
		foreach (LobD x in l)
		{
			Osoba osoba = Widok.D.O(x.konto);
			UIElement uIElement = U.Poziom(new Ikona((x.gotowy == 1) ? "ok" : "zegar", 18.0).Kol((x.gotowy == 1) ? "Zielony" : "Mut").M(0.0, 0.0, 7.0), U.T((x.gotowy == 1) ? "gotowy" : "czeka", 15.0, (x.gotowy == 1) ? "Zielony" : "Mut", gruby: true, zawin: false));
			UIElement uIElement2 = null;
			if (Widok.D.Dowodzi)
			{
				ComboBox c = U.Lista((from q in Widok.D.Drzewo()
					select (id: q.j.id, nazwa: q.j.nazwa)).Prepend(("", "Bez przydziału")), x.jednostka ?? "");
				c.Width = 210.0;
				c.SelectionChanged += delegate
				{
					if (c.Wyb() != (x.jednostka ?? ""))
					{
						Widok.Rob(() => L("przydziel", new
						{
							konto = x.konto,
							jednostka = c.Wyb()
						}));
					}
				};
				uIElement2 = U.Poziom(c.M(12.0), (x.konto != Widok.D.ja.id) ? U.P("", "x", () =>
				{
					Widok.Rob(() => L("wypros", new { x.konto }));
				}).Dymek("Usuń z lobby").M(6.0) : null);
			}
			UIElementCollection children = stackPanel.Children;
			UIElement[] array = new UIElement[3];
			string text = osoba?.stanowisko;
			array[0] = SztabW.Podpis(osoba, (text != null && text.Length > 0) ? text : U.Rola(osoba?.rola ?? "uczestnik"), 42.0);
			array[1] = uIElement;
			array[2] = uIElement2;
			children.Add(U.Siatka("*,auto,auto", null, array).M(0.0, 4.0, 0.0, 4.0));
		}
		skl.Children.Add(U.Ramka(stackPanel, "Panel2", "Linia", 12.0, l.All((LobD lobD) => lobD.gotowy == 1) ? "Zielony" : "Bursztyn").M(0.0, 0.0, 0.0, 8.0));
	}
}
