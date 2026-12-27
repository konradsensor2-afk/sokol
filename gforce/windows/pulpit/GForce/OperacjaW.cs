using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace GForce;

public sealed class OperacjaW : Widok
{
	private static readonly string[] Kroki = new string[5] { "Operacja", "Współrzędne", "Rozstawienie", "Rozkaz operacyjny", "Sprawdzenie i start" };

	private int krok;

	private bool edycja;

	private string opId = "?";

	private readonly StackPanel lista = new StackPanel();

	private readonly StackPanel tresc = new StackPanel();

	private readonly Grid mapa = new Grid();

	private readonly Grid uklad;

	private readonly ColumnDefinition kolMapy;

	private readonly TextBox kr = U.Tx("", "np. LEŚNY TROP", 40);

	private readonly TextBox mj = U.Tx("", "np. Stalowa Wola", 80);

	private readonly TextBox pr = U.Tx("2000", "", 6);

	private readonly TextBox lim = U.Tx("60", "", 4);

	private readonly ComboBox rodz = U.Lista(new string[6] { "poszukiwanie osoby", "ratownictwo", "zabezpieczenie", "klęska żywiołowa", "ćwiczenie", "inna" }.Select((string x) => (x: x, char.ToUpper(x[0]) + x.Substring(1, x.Length - 1))));

	private readonly Wsp wsp = Wsp.Pole(null, null, "Środek rejonu operacji");

	private readonly Dictionary<string, TextBox> roz = new Dictionary<string, TextBox>();

	private readonly CheckBox gra = U.Ptak("To misja z zadaniami na punkty i limitem czasu");

	private readonly StackPanel zadL = new StackPanel();

	private readonly StackPanel wydL = new StackPanel();

	private readonly List<(TextBox t, TextBox p)> zad = new List<(TextBox, TextBox)>();

	private readonly List<(TextBox m, TextBox t, CheckBox f)> wyd = new List<(TextBox, TextBox, CheckBox)>();

	private bool misjaZmieniona;

	public OperacjaW()
	{
		Margin = new Thickness(8.0);
		(string, string, string)[] akapity = MisjeW.Akapity;
		for (int num = 0; num < akapity.Length; num++)
		{
			string item = akapity[num].Item1;
			roz[item] = U.Tx("", "", 3000, wiele: true);
		}
		Miejsca.Podpinaj(mj, (double a, double o) =>
		{
			wsp.Ustaw(a, o);
			Widok.S.Mapa.M.Idz(a, o, 14.0);
		});
		gra.Checked += delegate
		{
			Kroki5();
		};
		gra.Unchecked += delegate
		{
			Kroki5();
		};
		uklad = new Grid();
		uklad.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(228.0)
		});
		uklad.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		kolMapy = new ColumnDefinition
		{
			Width = new GridLength(1.15, GridUnitType.Star)
		};
		uklad.ColumnDefinitions.Add(kolMapy);
		U.Panel("Przebieg", "lista", lista, null, przewijaj: true, 8.0).W(uklad, 0);
		U.Panel("Operacja", "operacja", tresc, null, przewijaj: true, 18.0).M(8.0).W(uklad, 0, 1);
		mapa.M(8.0).W(uklad, 0, 2);
		Children.Add(uklad);
		SizeChanged += delegate
		{
			uklad.ColumnDefinitions[0].Width = new GridLength((ActualWidth < 1000.0) ? 172 : 228);
		};
	}

	public void Krok(int k)
	{
		if (Widok.D.operacja?.Misja != null || Widok.D.operacja == null || Widok.D.operacja.stan == "planowana")
		{
			krok = k;
			Wczytaj();
			Kroki5();
		}
	}

	public override void Pokazano()
	{
		if (kolMapy.Width.Value > 0.0)
		{
			Widok.S.Mapa.Do(mapa);
		}
	}

	public override void Odswiez()
	{
		Operacja operacja = Widok.D.operacja;
		if (operacja?.id + operacja?.stan != opId)
		{
			bool num = opId == "?" || operacja?.id + "planowana" != opId;
			opId = operacja?.id + operacja?.stan;
			edycja = false;
			if (num)
			{
				krok = 0;
			}
			Wczytaj();
			Kroki5();
		}
		else
		{
			bool flag = operacja?.stan == "trwa" && !edycja;
			if (!flag)
			{
				int num2 = krok;
				flag = ((num2 == 2 || num2 == 4) ? true : false);
			}
			if (flag)
			{
				Kroki5();
			}
			else
			{
				Lista();
			}
		}
	}

	private void Wczytaj()
	{
		Operacja operacja = Widok.D.operacja;
		if (operacja == null)
		{
			foreach (TextBox value in roz.Values)
			{
				value.Text = "";
			}
			TextBox textBox = kr;
			TextBox textBox2 = mj;
			string text = (wsp.T.Text = "");
			string text3 = text;
			text = (textBox2.Text = text3);
			string text5 = text;
			textBox.Text = text5;
			pr.Text = "2000";
			gra.IsChecked = false;
			zad.Clear();
			wyd.Clear();
			zadL.Children.Clear();
			wydL.Children.Clear();
			return;
		}
		kr.Text = operacja.kryptonim;
		rodz.Ustaw(operacja.rodzaj);
		mj.Text = operacja.miejsce;
		pr.Text = operacja.promien.ToString();
		double? lat = operacja.lat;
		if (lat.HasValue)
		{
			double valueOrDefault = lat.GetValueOrDefault();
			wsp.Ustaw(valueOrDefault, operacja.lon.Value);
		}
		foreach (var (key, textBox4) in roz)
		{
			textBox4.Text = operacja.Rozkaz.GetValueOrDefault(key) ?? "";
		}
		zad.Clear();
		wyd.Clear();
		zadL.Children.Clear();
		wydL.Children.Clear();
		gra.IsChecked = operacja.Misja != null;
		MisjaD misja = operacja.Misja;
		if (misja != null)
		{
			lim.Text = misja.limit.ToString();
			foreach (ZadD zadanium in misja.zadania)
			{
				DodZad(zadanium.tekst, zadanium.pkt);
			}
			foreach (WydD wydarzenium in misja.wydarzenia)
			{
				DodWyd(wydarzenium.min, wydarzenium.tekst, wydarzenium.falszywe);
			}
		}
		misjaZmieniona = false;
	}

	private void DodZad(string t = "", int p = 10)
	{
		TextBox textBox = U.Tx(t, "Treść zadania", 300);
		TextBox textBox2 = U.Tx(p.ToString(), "pkt", 4);
		(TextBox a, TextBox b) w = (a: textBox, b: textBox2);
		zad.Add(w);
		Grid r = null;
		r = U.Siatka("*,6,64,6,auto", null, textBox, null, textBox2, null, U.P("", "kosz", () =>
		{
			zad.Remove(w);
			zadL.Children.Remove(r);
			misjaZmieniona = true;
		}).Dymek("Usuń zadanie"));
		textBox.TextChanged += delegate
		{
			misjaZmieniona = true;
		};
		textBox2.TextChanged += delegate
		{
			misjaZmieniona = true;
		};
		zadL.Children.Add(r.M(0.0, 0.0, 0.0, 6.0));
		misjaZmieniona = true;
	}

	private void DodWyd(int m = 10, string t = "", bool f = false)
	{
		TextBox textBox = U.Tx(m.ToString(), "min", 4);
		TextBox textBox2 = U.Tx(t, "Treść wydarzenia", 500);
		CheckBox checkBox = U.Ptak("fałszywe", f);
		(TextBox a, TextBox b, CheckBox c) w = (a: textBox, b: textBox2, c: checkBox);
		wyd.Add(w);
		Grid r = null;
		r = U.Siatka("58,6,*,8,auto,6,auto", null, textBox, null, textBox2, null, checkBox, null, U.P("", "kosz", () =>
		{
			wyd.Remove(w);
			wydL.Children.Remove(r);
			misjaZmieniona = true;
		}).Dymek("Usuń wydarzenie"));
		textBox.TextChanged += delegate
		{
			misjaZmieniona = true;
		};
		textBox2.TextChanged += delegate
		{
			misjaZmieniona = true;
		};
		wydL.Children.Add(r.M(0.0, 0.0, 0.0, 6.0));
		misjaZmieniona = true;
	}

	private async Task Zapisz()
	{
		if (kr.Text.Trim() == "")
		{
			krok = 0;
			Kroki5();
			throw new BladApi(400, "Podaj kryptonim operacji.");
		}
		(double, double)? wartosc = wsp.Wartosc;
		if (!wartosc.HasValue && wsp.T.Text.Trim() != "")
		{
			throw new BladApi(400, "Nie rozpoznaję współrzędnych. Popraw je w kroku 2.");
		}
		object obj = ((gra.IsChecked == true) ? new
		{
			nazwa = (Widok.D.operacja?.Misja?.nazwa ?? kr.Text.Trim()),
			limit = I(lim, 60),
			zadania = (from z in zad
				where z.t.Text.Trim() != ""
				select new
				{
					tekst = z.t.Text,
					pkt = I(z.p, 0)
				}).ToArray(),
			wydarzenia = (from z in wyd
				where z.t.Text.Trim() != ""
				select new
				{
					min = I(z.m, 0),
					tekst = z.t.Text,
					falszywe = (z.f.IsChecked == true)
				}).ToArray()
		} : null);
		await Widok.Api("operacja", new
		{
			kryptonim = kr.Text,
			rodzaj = rodz.Wyb(),
			miejsce = mj.Text,
			lat = wartosc?.Item1,
			lon = wartosc?.Item2,
			promien = I(pr, 2000),
			rozkaz = roz.ToDictionary((KeyValuePair<string, TextBox> x) => x.Key, (KeyValuePair<string, TextBox> x) => x.Value.Text),
			misja = ((misjaZmieniona || Widok.D.operacja == null) ? obj : null)
		});
		misjaZmieniona = false;
		opId = Widok.D.operacja?.id + Widok.D.operacja?.stan;
		static int I(TextBox t, int d)
		{
			if (!int.TryParse(t.Text, out var result))
			{
				return d;
			}
			return result;
		}
	}

	private void Lista()
	{
		lista.Children.Clear();
		Operacja o = Widok.D.operacja;
		if (o?.stan == "trwa" && !edycja)
		{
			(string, string, Action)[] array = new (string, string, Action)[4]
			{
				("Pokaż na mapie", "mapa", () =>
				{
					Widok.S.Idz("mapa");
				}),
				("Rozkazy", "rozkazy", () =>
				{
					Widok.S.Idz("rozkazy");
				}),
				("Dziennik", "dziennik", () =>
				{
					Widok.S.Idz("dziennik");
				}),
				("Gogle VR", "gogle", () =>
				{
					Widok.S.Idz("vr");
				})
			};
			for (int num = 0; num < array.Length; num++)
			{
				(string, string, Action) tuple = array[num];
				string item = tuple.Item1;
				string item2 = tuple.Item2;
				Action item3 = tuple.Item3;
				Przycisk przycisk = U.P(item, item2, item3);
				przycisk.HorizontalContentAlignment = HorizontalAlignment.Left;
				lista.Children.Add(przycisk.M(0.0, 0.0, 0.0, 6.0));
			}
			return;
		}
		bool[] array2 = new bool[5]
		{
			o != null,
			o?.lat.HasValue ?? false,
			o != null && !Widok.D.braki.Any((string b) => b.Contains("mapie") || b.Contains("Rozstaw")),
			o != null && !Widok.D.braki.Any((string b) => b.Contains("rozkazie") || b.Contains("łączności")),
			o != null && Widok.D.braki.Count == 0
		};
		for (int num2 = 0; num2 < 5; num2++)
		{
			int n = num2;
			Przycisk przycisk2 = new Przycisk(Rodzaj.Wiersz);
			przycisk2.Aktywny = krok == num2;
			przycisk2.HorizontalContentAlignment = HorizontalAlignment.Stretch;
			przycisk2.Padding = new Thickness(12.0, 9.0, 8.0, 10.0);
			przycisk2.Content = U.Siatka("auto,*,auto", null, U.N((num2 + 1).ToString(), 22.0, (krok == num2) ? "Bursztyn" : "Mut").M(0.0, 0.0, 12.0), U.T(Kroki[num2], 16.0, "Tekst", krok == num2), new Ikona(array2[num2] ? "ok" : "kropki", 19.0).Kol(array2[num2] ? "Zielony" : "Mut"));
			Przycisk przycisk3 = przycisk2;
			przycisk3.Click += async delegate
			{
				if (n > 0 && Widok.D.operacja == null)
				{
					try
					{
						await Zapisz();
					}
					catch (BladApi bladApi)
					{
						Okno.Ja.Komunikat(bladApi.Message, blad: true);
						return;
					}
				}
				krok = n;
				Kroki5();
			};
			lista.Children.Add(przycisk3);
		}
		if (o == null)
		{
			return;
		}
		lista.Children.Add(U.P((o.stan == "trwa") ? "Zakończ zmiany" : "Porzuć plan", (o.stan == "trwa") ? "ok" : "kosz", () =>
		{
			if (o.stan == "trwa")
			{
				edycja = false;
				Kroki5();
			}
			else
			{
				Okno.Ja.Zapytaj("Porzucić plan operacji?", "Plan „" + o.kryptonim + "” z punktami i rozkazem zostanie usunięty.", "Porzuć plan", (string _) => Widok.Api("operacja/koniec", new { }), grozne: true);
			}
		}, Rodzaj.Duch).M(0.0, 14.0));
	}

	private static void Odepnij(params FrameworkElement[] e)
	{
		foreach (FrameworkElement frameworkElement in e)
		{
			if (frameworkElement.Parent is Panel panel)
			{
				panel.Children.Remove(frameworkElement);
			}
		}
	}

	private void Dalej(string t = "Zapisz i dalej")
	{
		tresc.Children.Add(U.Zawin(U.Pa(t, "prawo", async () =>
		{
			await Zapisz();
			krok++;
			Kroki5();
		}, Rodzaj.Glowny), (krok > 0) ? U.P("Wstecz", "lewo", () =>
		{
			krok--;
			Kroki5();
		}) : null).M(0.0, 14.0));
	}

	private void Kroki5()
	{
		if (Okno.Ja.Sztab == null)
		{
			return;
		}
		Lista();
		Odepnij(kr, mj, pr, rodz, wsp, gra, zadL, wydL, lim);
		foreach (TextBox value in roz.Values)
		{
			Odepnij(value);
		}
		tresc.Children.Clear();
		Operacja o = Widok.D.operacja;
		bool flag = o?.stan == "trwa" && !edycja;
		if (!flag)
		{
			flag = (uint)(krok - 1) <= 1u;
		}
		bool flag2 = flag;
		kolMapy.Width = (flag2 ? new GridLength(1.15, GridUnitType.Star) : new GridLength(0.0));
		mapa.Wid(flag2);
		if (flag2 && Widok.S.Teraz == "operacja")
		{
			Widok.S.Mapa.Do(mapa);
		}
		if (o?.stan == "trwa" && !edycja)
		{
			string kryptonim = o.kryptonim;
			string rodzaj = o.rodzaj;
			string miejsce = o.miejsce;
			Nag(kryptonim, rodzaj + ((miejsce != null && miejsce.Length > 0) ? (", " + o.miejsce) : ""));
			A(new UIElement[4]
			{
				U.Wiersz("Rozpoczęto", Geo.Dhm(o.start.Value)),
				U.Wiersz("Środek rejonu", Geo.Mgrs(o.lat.Value, o.lon.Value)),
				U.Wiersz("Promień", Geo.M(o.promien)),
				U.Zawin(U.P("Zmień dane i rozkaz", "edycja", () =>
				{
					edycja = true;
					krok = 0;
					Wczytaj();
					Kroki5();
				}), U.P("Zakończ operację", "stop", () =>
				{
					Okno.Ja.Zapytaj("Zakończyć operację?", "„" + o.kryptonim + "” trafi do archiwum. Formacje wrócą do gotowości, a rozkazy przestaną przyjmować odpowiedzi.", "Zakończ operację", (string _) => Widok.Api("operacja/koniec", new { }), grozne: true);
				}, Rodzaj.Grozny)).M(0.0, 14.0)
			});
			if (o.Misja != null)
			{
				A(new UIElement[2]
				{
					U.Kreska(),
					MisjeW.Przebieg(o, szeroko: true)
				});
			}
			A(new UIElement[2]
			{
				U.Kreska(),
				MisjeW.Rozkaz5(o.Rozkaz)
			});
			return;
		}
		double? lat;
		switch (krok)
		{
		case 0:
			Nag("1. Operacja", "Nazwij operację i określ jej rodzaj.");
			A(new UIElement[2]
			{
				U.Pole("Kryptonim", kr),
				U.Pole("Rodzaj operacji", rodz)
			});
			if (o == null)
			{
				A(new UIElement[1] { U.Ramka(U.Siatka("*,auto", null, U.T("Ćwiczysz z podopiecznymi? Wczytaj gotową misję z opisem i zadaniami.", 15.0).M(0.0, 0.0, 12.0), U.P("Misje", "misje", () =>
				{
					Widok.S.Idz("misje");
				})), "Panel2", "Linia", 12.0, "Bursztyn").M(0.0, 4.0, 0.0, 12.0) });
			}
			A(new UIElement[1] { gra.M(0.0, 4.0, 0.0, 10.0) });
			if (gra.IsChecked == true)
			{
				A(new UIElement[7]
				{
					U.Pole("Limit czasu w minutach", lim.W(110.0).Poz(HorizontalAlignment.Left)),
					U.T("Zadania i punkty", 14.0, "Mut", gruby: true).M(0.0, 0.0, 0.0, 5.0),
					zadL,
					U.P("Dodaj zadanie", "plus", () =>
					{
						DodZad();
					}).Poz(HorizontalAlignment.Left).M(0.0, 0.0, 0.0, 14.0),
					U.T("Wydarzenia: minuta, treść, czy to fałszywa informacja", 14.0, "Mut", gruby: true).M(0.0, 0.0, 0.0, 5.0),
					wydL,
					U.P("Dodaj wydarzenie", "plus", () =>
					{
						DodWyd();
					}).Poz(HorizontalAlignment.Left)
				});
			}
			Dalej();
			return;
		case 1:
			Nag("2. Współrzędne", "Wpisz współrzędne, znajdź miejscowość albo wskaż miejsce na mapie.");
			A(new UIElement[4]
			{
				U.Pole("Miejscowość lub nazwa miejsca", mj),
				wsp,
				U.P("Wskaż na mapie", "punkt", () =>
				{
					Widok.S.Mapa.M.Wskaz("Kliknij środek rejonu operacji", (double a, double l) =>
					{
						wsp.Ustaw(a, l);
					});
				}).Poz(HorizontalAlignment.Left).M(0.0, 0.0, 0.0, 14.0),
				U.Pole("Promień rejonu w metrach", pr.W(130.0).Poz(HorizontalAlignment.Left))
			});
			Dalej();
			return;
		case 2:
			Nag("3. Rozstawienie", "Ustaw stanowisko dowodzenia, punkt zbiórki i formacje. Wymagane pozycje są oznaczone.");
			foreach (var item3 in U.Punkty.Take(6))
			{
				string k = item3.Item1;
				string item = item3.Item2;
				PunktD p = Widok.D.punkty.LastOrDefault((PunktD x) => x.rodzaj == k);
				string text = k;
				flag = ((text == "sd" || text == "zbiorka") ? true : false);
				bool flag3 = flag;
				A(new UIElement[1] { U.Siatka("auto,*,auto", null, new Ikona((p != null) ? "ok" : (flag3 ? "alarm" : "kropki"), 20.0).Kol((p != null) ? "Zielony" : (flag3 ? "Bursztyn" : "Mut")).M(0.0, 0.0, 11.0), U.Pion(U.T(item + (flag3 ? " (wymagane)" : ""), 16.0, "Tekst", gruby: true), U.T((p != null) ? (Geo.Mgrs(p.lat, p.lon, 4) + ", " + p.nazwa) : "nie ustawiono", 14.0, "Mut")), U.Poziom(U.P("Na mapie", "punkt", () =>
				{
					MapaW.Punkt(k);
				}), U.P("", "edycja", () =>
				{
					string text7 = k;
					PunktD punktD = p;
					double? a = ((punktD != null) ? new double?(punktD.lat) : o?.lat);
					PunktD punktD2 = p;
					MapaW.PunktDialog(text7, a, (punktD2 != null) ? new double?(punktD2.lon) : o?.lon);
				}).Dymek("Wpisz współrzędne").M(6.0))).M(0.0, 4.0, 0.0, 4.0) });
			}
			A(new UIElement[3]
			{
				U.Zawin(U.P("Narysuj sektor", "sektor", () =>
				{
					MapaW.Obszar("sektor");
				}), U.P("Strefa zakazana", "zakaz", () =>
				{
					MapaW.Obszar("zakaz");
				})).M(0.0, 10.0, 0.0, 4.0),
				U.Kreska(8.0),
				U.T("Formacje", 17.0, "Tekst", gruby: true).M(0.0, 0.0, 0.0, 6.0)
			});
			if (Widok.D.jednostki.Count == 0)
			{
				A(new UIElement[2]
				{
					U.T("Nie ma jeszcze formacji. Dodaj co najmniej jedną i ustaw ją na mapie.", 15.0, "Mut").M(0.0, 0.0, 0.0, 8.0),
					U.Zawin(U.P("Dodaj formację", "plus", () =>
					{
						Widok.S.W<JednostkiW>("jednostki").Nowa();
					}))
				});
			}
			foreach (var item4 in Widok.D.Drzewo())
			{
				Jednostka j = item4.j;
				int item2 = item4.p;
				UIElement[] array = new UIElement[1];
				UIElement[] array2 = new UIElement[3]
				{
					new Symbol(j, 34.0).M(item2 * 14, 0.0, 10.0),
					null,
					null
				};
				UIElement[] array3 = new UIElement[2]
				{
					U.T(j.nazwa, 15.0, "Tekst", gruby: true, zawin: false),
					null
				};
				lat = j.lat;
				object obj = ((!lat.HasValue) ? "nie rozstawiona" : Geo.Mgrs(lat.GetValueOrDefault(), j.lon.Value, 4));
				array3[1] = U.T((string)obj, 13.0, j.lat.HasValue ? "Zielony" : "Mut", gruby: false, zawin: false);
				array2[1] = U.Pion(array3).Srodek();
				array2[2] = U.Poziom(U.P("Ustaw", "punkt", () =>
				{
					Widok.S.Mapa.M.Wskaz("Kliknij położenie: " + j.nazwa, (double a, double l) =>
					{
						Widok.Rob(() => Widok.Api("jednostki/" + j.id + "/polozenie", new
						{
							lat = a,
							lon = l
						}));
					});
				}), j.lat.HasValue ? U.P("", "x", () =>
				{
					Widok.Rob(() => Widok.Api("jednostki/" + j.id + "/polozenie", new
					{
						usun = true
					}));
				}).Dymek("Zdejmij z mapy").M(6.0) : null);
				array[0] = U.Siatka("auto,*,auto", null, array2).M(0.0, 3.0, 0.0, 3.0);
				A(array);
			}
			Dalej("Dalej");
			return;
		case 3:
		{
			Nag("4. Rozkaz operacyjny", "Pięć punktów. Wymagane są zadanie i łączność podstawowa.");
			string text2 = "";
			(string, string, string)[] akapity = MisjeW.Akapity;
			for (int num = 0; num < akapity.Length; num++)
			{
				var (text3, text4, text5) = akapity[num];
				if (text5 != text2)
				{
					text2 = text5;
					A(new UIElement[1] { U.N(text5 + ". " + MisjeW.Punkt5[int.Parse(text5)], 18.0, "Bursztyn").M(0.0, 8.0, 0.0, 8.0) });
				}
				TextBox textBox = roz[text3];
				switch (text3)
				{
				case "pierwotna":
				case "zapasowa":
				case "awaryjna":
				case "ostateczna":
					flag = true;
					break;
				default:
					flag = false;
					break;
				}
				textBox.MinHeight = (flag ? 38 : 74);
				string text6 = text4;
				flag = ((text3 == "zadanie" || text3 == "pierwotna") ? true : false);
				A(new UIElement[1] { U.Pole(text6 + (flag ? " (wymagane)" : ""), roz[text3]) });
			}
			Dalej();
			return;
		}
		}
		Nag("5. Sprawdzenie i start", "Operacja ruszy dopiero, gdy wszystko jest gotowe.");
		if (o == null)
		{
			return;
		}
		if (Widok.D.braki.Count == 0)
		{
			A(new UIElement[1] { U.Ramka(U.Poziom(new Ikona("ok", 26.0).Kol("Zielony").M(0.0, 0.0, 12.0), U.T("Wszystko gotowe do rozpoczęcia.", 18.0, "Tekst", gruby: true)), "Panel2", "Linia", 14.0, "Zielony").M(0.0, 0.0, 0.0, 12.0) });
		}
		else
		{
			foreach (string b in Widok.D.braki)
			{
				A(new UIElement[1] { U.Ramka(U.Siatka("auto,*,auto", null, new Ikona("alarm").Kol("Bursztyn").M(0.0, 0.0, 12.0), U.T(b), U.P("Uzupełnij", "prawo", () =>
				{
					krok = (b.Contains("współrzędne") ? 1 : ((b.Contains("mapie") || b.Contains("Rozstaw")) ? 2 : 3));
					Kroki5();
				})), "Panel2", "Linia", 10.0, "Bursztyn").M(0.0, 0.0, 0.0, 8.0) });
			}
		}
		UIElement[] array4 = new UIElement[4]
		{
			U.Wiersz("Kryptonim", o.kryptonim),
			null,
			null,
			null
		};
		lat = o.lat;
		object obj2 = ((!lat.HasValue) ? "brak" : (Geo.Mgrs(lat.GetValueOrDefault(), o.lon.Value) + ", " + Geo.M(o.promien)));
		array4[1] = U.Wiersz("Rejon", (string)obj2);
		array4[2] = U.Wiersz("Rozstawione formacje", Enumerable.Count(Widok.D.jednostki, (Jednostka x) => x.lat.HasValue).ToString());
		MisjaD misja = o.Misja;
		array4[3] = ((misja != null) ? U.Wiersz("Misja", $"{misja.nazwa}, {misja.limit} min, {misja.Max} pkt") : null);
		A(array4);
		Przycisk przycisk = U.Pa((o.stan == "trwa") ? "Zapisz zmiany" : "Rozpocznij operację", "start", async () =>
		{
			if (o.stan == "trwa")
			{
				await Zapisz();
				edycja = false;
				Kroki5();
			}
			else
			{
				await Widok.Api("operacja/start", new { });
				Okno.Ja.Komunikat("Operacja rozpoczęta.");
				Widok.S.Idz("sztab");
			}
		}, Rodzaj.Glowny);
		przycisk.MinHeight = 50.0;
		przycisk.IsEnabled = o.stan == "trwa" || Widok.D.braki.Count == 0;
		A(new UIElement[3]
		{
			(o.stan == "planowana") ? U.Pa(o.lobby.HasValue ? "Przejdź do lobby" : "Otwórz lobby", "lobby", async () =>
			{
				if (!o.lobby.HasValue)
				{
					await Widok.Api("lobby/otworz", new { });
				}
				Widok.S.Idz("lobby");
			}).M(0.0, 18.0) : null,
			przycisk.M(0.0, 10.0),
			U.P("Wstecz", "lewo", () =>
			{
				krok = 3;
				Kroki5();
			}, Rodzaj.Duch).Poz(HorizontalAlignment.Left).M(0.0, 8.0)
		});
		void A(params UIElement[] e)
		{
			foreach (UIElement uIElement in e)
			{
				if (uIElement != null)
				{
					tresc.Children.Add(uIElement);
				}
			}
		}
		void Nag(string text7, string t2)
		{
			A(new UIElement[2]
			{
				U.N(text7.ToUpper(), 24.0),
				U.T(t2, 16.0, "Mut").M(0.0, 2.0, 0.0, 16.0)
			});
		}
	}
}
