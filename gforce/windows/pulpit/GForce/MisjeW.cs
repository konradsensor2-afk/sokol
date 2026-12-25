using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace GForce;

public sealed class MisjeW : Widok
{
	private readonly ContentControl c = new ContentControl();

	private Scenariusz wyb;

	private string slad;

	private bool edytuje;

	public static readonly (string k, string t, string kt)[] Akapity = new (string, string, string)[15]
	{
		("sytuacja", "Sytuacja: przeciwnik, teren, pogoda", "1"),
		("osoba", "Osoba lub przedmiot poszukiwań", "1"),
		("silywlasne", "Siły własne", "1"),
		("zadanie", "Zadanie: kto, co, gdzie, kiedy, po co", "2"),
		("zamiar", "Zamiar dowódcy i stan końcowy", "3"),
		("wykonanie", "Zadania dla formacji i fazy", "3"),
		("koordynacja", "Ustalenia koordynujące", "3"),
		("zabezpieczenie", "Zaopatrzenie i wyposażenie", "4"),
		("medyczne", "Zabezpieczenie medyczne", "4"),
		("dowodzenie", "Dowodzenie i następstwo", "5"),
		("pierwotna", "Łączność podstawowa", "5"),
		("zapasowa", "Łączność zapasowa", "5"),
		("awaryjna", "Łączność awaryjna", "5"),
		("ostateczna", "Łączność ostateczna", "5"),
		("sygnaly", "Hasła i sygnały", "5")
	};

	public static readonly string[] Punkt5 = new string[6] { "", "SYTUACJA", "ZADANIE", "WYKONANIE", "ZABEZPIECZENIE", "DOWODZENIE I ŁĄCZNOŚĆ" };

	private Wsp Ost;

	private static (Scenariusz s, ScenW w)[] Wlasne => Widok.D.scenariusze.Select((ScenW w) => (JsonSerializer.Deserialize<ScenD>(w.dane, Klient.J).Jako("w:" + w.id), w: w)).ToArray();

	private void Edytuj(ScenD s, string id)
	{
		edytuje = true;
		c.Content = new EdytorScen(s, id, () =>
		{
			edytuje = false;
			wyb = null;
			slad = null;
			Odswiez();
		});
	}

	public MisjeW()
	{
		Margin = new Thickness(8.0);
		Children.Add(c);
	}

	public override void Odswiez()
	{
		if (edytuje)
		{
			return;
		}
		string text = ((Widok.D.scenariusze.Count > 0) ? (Widok.D.scenariusze.Max((ScenW x) => x.zmiana) + "/" + Widok.D.scenariusze.Count) : "") + (Widok.D.operacja?.misja ?? "-") + Widok.D.operacja?.stan + wyb?.Id + Widok.D.Dowodzi;
		if (text == slad)
		{
			return;
		}
		slad = text;
		if (wyb != null)
		{
			Opis(wyb);
			return;
		}
		Operacja operacja = Widok.D.operacja;
		StackPanel stackPanel = U.Pion();
		if (operacja?.Misja != null)
		{
			stackPanel.Children.Add(U.Panel("Bieżąca misja: " + operacja.Misja.nazwa, "misje", Przebieg(operacja, szeroko: true), null, przewijaj: false, 16.0).M(0.0, 0.0, 0.0, 14.0));
		}
		stackPanel.Children.Add(U.N("MISJE SZKOLENIOWE", 26.0).M(4.0, 4.0, 0.0, 2.0));
		stackPanel.Children.Add(U.T(Widok.D.Dowodzi ? "Gry terenowe na rekwizytach. Wybierz gotową misję albo utwórz własną operację." : "Gry terenowe na rekwizytach. Misję wczytuje dowódca.", 16.0, "Mut").M(4.0, 0.0, 0.0, 14.0));
		UniformGrid siatka = new UniformGrid();
		siatka.SizeChanged += delegate
		{
			siatka.Columns = Math.Clamp((int)(siatka.ActualWidth / 380.0), 1, 3);
		};
		siatka.Columns = 3;
		Scenariusz[] misje = Biblioteka.Misje;
		foreach (Scenariusz m in misje)
		{
			siatka.Children.Add(Karta(m));
		}
		stackPanel.Children.Add(siatka);
		if (Widok.D.Dowodzi)
		{
			(Scenariusz, ScenW)[] wlasne = Wlasne;
			stackPanel.Children.Add(U.Siatka("*,auto", null, U.Pion(U.N("WŁASNE SCENARIUSZE", 26.0), U.T("Napisz scenariusz dla swojego sztabu: sytuację, strony, rozkaz, zadania na punkty i wydarzenia.", 16.0, "Mut").M(0.0, 2.0)), U.P("Napisz scenariusz", "plus", () =>
			{
				Edytuj(new ScenD(), null);
			}, Rodzaj.Glowny).Srodek()).M(4.0, 14.0, 4.0, 12.0));
			if (wlasne.Length != 0)
			{
				UniformGrid sw = new UniformGrid
				{
					Columns = 3
				};
				sw.SizeChanged += delegate
				{
					sw.Columns = Math.Clamp((int)(sw.ActualWidth / 380.0), 1, 3);
				};
				(Scenariusz, ScenW)[] array = wlasne;
				for (int num2 = 0; num2 < array.Length; num2++)
				{
					Scenariusz item = array[num2].Item1;
					sw.Children.Add(Karta(item));
				}
				stackPanel.Children.Add(sw);
			}
		}
		if (Widok.D.Dowodzi)
		{
			stackPanel.Children.Add(U.Panel("Własna operacja", "edycja", U.Siatka("*,auto", null, U.T("Kryptonim, współrzędne, rozstawienie i rozkaz ustalasz od zera. W kreatorze możesz dodać własne zadania z punktami, limit czasu i wydarzenia.").M(0.0, 0.0, 16.0), U.P("Utwórz własną operację", "plus", () =>
			{
				Widok.S.Idz("operacja");
			}, Rodzaj.Glowny)), null, przewijaj: false, 16.0).M(4.0, 12.0, 4.0));
		}
		c.Content = U.Przewin(stackPanel);
	}

	private UIElement Karta(Scenariusz m)
	{
		Grid grid = new Grid
		{
			Height = 118.0,
			ClipToBounds = true
		};
		grid.SetResourceReference(Panel.BackgroundProperty, "Kamuflaz");
		grid.Children.Add(new Ikona(m.Ikona, 74.0)
		{
			Grubosc = 1.5
		}.Kol("NaAktywnym").Poz(HorizontalAlignment.Center, VerticalAlignment.Center));
		grid.Children.Add(U.Plakietka($"{m.Limit} min", "Bursztyn", pelna: true).Poz(HorizontalAlignment.Right, VerticalAlignment.Top).M(0.0, 8.0, 8.0));
		grid.Children.Add(new PasOstrzegawczy().Poz(HorizontalAlignment.Stretch, VerticalAlignment.Bottom));
		Grid grid2 = U.Siatka("*", "auto,auto,*,auto,auto", U.N(m.Tytul.ToUpper(), 20.0), U.T(m.Podtytul, 16.0, "Bursztyn", gruby: true), U.T(m.Fabula, 15.0).M(0.0, 8.0, 0.0, 8.0), U.T($"{m.Ludzie}, trudność {m.Trudnosc}, {Zadan(m.Zadania.Length)}, {m.Zadania.Sum(((string t, int p) z) => z.p)} pkt", 14.0, "Mut").M(0.0, 0.0, 0.0, 12.0), U.P("Zobacz misję", "prawo", () =>
		{
			wyb = m;
			slad = null;
			Odswiez();
		}, Rodzaj.Glowny));
		((FrameworkElement)grid2.Children[2]).VerticalAlignment = VerticalAlignment.Top;
		grid2.Margin = new Thickness(16.0, 12.0, 16.0, 16.0);
		Grid grid3 = new Grid
		{
			Margin = new Thickness(4.0, 0.0, 4.0, 8.0)
		};
		grid3.Children.Add(new PlytaTlo
		{
			Nag = false
		});
		grid3.Children.Add(U.Siatka("*", "auto,*", grid.M(1.0, 1.0, 1.0), grid2));
		return grid3;
	}

	public static StackPanel Rozkaz5(Dictionary<string, string> r)
	{
		StackPanel stackPanel = new StackPanel();
		string text = "";
		(string, string, string)[] akapity = Akapity;
		for (int i = 0; i < akapity.Length; i++)
		{
			var (key, t, text2) = akapity[i];
			if (r.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
			{
				if (text2 != text)
				{
					text = text2;
					stackPanel.Children.Add(U.N(text2 + ". " + Punkt5[int.Parse(text2)], 17.0, "Bursztyn").M(0.0, 12.0, 0.0, 4.0));
				}
				stackPanel.Children.Add(U.T(t, 14.0, "Mut", gruby: true));
				stackPanel.Children.Add(U.T(value).M(0.0, 0.0, 0.0, 8.0));
			}
		}
		if (stackPanel.Children.Count == 0)
		{
			stackPanel.Children.Add(U.T("Rozkaz operacyjny nie jest jeszcze napisany.", 15.0, "Mut"));
		}
		return stackPanel;
	}

	private void Opis(Scenariusz m)
	{
		StackPanel stackPanel = U.Pion(U.T(m.Fabula, 17.0).M(0.0, 0.0, 0.0, 12.0), U.Wiersz("Limit czasu", m.Limit + " min"), U.Wiersz("Uczestnicy", m.Ludzie), U.Wiersz("Rejon", "promień " + Geo.M(m.Promien)), U.N("PRZYGOTOWANIE", 17.0, "Bursztyn").M(0.0, 14.0, 0.0, 4.0), U.T(m.Przygotowanie), U.N("ZASADY BEZPIECZEŃSTWA", 17.0, "Bursztyn").M(0.0, 14.0, 0.0, 4.0));
		string[] array = "Hasło STOP ĆWICZENIE natychmiast przerywa grę dla wszystkich. • Gra odbywa się pieszo, w dzień, na terenie za zgodą właściciela, z dala od dróg, torów i wody. • Niepełnoletni biorą udział za zgodą opiekunów i zawsze w parach z łącznością. • Tylko oznaczone rekwizyty: bez broni i jej replik, petard, niszczenia rzeczy, unieruchamiania pojazdów i wchodzenia na cudzy teren. • „Złapanie” to dotknięcie ramienia, bez szarpania. Złapany odlicza 5 minut w punkcie zbiórki. • Kierownik ma apteczkę, listę uczestników i telefon do służb. Przy większej grupie warto uprzedzić dyżurnego policji. • Prawdziwy wypadek zgłasza się słowami TO NIE ĆWICZENIE i numerem 112.".Split(" • ");
		foreach (string t in array)
		{
			stackPanel.Children.Add(U.Siatka("auto,*", null, new Ikona("ok", 16.0).Kol("Zielony").M(0.0, 3.0, 9.0).Poz(HorizontalAlignment.Left, VerticalAlignment.Top), U.T(t, 15.0)).M(0.0, 2.0, 0.0, 3.0));
		}
		StackPanel stackPanel2 = U.Pion(U.N("ZADANIA", 17.0, "Bursztyn"));
		int num = 1;
		(string, int)[] zadania = m.Zadania;
		for (int j = 0; j < zadania.Length; j++)
		{
			var (t2, num2) = zadania[j];
			stackPanel2.Children.Add(U.Siatka("auto,*,auto", null, U.Mono((num++).ToString("D2"), 15.0, "Aktywny").M(0.0, 0.0, 11.0), U.T(t2), U.T(num2 + " pkt", 15.0, "Bursztyn", gruby: true, zawin: false).M(10.0)).M(0.0, 5.0, 0.0, 5.0));
		}
		stackPanel2.Children.Add(U.Kreska(8.0));
		foreach (UIElement item in Rozkaz5(m.Rozkaz).Children.Cast<UIElement>().ToList())
		{
			((StackPanel)LogicalTreeHelper.GetParent(item)).Children.Remove(item);
			stackPanel2.Children.Add(item);
		}
		if (Widok.D.Dowodzi)
		{
			stackPanel2.Children.Add(U.Kreska(8.0));
			stackPanel2.Children.Add(U.N("WYDARZENIA W TRAKCIE", 17.0, "Bursztyn"));
			stackPanel2.Children.Add(U.T("Widzi je tylko dowództwo. Pojawiają się same o podanej minucie.", 14.0, "Mut"));
			(int, string, bool)[] wydarzenia = m.Wydarzenia;
			for (int k = 0; k < wydarzenia.Length; k++)
			{
				var (num3, t3, flag) = wydarzenia[k];
				stackPanel2.Children.Add(U.Siatka("52,*,auto", null, U.Mono(num3 + "′", 15.0, "Aktywny"), U.T(t3, 15.0), flag ? U.Plakietka("fałszywe", "Czerwony").M(8.0) : null).M(0.0, 4.0, 0.0, 4.0));
			}
		}
		Grid e = U.Siatka("auto,auto,*,auto", null, U.P("Wszystkie misje", "lewo", () =>
		{
			wyb = null;
			slad = null;
			Odswiez();
		}), new Ikona(m.Ikona, 34.0).Kol("Bursztyn").M(18.0, 0.0, 12.0), U.Pion(U.N(m.Tytul.ToUpper(), 26.0), U.T(m.Podtytul, 15.0, "Mut")), Widok.D.Dowodzi ? Przyciski(m) : null);
		c.Content = U.Siatka("*", "auto,*", e.M(4.0, 2.0, 4.0, 10.0), U.Siatka("*,8,1.25*", null, U.Panel("Opis i zasady", "lista", stackPanel, null, przewijaj: true, 16.0), null, U.Panel("Zadania i rozkaz operacyjny", "rozkazy", stackPanel2, null, przewijaj: true, 16.0)));
	}

	private static string Zadan(int n)
	{
		if (n == 1)
		{
			return "1 zadanie";
		}
		bool flag = (uint)(n % 10 - 2) <= 2u;
		if (flag)
		{
			flag = (uint)(n % 100 - 12) > 2u;
		}
		if (!flag)
		{
			return n + " zadań";
		}
		return n + " zadania";
	}

	private UIElement Przyciski(Scenariusz m)
	{
		object obj;
		if (!m.Id.StartsWith("w:"))
		{
			obj = null;
		}
		else
		{
			string id = m.Id;
			obj = id.Substring(2, id.Length - 2);
		}
		string id2 = (string)obj;
		return U.Poziom(U.P((id2 == null) ? "Skopiuj i zmień" : "Edytuj", "edycja", () =>
		{
			ScenD scenD = ScenD.Z(m);
			if (id2 == null)
			{
				scenD.tytul = (scenD.tytul + " (kopia)").Substring(0, Math.Min(60, scenD.tytul.Length + 8));
			}
			Edytuj(scenD, id2);
		}).M(0.0, 0.0, 8.0), (id2 == null) ? null : U.P("Usuń", "kosz", () =>
		{
			Okno.Ja.Zapytaj("Usunąć scenariusz?", "„" + m.Tytul + "” zniknie z listy całego sztabu.", "Usuń", async delegate
			{
				await Widok.Api("scenariusze/" + id2 + "/usun", new { });
				wyb = null;
				slad = null;
				Odswiez();
			}, grozne: true);
		}, Rodzaj.Grozny).M(0.0, 0.0, 8.0), U.P("Wczytaj misję", "start", () =>
		{
			Wczytaj(m);
		}, Rodzaj.Glowny));
	}

	private void Wczytaj(Scenariusz m)
	{
		if (Widok.D.operacja != null)
		{
			Okno.Ja.Komunikat("Najpierw zakończ operację „" + Widok.D.operacja.kryptonim + "”.", blad: true);
			return;
		}
		Wsp w = Wsp.Pole(null, null, "Środek rejonu ćwiczenia");
		TextBox mj = U.Tx("", "np. Las Rozwadowski", 80);
		Miejsca.Podpinaj(mj, (double a, double o) =>
		{
			w.Ustaw(a, o);
		});
		CheckBox zg = U.Ptak("Mam zgodę właściciela terenu, a uczestnicy znają zasady bezpieczeństwa.");
		Okno.Ja.Dialog("Wczytaj: " + m.Tytul, "start", U.Pion(U.T("Podaj miejsce ćwiczenia. Punkty i sektory ustawią się wokół niego, potem możesz je przesunąć.", 16.0, "Mut").M(0.0, 0.0, 0.0, 12.0), U.Pole("Miejscowość lub nazwa miejsca", mj), w, U.P("Wskaż na mapie", "punkt", () =>
		{
			Okno.Ja.ZamknijDialog();
			Widok.S.Idz("mapa");
			Widok.S.Mapa.M.Wskaz("Kliknij środek rejonu ćwiczenia", (double a, double o) =>
			{
				Widok.S.Idz("misje");
				Wczytaj(m);
				Ost?.Ustaw(a, o);
			});
		}).Poz(HorizontalAlignment.Left).M(0.0, 0.0, 0.0, 14.0), zg.M(0.0, 0.0, 0.0, 16.0), U.Zawin(U.Pa("Wczytaj misję", "start", async () =>
		{
			(double lat, double lon) q = w.Wartosc ?? throw new BladApi(400, "Podaj poprawne współrzędne.");
			if (zg.IsChecked != true)
			{
				throw new BladApi(400, "Potwierdź zgodę właściciela terenu i znajomość zasad.");
			}
			await Klient.Api("operacja", new
			{
				kryptonim = m.Kryptonim,
				rodzaj = "ćwiczenie",
				miejsce = mj.Text,
				lat = q.lat,
				lon = q.lon,
				promien = m.Promien,
				rozkaz = m.Rozkaz,
				misja = new
				{
					nazwa = m.Tytul,
					limit = m.Limit,
					zadania = m.Zadania.Select(((string t, int p) z) => new
					{
						tekst = z.t,
						pkt = z.p
					}).ToArray(),
					wydarzenia = m.Wydarzenia.Select(((int m, string t, bool f) z) => new
					{
						min = z.m,
						tekst = z.t,
						falszywe = z.f
					}).ToArray()
				}
			});
			double k = 9.043717329571148E-06;
			double kx = 1.0 / (111320.0 * Math.Cos(q.lat * Math.PI / 180.0));
			(string r, string n, int x, int y)[] punkty = m.Punkty;
			for (int num = 0; num < punkty.Length; num++)
			{
				(string, string, int, int) tuple = punkty[num];
				await Klient.Api("punkty", new
				{
					rodzaj = tuple.Item1,
					nazwa = tuple.Item2,
					lat = q.lat + (double)tuple.Item4 * k,
					lon = q.lon + (double)tuple.Item3 * kx
				});
			}
			(string n, string r, int[] k)[] obszary = m.Obszary;
			for (int num = 0; num < obszary.Length; num++)
			{
				(string n, string r, int[] k) o = obszary[num];
				await Klient.Api("obszary", new
				{
					nazwa = o.n,
					rodzaj = o.r,
					jednostka = "",
					ksztalt = (from i in Enumerable.Range(0, o.k.Length / 2)
						select new
						{
							lat = q.lat + (double)o.k[2 * i + 1] * k,
							lon = q.lon + (double)o.k[2 * i] * kx
						}).ToArray()
				});
			}
			Okno.Ja.ZamknijDialog();
			wyb = null;
			slad = null;
			await Widok.S.Pobierz();
			Widok.S.W<OperacjaW>("operacja").Krok(2);
			Okno.Ja.Komunikat("Misja wczytana. Rozstaw formacje i rozpocznij.");
		}, Rodzaj.Glowny), U.P("Anuluj", null, Okno.Ja.ZamknijDialog))), 560.0);
		Ost = w;
	}

	public static StackPanel Przebieg(Operacja o, bool szeroko = false)
	{
		MisjaD misja = o.Misja;
		Dane d = Sztab.D;
		StackPanel stackPanel = U.Pion(U.Siatka("auto,*,auto", null, new Ikona("trofeum", 24.0).Kol("Bursztyn").M(0.0, 0.0, 10.0), U.T((o.stan == "trwa") ? "Wynik ćwiczenia" : "Misja czeka na start", 16.0, "Tekst", gruby: true), U.N($"{misja.Pkt} / {misja.Max}", 20.0, "Bursztyn")).M(0.0, 0.0, 0.0, 8.0));
		foreach (ZadD zadanium in misja.zadania)
		{
			ZadD z = zadanium;
			string nazwa;
			if (z.stan == "wykonane")
			{
				nazwa = "ok";
			}
			else
			{
				nazwa = ((z.stan == "niewykonane") ? "x" : "kropki");
			}
			Ikona e = new Ikona(nazwa, 20.0);
			string k;
			if (z.stan == "wykonane")
			{
				k = "Zielony";
			}
			else
			{
				k = ((z.stan == "niewykonane") ? "Czerwony" : "Mut");
			}
			Ikona ikona = e.Kol(k).M(0.0, 0.0, 10.0);
			UIElement uIElement = null;
			if (d.Dowodzi && o.stan == "trwa")
			{
				uIElement = U.Poziom(B("ok", "Wykonane", "wykonane").M(8.0, 0.0, 4.0), B("x", "Niewykonane", "niewykonane"));
			}
			stackPanel.Children.Add(U.Siatka("auto,*,auto,auto", null, ikona, U.T(z.tekst, szeroko ? 16 : 15), U.T(z.pkt + " pkt", 14.0, "Mut", gruby: true, zawin: false).M(8.0), uIElement).M(0.0, 4.0, 0.0, 4.0));
			Przycisk B(string ik, string t, string st)
			{
				Przycisk przycisk = U.P("", ik, () =>
				{
					Widok.Rob(() => Widok.Api("operacja/zadanie", new
					{
						id = z.id,
						stan = ((z.stan == st) ? "otwarte" : st)
					}));
				}).Dymek(t);
				przycisk.Padding = new Thickness(4.0);
				przycisk.MinHeight = 30.0;
				przycisk.MinWidth = 32.0;
				przycisk.Aktywny = z.stan == st;
				return przycisk;
			}
		}
		List<WydD> list = misja.wydarzenia.Where((WydD x) => x.podano > 0).Reverse().ToList();
		if (list.Count > 0)
		{
			stackPanel.Children.Add(U.T("WYDARZENIA", 13.0, "Bursztyn", gruby: true).M(0.0, 10.0, 0.0, 2.0));
			foreach (WydD item in list.Take(szeroko ? 20 : 3))
			{
				stackPanel.Children.Add(U.Ramka(U.Siatka("auto,*,auto", null, U.T(Geo.Hm(item.podano), 14.0, "Mut", gruby: true, zawin: false).M(0.0, 0.0, 9.0), U.T(item.tekst, 15.0), (d.Dowodzi && item.falszywe) ? U.Plakietka("fałszywe", "Czerwony").M(8.0) : null), "Panel2", "Linia", 7.0, "Zolty").M(0.0, 3.0, 0.0, 3.0));
			}
		}
		return stackPanel;
	}
}
