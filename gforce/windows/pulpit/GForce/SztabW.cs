using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace GForce;

public sealed class SztabW : Widok
{
	private readonly StackPanel dow = new StackPanel();

	private readonly StackPanel sily = new StackPanel();

	private readonly StackPanel lacz = new StackPanel();

	private readonly StackPanel szcz = new StackPanel();

	private readonly Grid mapa = new Grid();

	private readonly Grid prawa = new Grid();

	private readonly OsCzasu os = new OsCzasu();

	private readonly Border brak;

	private readonly Czat czat = new Czat();

	private readonly Przycisk zSz;

	private readonly Przycisk zCz;

	private readonly Grid lewa;

	private string rodz;

	private string id;

	private readonly ContentControl prawaTresc = new ContentControl();

	private readonly ScrollViewer szczS;

	private readonly Grid osP;

	private bool pokazany;

	public bool CzatOtwarty => zCz.Aktywny;

	public SztabW()
	{
		Margin = new Thickness(8.0);
		GridLength[] array = new GridLength[3]
		{
			new GridLength(296.0),
			new GridLength(1.0, GridUnitType.Star),
			new GridLength(326.0)
		};
		foreach (GridLength width in array)
		{
			ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = width
			});
		}
		lewa = U.Siatka("*", "auto,*,auto", U.Panel("Dowódca", "tarcza", dow, null, przewijaj: false), U.Panel("Siły i środki", "jednostki", sily, null, przewijaj: true, 6.0).M(0.0, 8.0, 0.0, 8.0), U.Panel("Łączność", "lacznosc", lacz, null, przewijaj: false));
		Children.Add(lewa);
		osP = U.Panel("Oś czasu", "zegar", os, null, przewijaj: false, 0.0);
		os.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
		Grid grid = U.Siatka("*", "*,auto", mapa, osP.M(0.0, 8.0));
		grid.Margin = new Thickness(8.0, 0.0, 8.0, 0.0);
		Grid.SetColumn(grid, 1);
		Children.Add(grid);
		os.Klik += (WpisD w) =>
		{
			double? lat = w.lat;
			if (lat.HasValue)
			{
				double valueOrDefault = lat.GetValueOrDefault();
				Widok.S.Mapa.M.Idz(valueOrDefault, w.lon.Value);
			}
		};
		brak = U.Ramka(new StackPanel(), "Tlo1", "Bursztyn", 22.0, "Bursztyn");
		brak.Poz(HorizontalAlignment.Center, VerticalAlignment.Center);
		brak.MaxWidth = 460.0;
		mapa.Children.Add(brak);
		zSz = U.P("Szczegóły", "lista", () =>
		{
			Zakl(c: false);
		}, Rodzaj.Zakladka);
		zCz = U.P("Komunikator", "czat", () =>
		{
			Zakl(c: true);
		}, Rodzaj.Zakladka);
		PlytaTlo element = new PlytaTlo
		{
			Nag = false
		};
		prawa.Children.Add(element);
		szczS = U.Przewin(szcz.M(14.0, 12.0, 14.0, 12.0));
		prawa.Children.Add(U.Siatka("*", "auto,*", U.Siatka("*,*", null, zSz, zCz).M(1.0, 1.0, 1.0), prawaTresc.M(0.0, 0.0, 0.0, 6.0)));
		Grid.SetColumn(prawa, 2);
		Children.Add(prawa);
		Zakl(c: false);
		SizeChanged += delegate
		{
			ColumnDefinitions[0].Width = new GridLength((!(ActualWidth < 760.0)) ? ((ActualWidth < 1300.0) ? 256 : 310) : 0);
			ColumnDefinitions[2].Width = new GridLength((!(ActualWidth < 980.0)) ? ((ActualWidth < 1300.0) ? 280 : 350) : 0);
			osP.Wid(ActualHeight > 470.0);
		};
	}

	public void Rozmowa(string k)
	{
		Zakl(c: true);
		czat.Wybierz(k);
	}

	private void Zakl(bool c)
	{
		zSz.Aktywny = !c;
		zCz.Aktywny = c;
		prawaTresc.Content = (c ? ((object)czat) : ((object)szczS));
		if (c && Sztab.D != null)
		{
			czat.Odswiez();
		}
	}

	public override void Pokazano()
	{
		MapaPanel mapaPanel = Widok.S.Mapa.Do(mapa);
		mapaPanel.M.Klik -= Klik;
		mapaPanel.M.Klik += Klik;
		Operacja operacja = Widok.D.operacja;
		if (operacja != null && operacja.lat.HasValue && (!pokazany || mapaPanel.Przeniesiona))
		{
			pokazany = true;
			mapaPanel.Wycentruj();
		}
	}

	private void Klik(string r, string i)
	{
		rodz = r;
		id = i;
		if (Widok.S.Teraz == "sztab")
		{
			Zakl(c: false);
			Szczegoly();
			Sily();
		}
	}

	public void Pozycje()
	{
		Lacz();
		if (rodz == "telefon")
		{
			Szczegoly();
		}
	}

	public void Tyk(long t)
	{
		os.Ustaw(Widok.D.dziennik, Widok.D.operacja, t);
	}

	public override void Odswiez()
	{
		Dowodca();
		Sily();
		Lacz();
		Szczegoly();
		if (zCz.Aktywny)
		{
			czat.Odswiez();
		}
		os.Ustaw(Widok.D.dziennik, Widok.D.operacja, Sztab.Czas);
		Brak();
	}

	private void Brak()
	{
		Operacja operacja = Widok.D.operacja;
		brak.Wid(operacja == null || operacja.stan == "planowana");
		if (brak.Visibility != Visibility.Visible)
		{
			return;
		}
		StackPanel stackPanel = (StackPanel)brak.Child;
		stackPanel.Children.Clear();
		stackPanel.Children.Add(U.N((operacja == null) ? "BRAK OPERACJI" : "OPERACJA NIEROZPOCZĘTA", 24.0, "Bursztyn"));
		if (!Widok.D.Dowodzi)
		{
			stackPanel.Children.Add(U.T("Poczekaj, aż dowódca rozpocznie operację. Ten ekran odświeży się sam.").M(0.0, 8.0));
			return;
		}
		stackPanel.Children.Add(U.T((operacja == null) ? "Przed rozpoczęciem pracy załóż operację: kryptonim, współrzędne, rozstawienie i rozkaz. Możesz też wczytać gotową misję szkoleniową." : $"„{operacja.kryptonim}” czeka na uzupełnienie i start. Brakuje rzeczy: {Widok.D.braki.Count}.").M(0.0, 8.0, 0.0, 16.0));
		stackPanel.Children.Add(U.Zawin(U.P((operacja == null) ? "Załóż operację" : "Dokończ i rozpocznij", "operacja", () =>
		{
			Widok.S.Idz("operacja");
		}, Rodzaj.Glowny), (operacja == null) ? U.P("Wybierz misję", "misje", () =>
		{
			Widok.S.Idz("misje");
		}) : null));
	}

	public static StackPanel Podpis(Osoba o, string pod, double r = 48.0, Action odsw = null)
	{
		Portret p = new Portret(r)
		{
			Inicjaly = (o?.Inicjaly ?? "?")
		};
		p.Foto = Klient.Foto(o, () =>
		{
			p.Foto = Klient.Foto(o, () =>
			{
			});
			odsw?.Invoke();
		});
		return U.Poziom(p, U.Pion(U.T(o?.Nazwa ?? "nieznana osoba", (r > 60.0) ? 19 : 16, "Tekst", gruby: true).Wmax(260.0), U.T(pod, 14.0, "Mut").Wmax(260.0)).Srodek().M(12.0));
	}

	private void Dowodca()
	{
		Osoba osoba = (from k in Widok.D.konta
			where k.rola == "administrator" && k.stan == "aktywne"
			orderby k.utworzono
			select k).FirstOrDefault() ?? Widok.D.konta.FirstOrDefault((Osoba k) => k.rola == "dowodca");
		dow.Children.Clear();
		if (osoba == null)
		{
			dow.Children.Add(U.T("Dane dowódcy zobaczysz przy pierwszym rozkazie.", 15.0, "Mut"));
			return;
		}
		UIElementCollection children = dow.Children;
		string stanowisko = osoba.stanowisko;
		children.Add(Podpis(osoba, (stanowisko != null && stanowisko.Length > 0) ? osoba.stanowisko : U.Rola(osoba.rola), 76.0));
		RozkazD rozkazD = Widok.D.rozkazy.FirstOrDefault((RozkazD x) => !x.odwolany.HasValue);
		if (rozkazD != null)
		{
			int num = Enumerable.Count(Widok.D.odpowiedzi, (OdpD x) => x.rozkaz == rozkazD.id);
			int num2 = Enumerable.Count(Widok.D.odpowiedzi, (OdpD x) =>
			{
				bool flag = x.rozkaz == rozkazD.id;
				if (flag)
				{
					bool flag2;
					switch (x.stan)
					{
					case "przyjęty":
					case "w toku":
					case "wykonany":
						flag2 = true;
						break;
					default:
						flag2 = false;
						break;
					}
					flag = flag2;
				}
				return flag;
			});
			dow.Children.Add(U.Ramka(U.Pion(U.T($"{U.Kod(rozkazD.rodzaj, rozkazD.numer)}, {Geo.Hm(rozkazD.czas)}, dla: {Widok.D.Adresat(rozkazD.dokogo)}", 13.0, "Bursztyn", gruby: true), new TextBlock
			{
				Text = rozkazD.tresc,
				FontSize = 15.0,
				FontFamily = Czcionki.Tekst,
				TextWrapping = TextWrapping.Wrap,
				MaxHeight = 58.0,
				TextTrimming = TextTrimming.WordEllipsis
			}.Kol("Tekst"), (Widok.D.Dowodzi && num > 0) ? U.T($"Przyjęło: {num2} z {num}", 13.0, (num2 == num) ? "Zielony" : "Mut", gruby: true).M(0.0, 3.0) : null), "Panel2", "Linia", 9.0, "Bursztyn").M(0.0, 10.0));
		}
		if (Widok.D.Dowodzi)
		{
			dow.Children.Add(U.Siatka("*,8,*", null, U.P("Rozkaz", "rozkazy", () =>
			{
				RozkazMini.Otworz();
			}, Rodzaj.Glowny), null, (osoba.id == Widok.D.ja.id && osoba.mafoto != 1) ? U.P("Dodaj zdjęcie", "foto", () =>
			{
				KartaW.ZmienFoto(Widok.D.ja.id);
			}) : U.P("Meldunki", "meldunki", () =>
			{
				Widok.S.Idz("meldunki");
			})).M(0.0, 10.0));
		}
	}

	private void Sily()
	{
		sily.Children.Clear();
		if (Widok.D.jednostki.Count == 0)
		{
			sily.Children.Add(U.T(Widok.D.Dowodzi ? "Nie ma jeszcze formacji. Dodaj własne, na przykład Policja albo Grupa poszukiwawcza." : "Nie masz jeszcze przydziału do formacji.", 15.0, "Mut").M(8.0, 6.0, 8.0, 8.0));
			if (Widok.D.Dowodzi)
			{
				sily.Children.Add(U.P("Dodaj formację", "plus", () =>
				{
					Widok.S.W<JednostkiW>("jednostki").Nowa();
				}).Poz(HorizontalAlignment.Left).M(8.0));
			}
			return;
		}
		foreach (var item2 in Widok.D.Drzewo())
		{
			Jednostka j = item2.j;
			int item = item2.p;
			Przycisk przycisk = new Przycisk(Rodzaj.Wiersz);
			przycisk.HorizontalContentAlignment = HorizontalAlignment.Stretch;
			przycisk.Padding = new Thickness(6 + item * 13, 3.0, 6.0, 4.0);
			przycisk.Aktywny = id == j.id;
			przycisk.Pasek = Motyw.Stan(j.gotowosc);
			UIElement[] array = new UIElement[3]
			{
				new Symbol(j, 32.0),
				null,
				null
			};
			UIElement[] array2 = new UIElement[2]
			{
				U.T(j.nazwa, 15.0, "Tekst", gruby: true, zawin: false),
				null
			};
			string zadanie = j.zadanie;
			string znak = j.znak;
			array2[1] = U.T(zadanie + ((znak != null && znak.Length > 0) ? (" · " + j.znak) : ""), 13.0, "Mut", gruby: false, zawin: false);
			array[1] = U.Pion(array2).Srodek().M(9.0);
			array[2] = U.Pion(U.T(Widok.D.Suma(j).opis, 14.0, Widok.D.Suma(j).brak ? "Bursztyn" : "Mut", gruby: true, zawin: false), j.lat.HasValue ? new Ikona("punkt", 13.0).Kol("Aktywny").Poz(HorizontalAlignment.Right) : null);
			przycisk.Content = U.Siatka("auto,*,auto", null, array);
			Przycisk przycisk2 = przycisk;
			przycisk2.ToolTip = j.nazwa + ", gotowość: " + j.gotowosc.Replace("zolty", "żółty");
			przycisk2.Click += delegate
			{
				rodz = "jednostka";
				id = j.id;
				Widok.S.Mapa.M.Wybrany = id;
				double? lat = j.lat;
				if (lat.HasValue)
				{
					double valueOrDefault = lat.GetValueOrDefault();
					Widok.S.Mapa.M.Idz(valueOrDefault, j.lon.Value);
				}
				Zakl(c: false);
				Szczegoly();
				Sily();
				Widok.S.Mapa.M.InvalidateVisual();
			};
			sily.Children.Add(przycisk2);
		}
	}

	private void Lacz()
	{
		lacz.Children.Clear();
		lacz.Children.Add(L(Widok.S.Polaczony ? "Zielony" : "Czerwony", "Serwer sztabu", Widok.S.Polaczony ? "połączony" : "brak"));
		lacz.Children.Add(L("Zielony", "Baza danych", Widok.S.Polaczony ? "gotowa" : "nieznana"));
		int num = Enumerable.Count(Widok.D.urzadzenia, (UrzD u) => u.sesje > 0 && Sztab.Czas - u.ostatnio < 90000);
		if (Widok.D.Dowodzi)
		{
			lacz.Children.Add(L((num > 0) ? "Zielony" : "Czarny", "Zalogowane stanowiska", num.ToString()));
		}
		string text = Widok.D.operacja?.Rozkaz.GetValueOrDefault("pierwotna");
		if (text != null && text.Length > 0)
		{
			lacz.Children.Add(U.T("Podstawowa: " + text, 14.0, "Mut").M(0.0, 6.0));
		}
		if (Widok.D.Dowodzi)
		{
			int num2 = Enumerable.Count(Widok.D.telefony, TelefonyW.Online);
			int num3 = Enumerable.Count(Widok.D.telefony, (TelD t) => !t.odlaczono.HasValue);
			lacz.Children.Insert(Math.Min(3, lacz.Children.Count), L((num2 > 0) ? "Zielony" : "Czarny", "Telefony", (num3 == 0) ? "brak" : $"{num2} z {num3}"));
		}
		static UIElement L(string kol, string t, string o)
		{
			return U.Siatka("auto,*,auto", null, U.Lampka(kol), U.T(t, 15.0, "Tekst", gruby: true, zawin: false).M(9.0), U.T(o, 14.0, "Mut", gruby: false, zawin: false)).M(0.0, 2.0, 0.0, 2.0);
		}
	}

	private void Szczegoly()
	{
		Buduj(szcz, rodz, id);
	}

	public static void Buduj(StackPanel szcz, string rodz, string id)
	{
		szcz.Children.Clear();
		Operacja o = Widok.D.operacja;
		double? lat;
		if (rodz == "jednostka")
		{
			Jednostka j = Widok.D.Je(id);
			if (j != null)
			{
				UIElement[] array = new UIElement[6]
				{
					JednostkiW.Naglowek(j),
					JednostkiW.Stan(j),
					U.Kreska(),
					null,
					null,
					null
				};
				lat = j.lat;
				object obj = ((!lat.HasValue) ? "nie ustawiono" : Geo.Mgrs(lat.GetValueOrDefault(), j.lon.Value, 4));
				array[3] = U.Wiersz("Położenie", (string)obj);
				array[4] = U.Wiersz("Dowódca", Widok.D.O(j.dowodca)?.Nazwa ?? "nie wyznaczono");
				array[5] = U.Wiersz("Ostatnia zmiana", (j.zmiana > 0) ? Geo.Hm(j.zmiana) : "–");
				A(array);
				if (!Widok.D.Dowodzi)
				{
					return;
				}
				A(new UIElement[1] { U.Zawin(U.P("Wydaj rozkaz", "rozkazy", () =>
				{
					RozkazMini.Otworz("j:" + j.id);
				}, Rodzaj.Glowny), U.P("Ustaw na mapie", "punkt", () =>
				{
					if (o == null)
					{
						Okno.Ja.Komunikat("Najpierw załóż operację.", blad: true);
					}
					else
					{
						Widok.S.Mapa.M.Wskaz("Wskaż położenie: " + j.nazwa, (double la, double lo) =>
						{
							Widok.Rob(() => Widok.Api("jednostki/" + j.id + "/polozenie", new
							{
								lat = la,
								lon = lo
							}));
						});
					}
				}), U.P("Pełna karta", "jednostki", () =>
				{
					Widok.S.W<JednostkiW>("jednostki").Wybierz(j.id);
				})).M(0.0, 14.0) });
				return;
			}
		}
		if (rodz == "punkt")
		{
			PunktD p = Widok.D.punkty.Find((PunktD x) => x.id == id);
			if (p != null)
			{
				A(new UIElement[5]
				{
					U.N(p.nazwa, 20.0, "Bursztyn"),
					U.T(U.Naz(U.Punkty, p.rodzaj), 15.0, "Mut").M(0.0, 0.0, 0.0, 10.0),
					U.Wiersz("MGRS", Geo.Mgrs(p.lat, p.lon)),
					U.Wiersz("Szerokość, długość", Geo.Dd(p.lat, p.lon)),
					U.Wiersz("Ustawiono", Geo.Hm(p.czas))
				});
				if (!Widok.D.Dowodzi)
				{
					return;
				}
				A(new UIElement[1] { U.Zawin(U.P("Usuń", "kosz", () =>
				{
					Okno.Ja.Zapytaj("Usunąć punkt?", p.nazwa, "Usuń", (string _) => Widok.Api("punkty/" + p.id, new { }), grozne: true);
				}, Rodzaj.Grozny)).M(0.0, 14.0) });
				return;
			}
		}
		if (rodz == "obszar")
		{
			ObszarD ob = Widok.D.obszary.Find((ObszarD x) => x.id == id);
			if (ob != null)
			{
				UIElement[] array2 = new UIElement[5]
				{
					U.N(ob.nazwa, 20.0, (ob.rodzaj == "zakaz") ? "Czerwony" : "Aktywny"),
					U.T((ob.rodzaj == "zakaz") ? "Strefa zakazana" : "Sektor", 15.0, "Mut").M(0.0, 0.0, 0.0, 10.0),
					U.Wiersz("Powierzchnia", Geo.Ha(Geo.Pole(ob.K))),
					U.Wiersz("Przydział", Widok.D.Je(ob.jednostka)?.nazwa ?? "brak"),
					null
				};
				object obj2;
				if (!(ob.rodzaj == "sektor"))
				{
					obj2 = null;
				}
				else
				{
					string text;
					if (ob.stan == "gotowy")
					{
						text = "przeszukany";
					}
					else
					{
						text = ((ob.stan == "wtoku") ? "w toku" : "nieprzeszukany");
					}
					string stankto = ob.stankto;
					obj2 = U.Wiersz("Stan", text + ((stankto != null && stankto.Length > 0) ? (", " + stankto) : ""), (ob.stan == "gotowy") ? "Zielony" : "Tekst");
				}
				array2[4] = (UIElement)obj2;
				A(array2);
				if (!Widok.D.Dowodzi)
				{
					return;
				}
				ComboBox l = U.Lista(Widok.D.jednostki.Select((Jednostka x) => (id: x.id, nazwa: x.nazwa)).Prepend(("", "bez przydziału")), ob.jednostka ?? "");
				l.SelectionChanged += delegate
				{
					Widok.Rob(() => Widok.Api("obszary/" + ob.id, new
					{
						jednostka = l.Wyb()
					}));
				};
				A(new UIElement[2]
				{
					U.Pole("Zmień przydział", l).M(0.0, 10.0, 0.0, 12.0),
					U.Zawin(U.P("Wyślij tu rozkazem", "rozkazy", () =>
					{
						string jednostka2 = ob.jednostka;
						RozkazMini.Otworz((jednostka2 != null) ? ("j:" + jednostka2) : "wszyscy", ob.id);
					}, Rodzaj.Glowny), U.P("Usuń", "kosz", () =>
					{
						Okno.Ja.Zapytaj("Usunąć obszar?", ob.nazwa, "Usuń", (string _) => Widok.Api("obszary/" + ob.id, new
						{
							usun = true
						}), grozne: true);
					}, Rodzaj.Grozny))
				});
				return;
			}
		}
		TelD tl;
		UIElement[] array3;
		object obj3;
		if (rodz == "telefon")
		{
			tl = Widok.D.telefony.Find((TelD x) => x.id == id);
			if (tl != null)
			{
				lat = tl.lat;
				if (lat.HasValue)
				{
					double valueOrDefault = lat.GetValueOrDefault();
					Osoba osoba = Widok.D.O(tl.konto);
					array3 = new UIElement[6];
					string znak = tl.znak;
					Jednostka jednostka = Widok.D.Je(osoba?.jednostka);
					array3[0] = Podpis(osoba, znak + ((jednostka != null) ? (", " + jednostka.nazwa) : ""), 64.0).M(0.0, 0.0, 0.0, 10.0);
					array3[1] = U.Wiersz("Położenie", Geo.Mgrs(valueOrDefault, tl.lon.Value));
					array3[2] = U.Wiersz("Podane", $"{Geo.Hm(tl.pozczas.Value)}, ±{tl.dokl:F0} m");
					array3[3] = U.Wiersz("Prędkość", $"{tl.predk.GetValueOrDefault() * 3.6:F1} km/h");
					int? bateria = tl.bateria;
					if (bateria.HasValue)
					{
						int valueOrDefault2 = bateria.GetValueOrDefault();
						if (valueOrDefault2 >= 0)
						{
							obj3 = valueOrDefault2 + "%";
							goto IL_0eb0;
						}
					}
					obj3 = "brak danych";
					goto IL_0eb0;
				}
			}
		}
		if (rodz == "zgloszenie")
		{
			ZglD zglD = Widok.D.zgloszenia.Find((ZglD x) => x.id == id);
			if (zglD != null)
			{
				A(new UIElement[1] { SluzbyW.Karta(zglD, mala: false) });
				return;
			}
		}
		if (rodz == "alarm")
		{
			AlarmD alarmD = Widok.D.alarmy.Find((AlarmD x) => x.id == id);
			if (alarmD != null)
			{
				A(new UIElement[3]
				{
					U.N("ALARM", 22.0, "Czerwony"),
					U.T(alarmD.nazwa, 16.0, "Tekst", gruby: true),
					U.T(alarmD.tresc).M(0.0, 4.0)
				});
				return;
			}
		}
		if (o == null)
		{
			A(new UIElement[2]
			{
				U.N("BRAK OPERACJI", 20.0, "Bursztyn"),
				U.T("Szczegóły pojawią się po założeniu operacji.", 15.0, "Mut")
			});
			return;
		}
		UIElement[] array4 = new UIElement[7]
		{
			U.N(o.kryptonim.ToUpper(), 22.0, "Bursztyn"),
			null,
			null,
			null,
			null,
			null,
			null
		};
		string rodzaj = o.rodzaj;
		string miejsce = o.miejsce;
		array4[1] = U.T(rodzaj + ((miejsce != null && miejsce.Length > 0) ? (", " + o.miejsce) : ""), 15.0, "Mut").M(0.0, 0.0, 0.0, 10.0);
		array4[2] = U.Wiersz("Stan", (o.stan == "trwa") ? "trwa" : "planowana", (o.stan == "trwa") ? "Zielony" : "Bursztyn");
		long? start = o.start;
		object obj4;
		if (start.HasValue)
		{
			long valueOrDefault3 = start.GetValueOrDefault();
			obj4 = U.Wiersz("Rozpoczęto (DTG)", Geo.Dtg(valueOrDefault3));
		}
		else
		{
			obj4 = null;
		}
		array4[3] = (UIElement)obj4;
		lat = o.lat;
		object obj5;
		if (lat.HasValue)
		{
			double valueOrDefault4 = lat.GetValueOrDefault();
			obj5 = U.Wiersz("Rejon", Geo.Mgrs(valueOrDefault4, o.lon.Value, 4) + ", promień " + Geo.M(o.promien));
		}
		else
		{
			obj5 = null;
		}
		array4[4] = (UIElement)obj5;
		array4[5] = U.Wiersz("Rozstawione formacje", $"{Enumerable.Count(Widok.D.jednostki, (Jednostka x) => x.lat.HasValue)} z {Widok.D.jednostki.Count}");
		array4[6] = U.Wiersz("Rozkazy", Widok.D.rozkazy.Count.ToString());
		A(array4);
		if (o.Misja != null)
		{
			A(new UIElement[2]
			{
				U.Kreska(),
				MisjeW.Przebieg(o)
			});
		}
		string valueOrDefault5 = o.Rozkaz.GetValueOrDefault("zadanie");
		if (valueOrDefault5 != null && valueOrDefault5.Length > 0)
		{
			A(new UIElement[3]
			{
				U.Kreska(),
				U.T("ZADANIE", 13.0, "Bursztyn", gruby: true),
				U.T(valueOrDefault5, 15.0)
			});
		}
		A(new UIElement[2]
		{
			U.Kreska(),
			U.T("Kliknij obiekt na mapie, aby zobaczyć szczegóły. Podwójne kliknięcie otwiera dużą mapę.", 14.0, "Mut")
		});
		return;
		IL_0eb0:
		array3[4] = U.Wiersz("Bateria", (string)obj3, (tl.bateria < 20) ? "Czerwony" : "Tekst");
		array3[5] = U.Zawin((tl.kamera == "wlaczona") ? U.P("Obraz na żywo", "kamera", () =>
		{
			Widok.S.W<KameryW>("kamery").Otworz(tl.id);
		}) : null, U.P("Wydaj rozkaz", "rozkazy", () =>
		{
			RozkazMini.Otworz("k:" + tl.konto);
		}, Rodzaj.Glowny), U.P("Napisz", "czat", () =>
		{
			Widok.S.Rozmowa("k:" + tl.konto);
		}), U.P("Karta telefonu", "telefon", () =>
		{
			Widok.S.W<TelefonyW>("telefony").Wybierz(tl.id);
		})).M(0.0, 14.0);
		A(array3);
		void A(params UIElement[] e)
		{
			foreach (UIElement uIElement in e)
			{
				if (uIElement != null)
				{
					szcz.Children.Add(uIElement);
				}
			}
		}
	}
}
