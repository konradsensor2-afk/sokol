using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace GForce;

public sealed class MapaW : Widok
{
	private readonly Grid m = new Grid();

	private readonly StackPanel nar = new StackPanel();

	private readonly TextBlock op = U.N("", 17.0, "Bursztyn");

	private readonly TextBlock dtg = U.Mono("", 13.0);

	private readonly TextBlock czas = U.Mono("", 13.0, "Aktywny");

	private readonly TextBlock klauz = U.T("", 12.0, "Mut", gruby: true, zawin: false);

	private readonly StackPanel karta = new StackPanel();

	private readonly Border kartaB;

	private readonly Border ost;

	private readonly TextBlock ostT = U.T("", 15.0, "Tekst", gruby: true, zawin: false);

	private readonly Przycisk alarm;

	private string rodz;

	private string id;

	public MapaW()
	{
		Children.Add(m);
		Przycisk przycisk = U.P("", "menu", () =>
		{
			Widok.S.MenuNaMapie = !Widok.S.MenuNaMapie;
			Widok.S.Uklad();
		}).Dymek("Menu programu");
		przycisk.Height = 46.0;
		przycisk.Width = 46.0;
		Border border = U.Ramka(U.Pion(U.Siatka("auto,*,auto", null, op, null, klauz.M(14.0)), U.Poziom(dtg, czas.M(12.0))), "Tlo1", "Linia", 6.0, "Bursztyn");
		border.Padding = new Thickness(10.0, 3.0, 12.0, 4.0);
		StackPanel stackPanel = U.Pion(U.Poziom(przycisk, border.M(8.0)), nar.M(0.0, 10.0));
		stackPanel.Poz(HorizontalAlignment.Left, VerticalAlignment.Top).M(12.0, 12.0);
		Children.Add(stackPanel);
		alarm = U.P("Alarm", "alarm", () =>
		{
			if (Widok.D.operacja == null)
			{
				Okno.Ja.Komunikat("Alarm działa podczas operacji.", blad: true);
			}
			else
			{
				Widok.S.NowyAlarm();
			}
		}, Rodzaj.Grozny);
		alarm.Poz(HorizontalAlignment.Right, VerticalAlignment.Top).M(0.0, 12.0, 66.0);
		Children.Add(alarm);
		kartaB = U.Ramka(U.Siatka("*", "auto,*", U.P("", "x", Zamknij, Rodzaj.Duch).Dymek("Zamknij (Esc)").Poz(HorizontalAlignment.Right, VerticalAlignment.Top), U.Przewin(karta).M(0.0, -34.0)), "Tlo1", "Linia", 12.0, "Bursztyn");
		kartaB.Width = 330.0;
		kartaB.Poz(HorizontalAlignment.Right, VerticalAlignment.Top).M(0.0, 62.0, 66.0, 12.0);
		kartaB.Wid(w: false);
		Children.Add(kartaB);
		ost = U.Ramka(ostT, "Tlo1", "Linia", 8.0, "Bursztyn");
		ost.Poz(HorizontalAlignment.Center, VerticalAlignment.Bottom).M(0.0, 0.0, 0.0, 12.0);
		ost.MaxWidth = 620.0;
		ost.IsHitTestVisible = false;
		Children.Add(ost);
	}

	public override void Pokazano()
	{
		MapaPanel mapaPanel = Widok.S.Mapa.Do(m, Widok.D.Dowodzi ? 176.0 : 12.0, 74.0);
		mapaPanel.M.Klik -= Klik;
		mapaPanel.M.Klik += Klik;
		if (mapaPanel.Przeniesiona)
		{
			mapaPanel.Wycentruj();
		}
		mapaPanel.M.Focus();
		mapaPanel.Zgloszenia();
	}

	public override void Ukryto()
	{
		Zamknij();
	}

	private void Klik(string r, string i)
	{
		if (!(Widok.S.Teraz != "mapa"))
		{
			rodz = r;
			id = i;
			Karta();
		}
	}

	private void Zamknij()
	{
		rodz = (id = null);
		Karta();
	}

	public void Karta()
	{
		karta.Children.Clear();
		bool flag = rodz != null && id != null;
		if (flag)
		{
			SztabW.Buduj(karta, rodz, id);
		}
		kartaB.Wid(flag);
	}

	public void Tyk(string kr, string d, string t, string st)
	{
		op.Text = kr;
		dtg.Text = d;
		TextBlock textBlock = czas;
		Operacja operacja = Widok.D.operacja;
		textBlock.Text = ((operacja != null && operacja.start.HasValue) ? t : st);
		klauz.Text = ((Widok.D.operacja?.rodzaj == "ćwiczenie") ? "ĆWICZENIE" : "");
	}

	public override void Odswiez()
	{
		nar.Children.Clear();
		alarm.Wid(Widok.D.Dowodzi);
		if (Widok.D.Dowodzi)
		{
			Przycisk element = B("rozkazy", "Rozkaz", "Wydaj rozkaz (R)", () =>
			{
				RozkazMini.Otworz();
			});
			nar.Children.Add(element);
			nar.Children.Add(B("punkt", "Punkt", "Dodaj punkt (P)", () =>
			{
				Punkt("zbiorka");
			}));
			nar.Children.Add(B("sektor", "Sektor", "Narysuj sektor", () =>
			{
				Obszar("sektor");
			}));
			nar.Children.Add(B("zakaz", "Strefa SZ", "Strefa zakazana", () =>
			{
				Obszar("zakaz");
			}));
			nar.Children.Add(B("jednostki", "Formacja", "Ustaw formację na mapie", Jedn));
			nar.Children.Add(B("tarcza", "Strażnik", "Kto zamilkł, kto się nie rusza, kogo zmienić", StrazW.Pokaz));
		}
		RozkazD r = Widok.D.rozkazy.FirstOrDefault((RozkazD x) => !x.odwolany.HasValue);
		ost.Wid(r != null && (ActualWidth == 0.0 || ActualWidth > 900.0));
		if (r != null)
		{
			int num = Enumerable.Count(Widok.D.odpowiedzi, (OdpD x) => x.rozkaz == r.id);
			int num2 = Enumerable.Count(Widok.D.odpowiedzi, (OdpD x) =>
			{
				bool flag = x.rozkaz == r.id;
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
			ostT.Text = U.Kod(r.rodzaj, r.numer) + ", " + Geo.Hm(r.czas) + ((Widok.D.Dowodzi && num > 0) ? $", przyjęło {num2} z {num}" : "") + ":  " + r.tresc.ReplaceLineEndings(" ");
			ost.SetResourceReference(Border.BorderBrushProperty, (num > 0 && num2 == num) ? "Zielony" : "Bursztyn");
		}
		if (rodz != null)
		{
			Karta();
		}
		static Przycisk B(string i, string t, string opis, Action k)
		{
			Przycisk przycisk = U.P(t, i, () =>
			{
				if (Widok.D.operacja == null)
				{
					Okno.Ja.Komunikat("Najpierw załóż operację.", blad: true);
				}
				else
				{
					k();
				}
			}).Dymek(opis);
			przycisk.HorizontalContentAlignment = HorizontalAlignment.Left;
			przycisk.Margin = new Thickness(0.0, 0.0, 0.0, 6.0);
			przycisk.Width = 148.0;
			przycisk.HorizontalAlignment = HorizontalAlignment.Left;
			return przycisk;
		}
	}

	public static void Punkt(string rodz, Action po = null)
	{
		Okno.Ja.Sztab.Mapa.M.Wskaz("Kliknij miejsce na mapie: " + U.Naz(U.Punkty, rodz).ToLower(), (double a, double o) =>
		{
			PunktDialog(rodz, a, o, po);
		});
	}

	public static void PunktDialog(string rodz, double? a, double? o, Action po = null)
	{
		ComboBox r = U.Lista(U.Punkty, rodz);
		TextBox n = U.Tx(U.Naz(U.Punkty, rodz), "", 40);
		r.SelectionChanged += delegate
		{
			if (U.Punkty.Any(((string, string) p) => p.Item2 == n.Text) || n.Text == "")
			{
				n.Text = U.Naz(U.Punkty, r.Wyb());
			}
		};
		Wsp w = Wsp.Pole(a, o);
		Okno.Ja.Dialog("Nowy punkt", "punkt", U.Pion(U.Pole("Rodzaj", r), U.Pole("Nazwa", n), w, U.Zawin(U.Pa("Zapisz punkt", "ok", async () =>
		{
			(double, double) tuple = w.Wartosc ?? throw new BladApi(400, "Podaj poprawne współrzędne.");
			await Widok.Api("punkty", new
			{
				rodzaj = r.Wyb(),
				nazwa = n.Text,
				lat = tuple.Item1,
				lon = tuple.Item2
			});
			Okno.Ja.ZamknijDialog();
			po?.Invoke();
		}, Rodzaj.Glowny), U.P("Anuluj", null, Okno.Ja.ZamknijDialog))));
	}

	public static void Obszar(string rodz, Action po = null)
	{
		Okno.Ja.Sztab.Mapa.M.Rysuj((rodz == "zakaz") ? "Klikaj narożniki strefy zakazanej" : "Klikaj narożniki sektora", (List<double[]> k) =>
		{
			TextBox n = U.Tx((rodz == "zakaz") ? "Strefa zakazana" : ("Sektor " + (char)(65 + Enumerable.Count(Sztab.D.obszary, (ObszarD x) => x.rodzaj == "sektor") % 26)), "", 40);
			ComboBox j = U.Lista(Sztab.D.jednostki.Select((Jednostka x) => (id: x.id, nazwa: x.nazwa)).Prepend(("", "bez przydziału")));
			Okno.Ja.Dialog((rodz == "zakaz") ? "Strefa zakazana" : "Nowy sektor", "sektor", U.Pion(U.Wiersz("Powierzchnia", Geo.Ha(Geo.Pole(k))), U.Pole("Nazwa", n).M(0.0, 10.0, 0.0, 12.0), (rodz == "zakaz") ? null : U.Pole("Formacja", j), U.Zawin(U.Pa("Zapisz", "ok", async () =>
			{
				await Widok.Api("obszary", new
				{
					nazwa = n.Text,
					rodzaj = rodz,
					jednostka = ((rodz == "zakaz") ? "" : j.Wyb()),
					ksztalt = k.Select((double[] p) => new
					{
						lat = p[0],
						lon = p[1]
					}).ToArray()
				});
				Okno.Ja.ZamknijDialog();
				po?.Invoke();
			}, Rodzaj.Glowny), U.P("Anuluj", null, Okno.Ja.ZamknijDialog))));
		});
	}

	public static void JednostkaDialog(double a, double o)
	{
		ComboBox j = U.Lista(Widok.D.jednostki.Select((Jednostka x) => (id: x.id, nazwa: x.nazwa)));
		Okno.Ja.Dialog("Ustaw formację", "jednostki", U.Pion(U.Pole("Formacja", j), U.Wiersz("Miejsce", Geo.Mgrs(a, o)), U.Zawin(U.Pa("Ustaw tutaj", "ok", async () =>
		{
			await Widok.Api("jednostki/" + j.Wyb() + "/polozenie", new
			{
				lat = a,
				lon = o
			});
			Okno.Ja.ZamknijDialog();
		}, Rodzaj.Glowny), U.P("Anuluj", null, Okno.Ja.ZamknijDialog))), 420.0);
	}

	private void Jedn()
	{
		if (Widok.D.jednostki.Count == 0)
		{
			Widok.S.Idz("jednostki");
			return;
		}
		ComboBox j = U.Lista(Widok.D.jednostki.Select((Jednostka x) => (id: x.id, x.nazwa + (x.lat.HasValue ? " (rozstawiona)" : ""))));
		Okno.Ja.Dialog("Ustaw formację", "jednostki", U.Pion(U.Pole("Formacja", j), U.Zawin(U.P("Wskaż na mapie", "punkt", () =>
		{
			string id = j.Wyb();
			Okno.Ja.ZamknijDialog();
			Widok.S.Mapa.M.Wskaz("Kliknij położenie: " + Widok.D.Je(id).nazwa, (double a, double o) =>
			{
				Widok.Rob(() => Widok.Api("jednostki/" + id + "/polozenie", new
				{
					lat = a,
					lon = o
				}));
			});
		}, Rodzaj.Glowny), U.P("Anuluj", null, Okno.Ja.ZamknijDialog))));
	}
}
