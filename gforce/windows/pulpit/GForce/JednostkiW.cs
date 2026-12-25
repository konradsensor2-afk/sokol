using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace GForce;

public sealed class JednostkiW : Widok
{
	private readonly StackPanel l = new StackPanel();

	private readonly StackPanel p = new StackPanel();

	private string id;

	private bool edycja;

	private readonly TextBox szuk = U.Tx("", "Szukaj formacji", 40);

	private static readonly string[] Kol4 = new string[4] { "zielony", "zolty", "czerwony", "czarny" };

	public static readonly string[] Barwy = new string[14]
	{
		"#7FE04A", "#2E9E4F", "#4FC3F7", "#2F6BFF", "#8C6BFF", "#FF7AB8", "#E53935", "#FF8A3D", "#F5B52B", "#FFF176",
		"#A1774D", "#FFFFFF", "#9AA5AE", "#20262B"
	};

	public JednostkiW()
	{
		Margin = new Thickness(8.0);
		Children.Add(U.Siatka("1*,8,1.35*", null, U.Panel("Formacje", "jednostki", U.Pion(szuk.M(6.0, 6.0, 6.0, 8.0), l), U.Poziom(U.P("Nowa", "plus", Nowa, Rodzaj.Glowny).M(0.0, 0.0, 6.0), U.P("Oddział z drużynami", "jednostki", Uklad).Dymek("Utworzy oddział i podległe mu drużyny za jednym razem").M(0.0, 0.0, 6.0)), przewijaj: true, 6.0), null, U.Panel("Karta formacji", "lista", p, null, przewijaj: true, 18.0)));
		szuk.TextChanged += delegate
		{
			Lista();
		};
	}

	public void Nowa()
	{
		Okienko(null);
	}

	private static string Barwa(int nr = 0)
	{
		string[] array = (from b in Barwy.Take(13)
			where Widok.D.jednostki.All((Jednostka x) => x.kolor != b)
			select b).ToArray();
		if (nr >= array.Length)
		{
			return Barwy[(Widok.D.jednostki.Count + nr) % 13];
		}
		return array[nr];
	}

	private static List<Osoba> Ludzie()
	{
		return Widok.D.konta.Where((Osoba k) => k.stan == "aktywne").ToList();
	}

	private static (UIElement e, Func<List<string>> wyb) Ptaszki(string moja, Action zmiana = null)
	{
		StackPanel stackPanel = new StackPanel();
		List<CheckBox> list = new List<CheckBox>();
		List<string> klik = (from k in Ludzie()
			where moja != null && k.jednostka == moja
			select k.id).ToList();
		foreach (Osoba item in from k in Ludzie()
			orderby (!(k.jednostka == moja) || moja == null) ? (string.IsNullOrEmpty(k.jednostka) ? 1 : 2) : 0, k.nazwisko
			select k)
		{
			CheckBox c = new CheckBox
			{
				Tag = item.id,
				IsChecked = (moja != null && item.jednostka == moja),
				Content = U.Poziom(U.T(item.Nazwa, 16.0, "Tekst", gruby: true), U.T((string.IsNullOrEmpty(item.jednostka) || item.jednostka == moja) ? "" : ("   teraz: " + Widok.D.Je(item.jednostka)?.nazwa), 14.0, "Mut")),
				Margin = new Thickness(0.0, 3.0, 0.0, 3.0)
			};
			c.Click += delegate
			{
				klik.Remove((string)c.Tag);
				if (c.IsChecked == true)
				{
					klik.Add((string)c.Tag);
				}
				zmiana?.Invoke();
			};
			list.Add(c);
			stackPanel.Children.Add(c);
		}
		if (list.Count == 0)
		{
			stackPanel.Children.Add(U.T("Nie ma jeszcze osób z kontem. Dodasz je później.", 15.0, "Mut"));
		}
		ScrollViewer scrollViewer = U.Przewin(stackPanel);
		scrollViewer.MaxHeight = 230.0;
		return (e: scrollViewer, wyb: () => klik.ToList());
	}

	private static async Task<string> Zapisz(string nazwa, string kolor, string nad, List<string> ludzie)
	{
		string nowa = (await Klient.Api("jednostki", new
		{
			nazwa = nazwa,
			znak = "",
			kolor = kolor,
			nad = (nad ?? ""),
			dowodca = (ludzie.FirstOrDefault() ?? ""),
			etat = ludzie.Count
		})).GetProperty("id").GetString();
		foreach (string item in ludzie)
		{
			await Klient.Api("konta/" + item, new
			{
				jednostka = nowa
			});
		}
		return nowa;
	}

	private void Okienko(string nad)
	{
		string kol = Barwa();
		TextBox n = U.Tx("", (nad == null) ? "np. Oddział Stalowa Wola, Policja" : "np. Drużyna 1");
		ContentControl pg = new ContentControl();
		WrapPanel wrapPanel = new WrapPanel();
		(UIElement e, Func<List<string>> wyb) lu = Ptaszki(null);
		Barwnik(wrapPanel, () => kol, (string b) =>
		{
			kol = b;
			Pod();
		});
		n.TextChanged += delegate
		{
			Pod();
		};
		Pod();
		Przycisk z = U.Pa("Utwórz", "ok", async () =>
		{
			string text = await Zapisz(n.Text, kol, nad, lu.wyb());
			id = text;
			edycja = false;
			Okno.Ja.ZamknijDialog();
			await Widok.S.Pobierz();
			Odswiez();
			Okno.Ja.Komunikat("Utworzono: " + n.Text.Trim());
		}, Rodzaj.Glowny);
		n.PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return)
			{
				e.Handled = true;
				z.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
			}
		};
		Okno.Ja.Dialog((nad == null) ? "Nowa formacja" : ("Pododdział: " + Widok.D.Je(nad)?.nazwa), "jednostki", U.Pion(U.Siatka("auto,16,*", null, pg, null, U.Pole("Nazwa", n)), U.Pole("Kolor na mapie", wrapPanel), U.Pole("Kto do niej należy? Pierwsza zaznaczona osoba zostaje dowódcą.", lu.e), U.Zawin(z, U.P("Anuluj", null, Okno.Ja.ZamknijDialog))), 560.0);
		void Pod()
		{
			pg.Content = new Symbol(new Jednostka
			{
				kolor = kol,
				nazwa = n.Text,
				znak = ""
			}, 64.0);
		}
	}

	private void Uklad()
	{
		int ile = 2;
		TextBox n = U.Tx("Oddział " + (Enumerable.Count(Widok.D.jednostki, (Jednostka x) => x.nad == null) + 1));
		TextBox p2 = U.Tx("Drużyna", "", 40);
		TextBlock li = U.T("2", 26.0, "Bursztyn", gruby: true, zawin: false).Wmin(30.0);
		li.TextAlignment = TextAlignment.Center;
		WrapPanel pog = new WrapPanel();
		List<Osoba> wolni = (from k in Ludzie()
			where k.rola == "uczestnik" && string.IsNullOrEmpty(k.jednostka)
			select k).ToList();
		CheckBox dz = U.Ptak($"Rozdziel po równo uczestników bez przydziału ({wolni.Count})", wolni.Count > 0);
		dz.IsEnabled = wolni.Count > 0;
		p2.TextChanged += delegate
		{
			Pog();
		};
		n.TextChanged += delegate
		{
			Pog();
		};
		Pog();
		Okno.Ja.Dialog("Oddział z drużynami", "jednostki", U.Pion(U.Siatka("*,14,*", null, U.Pole("Nazwa oddziału", n), null, U.Pole("Nazwa pododdziałów", p2)), U.Pole("Ile pododdziałów", U.Poziom(U.P("", "minus", () =>
		{
			ile = Math.Max(1, ile - 1);
			Pog();
		}).Dymek("Mniej"), li.M(12.0, 0.0, 12.0), U.P("", "plus", () =>
		{
			ile = Math.Min(9, ile + 1);
			Pog();
		}).Dymek("Więcej"))), pog.M(0.0, 0.0, 0.0, 12.0), dz.M(0.0, 0.0, 0.0, 16.0), U.Zawin(U.Pa("Utwórz całość", "ok", async () =>
		{
			string g = await Zapisz(n.Text, Barwa(), null, new List<string>());
			string[] bw = (from nr in Enumerable.Range(1, ile)
				select Barwa(nr)).ToArray();
			int i;
			for (i = 0; i < ile; i++)
			{
				await Zapisz(p2.Text.Trim() + " " + (i + 1), bw[i], g, (dz.IsChecked == true) ? (from k in wolni.Where((Osoba _, int q) => q % ile == i)
					select k.id).ToList() : new List<string>());
			}
			id = g;
			edycja = false;
			Okno.Ja.ZamknijDialog();
			await Widok.S.Pobierz();
			Odswiez();
			Okno.Ja.Komunikat("Utworzono: " + n.Text.Trim() + " i pododdziały: " + ile);
		}, Rodzaj.Glowny), U.P("Anuluj", null, Okno.Ja.ZamknijDialog))), 560.0);
		void Pog()
		{
			li.Text = ile.ToString();
			pog.Children.Clear();
			for (int i = 0; i < ile; i++)
			{
				pog.Children.Add(U.Poziom(new Symbol(new Jednostka
				{
					kolor = Barwa(i + 1),
					nazwa = p2.Text + " " + (i + 1),
					znak = ""
				}), U.T(p2.Text + " " + (i + 1), 15.0, "Tekst", gruby: true).M(7.0)).M(0.0, 0.0, 16.0, 6.0));
			}
		}
	}

	private void Sklad(Jednostka j)
	{
		(UIElement e, Func<List<string>> wyb) lu = Ptaszki(j.id);
		Okno.Ja.Dialog("Skład: " + j.nazwa, "zespol", U.Pion(U.T("Zaznacz osoby, które należą do tej formacji.", 15.0, "Mut").M(0.0, 0.0, 0.0, 10.0), lu.e, U.Zawin(U.Pa("Zapisz skład", "ok", async () =>
		{
			List<string> w = lu.wyb();
			foreach (Osoba item in Ludzie())
			{
				bool flag = w.Contains(item.id);
				if (flag != (item.jednostka == j.id))
				{
					await Klient.Api("konta/" + item.id, new
					{
						jednostka = (flag ? j.id : "")
					});
				}
			}
			Okno.Ja.ZamknijDialog();
			await Widok.S.Pobierz();
			Okno.Ja.Komunikat("Skład zapisany.");
		}, Rodzaj.Glowny), U.P("Anuluj", null, Okno.Ja.ZamknijDialog)).M(0.0, 14.0)), 500.0);
	}

	private static void Barwnik(WrapPanel bar, Func<string> kol, Action<string> zm)
	{
		bar.Children.Clear();
		string[] barwy = Barwy;
		foreach (string b in barwy)
		{
			Button button = new Button
			{
				Width = 40.0,
				Height = 40.0,
				Margin = new Thickness(0.0, 0.0, 7.0, 7.0),
				Cursor = Cursors.Hand,
				Template = Kwadrat(b, b == kol())
			};
			AutomationProperties.SetName(button, "Kolor " + b);
			button.Click += delegate
			{
				zm(b);
				Barwnik(bar, kol, zm);
			};
			bar.Children.Add(button);
		}
	}

	public void Wybierz(string i)
	{
		id = i;
		edycja = false;
		Odswiez();
	}

	public override void Odswiez()
	{
		Lista();
		if (!edycja)
		{
			Karta();
		}
	}

	private void Lista()
	{
		l.Children.Clear();
		if (Widok.D.jednostki.Count == 0)
		{
			l.Children.Add(U.T("Nie ma jeszcze formacji. Naciśnij „Nowa” albo „Oddział z drużynami”.", 16.0, "Mut").M(8.0));
			return;
		}
		foreach (var item2 in from x in Widok.D.Drzewo()
			where szuk.Text.Trim() == "" || (x.j.nazwa + " " + x.j.znak).Contains(szuk.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)
			select x)
		{
			Jednostka j = item2.j;
			int item = item2.p;
			Przycisk przycisk = new Przycisk(Rodzaj.Wiersz);
			przycisk.Aktywny = j.id == id;
			przycisk.Pasek = Motyw.Stan(j.gotowosc);
			przycisk.HorizontalContentAlignment = HorizontalAlignment.Stretch;
			przycisk.Padding = new Thickness(10 + item * 18, 5.0, 10.0, 6.0);
			przycisk.Content = U.Siatka("auto,*,auto", null, new Symbol(j), U.Pion(U.T(j.nazwa, 16.0, "Tekst", gruby: true, zawin: false), U.T(string.Join(" · ", new string[2]
			{
				Widok.D.O(j.dowodca)?.Nazwa,
				j.zadanie
			}.Where((string x) => x != null && x.Length > 0)), 14.0, "Mut", gruby: false, zawin: false)).Srodek().M(12.0), U.T(Widok.D.Suma(j).opis, 16.0, Widok.D.Suma(j).brak ? "Bursztyn" : "Mut", gruby: true, zawin: false));
			Przycisk przycisk2 = przycisk;
			przycisk2.Click += delegate
			{
				id = j.id;
				edycja = false;
				Odswiez();
			};
			l.Children.Add(Widok.D.Dowodzi ? ((UIElement)U.Siatka("*,auto", null, przycisk2, U.P("", "plus", () =>
			{
				Okienko(j.id);
			}, Rodzaj.Duch).Dymek("Dodaj pododdział do: " + j.nazwa))) : ((UIElement)przycisk2));
		}
		List<Osoba> list = (from k in Ludzie()
			where string.IsNullOrEmpty(k.jednostka) && k.rola == "uczestnik"
			select k).ToList();
		if (Widok.D.Dowodzi && list.Count > 0)
		{
			l.Children.Add(U.Ramka(U.T($"Bez przydziału: {list.Count}. " + string.Join(", ", from k in list.Take(6)
				select k.Nazwa) + ((list.Count > 6) ? "…" : ""), 14.0, "Bursztyn"), "Panel2", "Linia", 10.0, "Bursztyn").M(6.0, 10.0, 6.0));
		}
	}

	public static UIElement Naglowek(Jednostka j)
	{
		UIElement[] array = new UIElement[2]
		{
			new Symbol(j, 62.0),
			null
		};
		UIElement[] array2 = new UIElement[2]
		{
			U.N(j.nazwa, 19.0),
			null
		};
		string text = Widok.D.O(j.dowodca)?.Nazwa;
		array2[1] = U.T((text != null) ? ("Dowódca: " + text) : "Dowódca nie wyznaczony", 15.0, "Mut");
		array[1] = U.Pion(array2).Srodek().M(14.0);
		return U.Siatka("auto,*", null, array).M(0.0, 0.0, 0.0, 10.0);
	}

	private static Task Ust(Jednostka j, object o)
	{
		return Widok.Rob(() => Widok.Api("jednostki/" + j.id + "/stan", o));
	}

	public static UIElement Kolory(Jednostka j, string pole, string v, bool wolno, double r = 30.0)
	{
		StackPanel stackPanel = U.Poziom();
		string[] kol = Kol4;
		foreach (string k in kol)
		{
			bool flag = k == v;
			Border border = new Border();
			border.Width = r;
			border.Height = r * 0.82;
			border.Margin = new Thickness(0.0, 0.0, 4.0, 0.0);
			border.BorderThickness = new Thickness((!flag) ? 1 : 2);
			border.Cursor = (wolno ? Cursors.Hand : null);
			border.Opacity = (flag ? 1.0 : 0.32);
			border.ToolTip = U.Naz(U.Gotowosc, k);
			Border border2 = border;
			border2.Child = U.T(k switch
			{
				"zielony" => "Z", 
				"zolty" => "Ż", 
				"czerwony" => "C", 
				_ => "–", 
			}, 14.0, "NaAktywnym", gruby: true).Poz(HorizontalAlignment.Center, VerticalAlignment.Center);
			Border border3 = border;
			border3.SetResourceReference(Border.BackgroundProperty, Motyw.Stan(k));
			border3.SetResourceReference(Border.BorderBrushProperty, flag ? "Blask" : "Linia");
			if (wolno)
			{
				border3.MouseLeftButtonUp += delegate
				{
					Ust(j, new Dictionary<string, string> { [pole] = k });
				};
			}
			stackPanel.Children.Add(border3);
		}
		return stackPanel;
	}

	public static UIElement Stan(Jednostka j)
	{
		bool w = Widok.D.Dowodzi || Widok.D.ja.jednostka == j.id;
		ComboBox z = U.Lista(new string[7] { "gotowość", "w drodze", "na pozycji", "działa", "odwód", "odpoczynek", "powrót" }.Select((string x) => (x, x)), j.zadanie);
		z.IsEnabled = w;
		z.SelectionChanged += delegate
		{
			if (z.Wyb() != j.zadanie)
			{
				Ust(j, new
				{
					zadanie = z.Wyb()
				});
			}
		};
		return U.Pion(U.Pole("Stan zadania", z), U.Siatka("*,auto", null, U.T(Widok.D.jednostki.Any((Jednostka x) => x.nad == j.id) ? "Stan osobowy (bez podległych)" : "Stan osobowy", 15.0, "Mut"), U.Poziom(B("minus", "Mniej osób", -1), U.T($"{j.stan} z {j.etat}", 17.0, (j.stan < j.etat) ? "Bursztyn" : "Tekst", gruby: true, zawin: false).M(10.0, 0.0, 10.0), B("plus", "Więcej osób", 1))).M(0.0, 0.0, 0.0, 6.0), K("Gotowość", "gotowosc", j.gotowosc), K("Woda", "woda", j.woda), K("Żywność", "zywnosc", j.zywnosc), K("Paliwo", "paliwo", j.paliwo), K("Baterie", "baterie", j.baterie), K("Środki medyczne", "medyczne", j.medyczne));
		Przycisk B(string i, string t, int d)
		{
			Przycisk przycisk = U.P("", i, () =>
			{
				Ust(j, new
				{
					stan = Math.Max(0, j.stan + d)
				});
			}).Dymek(t);
			przycisk.Padding = new Thickness(4.0);
			double num = (przycisk.MinWidth = 32.0);
			double minHeight = num;
			przycisk.MinHeight = minHeight;
			przycisk.IsEnabled = w;
			return przycisk;
		}
		UIElement K(string n, string p, string v)
		{
			return U.Siatka("*,auto", null, U.T(n, 15.0, "Mut", gruby: false, zawin: false), Kolory(j, p, v, w)).M(0.0, 3.0, 0.0, 3.0);
		}
	}

	private void Karta()
	{
		p.Children.Clear();
		if (edycja)
		{
			Edycja((id == null) ? null : Widok.D.Je(id));
			return;
		}
		Jednostka j = Widok.D.Je(id) ?? Widok.D.jednostki.FirstOrDefault();
		if (j == null)
		{
			p.Children.Add(U.T("Tu pojawi się karta formacji.", 16.0, "Mut"));
			return;
		}
		id = j.id;
		List<Osoba> list = Widok.D.konta.Where((Osoba k) =>
		{
			bool flag = k.jednostka == j.id;
			if (flag)
			{
				string stan = k.stan;
				flag = ((stan == "aktywne" || stan == "zawieszone") ? true : false);
			}
			return flag && k.jednostka == j.id;
		}).ToList();
		List<Jednostka> list2 = Widok.D.jednostki.Where((Jednostka x) => x.nad == j.id).ToList();
		TextBox uw = U.Tx(j.uwagi, "Uwagi", 300, wiele: true);
		uw.LostKeyboardFocus += delegate
		{
			if (uw.Text.Trim() != j.uwagi)
			{
				Ust(j, new
				{
					uwagi = uw.Text
				});
			}
		};
		UIElement[] array = new UIElement[11]
		{
			Naglowek(j),
			U.Zawin(U.P("Wydaj rozkaz", "rozkazy", () =>
			{
				RozkazMini.Otworz("j:" + j.id);
			}, Rodzaj.Glowny), U.P("Skład", "zespol", () =>
			{
				Sklad(j);
			}), U.P("Dodaj pododdział", "plus", () =>
			{
				Okienko(j.id);
			}), U.P("Edytuj", "edycja", () =>
			{
				edycja = true;
				Karta();
			}), U.P("Usuń", "kosz", () =>
			{
				Okno.Ja.Zapytaj("Usunąć formację?", "„" + j.nazwa + "” zniknie. Osoby zostaną bez przydziału, a formacje podległe przejdą wyżej.", "Usuń", (string _) => Widok.Api("jednostki/" + j.id + "/usun", new { }), grozne: true);
			}, Rodzaj.Grozny)).M(0.0, 0.0, 0.0, 16.0),
			Stan(j),
			U.Kreska(),
			U.Wiersz("Dowódca", Widok.D.O(j.dowodca)?.Nazwa ?? "nie wyznaczono"),
			U.Wiersz("Podlega", Widok.D.Je(j.nad)?.nazwa ?? "bezpośrednio pod sztab"),
			null,
			null,
			null,
			null,
			null
		};
		double? lat = j.lat;
		object obj = ((!lat.HasValue) ? "nie rozstawiona" : Geo.Mgrs(lat.GetValueOrDefault(), j.lon.Value));
		array[6] = U.Wiersz("Położenie", (string)obj);
		array[7] = ((list2.Count == 0) ? null : U.Wiersz("Razem z podległymi", Widok.D.Suma(j).opis.Replace("/", " z ")));
		array[8] = ((list2.Count == 0) ? null : U.Wiersz("Podległe formacje", string.Join(", ", list2.Select((Jednostka x) => x.nazwa))));
		array[9] = U.Pole("Uwagi", uw).M(0.0, 10.0, 0.0, 10.0);
		array[10] = U.T($"Osoby z kontem ({list.Count})", 15.0, "Mut", gruby: true);
		UIElement[] array2 = array;
		foreach (UIElement uIElement in array2)
		{
			if (uIElement != null)
			{
				p.Children.Add(uIElement);
			}
		}
		if (list.Count == 0)
		{
			p.Children.Add(U.T("Nikt nie jest jeszcze przydzielony. Naciśnij „Skład”.", 15.0, "Mut").M(0.0, 4.0));
		}
		foreach (Osoba item in list)
		{
			UIElementCollection children = p.Children;
			string stanowisko = item.stanowisko;
			children.Add(SztabW.Podpis(item, (stanowisko != null && stanowisko.Length > 0) ? item.stanowisko : U.Rola(item.rola), 38.0).M(0.0, 6.0));
		}
	}

	private void Edycja(Jednostka j)
	{
		TextBox n = U.Tx(j?.nazwa, "np. Policja, Grupa poszukiwawcza 1");
		TextBox z = U.Tx(j?.znak, "samo, z nazwy", 4);
		TextBox e = U.Tx((j?.etat ?? 0).ToString(), "", 4);
		string kol = j?.kolor ?? Barwy.FirstOrDefault((string b) => Widok.D.jednostki.All((Jednostka x) => x.kolor != b)) ?? Barwy[0];
		ComboBox nad = U.Lista((from x in Widok.D.Drzewo()
			where x.j.id != j?.id
			select (id: x.j.id, new string(' ', x.p * 3) + x.j.nazwa)).Prepend(("", "nie podlega innej")), j?.nad ?? "");
		ComboBox d = U.Lista((from k in Widok.D.konta
			where k.stan == "aktywne"
			select (id: k.id, Nazwa: k.Nazwa)).Prepend(("", "nie wyznaczono")), j?.dowodca ?? "");
		ContentControl pg = new ContentControl();
		WrapPanel bar = new WrapPanel();
		Bar();
		Pod();
		n.TextChanged += delegate
		{
			Pod();
		};
		z.TextChanged += delegate
		{
			Pod();
		};
		UIElement[] array = new UIElement[8]
		{
			U.N((j == null) ? "NOWA FORMACJA" : "EDYCJA FORMACJI", 22.0).M(0.0, 0.0, 0.0, 12.0),
			pg.M(0.0, 0.0, 0.0, 16.0),
			U.Pole("Nazwa", n),
			U.Pole("Kolor", bar),
			U.Siatka("*,12,*", null, U.Pole("Skrót na znaku (do 4 liter)", z), null, U.Pole("Ilu ludzi powinna mieć", e)),
			U.Pole("Dowódca", d),
			Widok.D.jednostki.Any((Jednostka x) => x.id != j?.id) ? U.Pole("Podlega", nad) : null,
			U.Zawin(U.Pa("Zapisz", "ok", async () =>
			{
				JsonElement jsonElement = await Klient.Api("jednostki" + ((j == null) ? "" : ("/" + j.id)), new
				{
					nazwa = n.Text,
					znak = z.Text,
					kolor = kol,
					nad = nad.Wyb(),
					dowodca = d.Wyb(),
					etat = (int.TryParse(e.Text, out var result) ? result : 0)
				});
				id = jsonElement.GetProperty("id").GetString();
				edycja = false;
				await Widok.S.Pobierz();
				Odswiez();
				Okno.Ja.Komunikat("Zapisano formację.");
			}, Rodzaj.Glowny), U.P("Anuluj", null, () =>
			{
				edycja = false;
				Karta();
			}))
		};
		foreach (UIElement uIElement in array)
		{
			if (uIElement != null)
			{
				p.Children.Add(uIElement);
			}
		}
		n.Focus();
		void Bar()
		{
			bar.Children.Clear();
			foreach (string b in from text in Barwy.Append(Barwy.Contains(kol) ? null : kol)
				where text != null
				select text)
			{
				bool t = b == kol;
				Button button = new Button
				{
					Width = 46.0,
					Height = 46.0,
					Margin = new Thickness(0.0, 0.0, 8.0, 8.0),
					Cursor = Cursors.Hand,
					Template = Kwadrat(b, t)
				};
				AutomationProperties.SetName(button, "Kolor " + b);
				button.Click += delegate
				{
					kol = b;
					Bar();
					Pod();
				};
				bar.Children.Add(button);
			}
		}
		void Pod()
		{
			pg.Content = U.Poziom(new Symbol(new Jednostka
			{
				kolor = kol,
				nazwa = n.Text,
				znak = z.Text
			}, 92.0), U.T("Tak będzie wyglądać na mapie\ni w telefonach.", 16.0, "Mut").Srodek().M(18.0));
		}
	}

	private static ControlTemplate Kwadrat(string b, bool t)
	{
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border));
		frameworkElementFactory.SetValue(Border.BackgroundProperty, Symbol.Pedzel(b));
		frameworkElementFactory.SetValue(Border.BorderThicknessProperty, new Thickness((!t) ? 1 : 5));
		frameworkElementFactory.SetResourceReference(Border.BorderBrushProperty, t ? "Bursztyn" : "Linia");
		return new ControlTemplate(typeof(Button))
		{
			VisualTree = frameworkElementFactory
		};
	}
}
