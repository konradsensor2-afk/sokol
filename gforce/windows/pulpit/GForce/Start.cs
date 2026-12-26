using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace GForce;

public sealed class Start : Grid
{
	private sealed class Rama : FrameworkElement
	{
		public Rama()
		{
			IsHitTestVisible = false;
			Motyw.Sledz(this);
		}

		protected override void OnRender(DrawingContext d)
		{
			double actualWidth = ActualWidth;
			double actualHeight = ActualHeight;
			Pen pen = new Pen(Motyw.B("NaAktywnym", 0.75), 3.0);
			(double, int)[] array = new (double, int)[2]
			{
				(26.0, 1),
				(actualWidth - 26.0, -1)
			};
			for (int i = 0; i < array.Length; i++)
			{
				(double, int) tuple = array[i];
				double item = tuple.Item1;
				int item2 = tuple.Item2;
				(double, int)[] array2 = new (double, int)[2]
				{
					(26.0, 1),
					(actualHeight - 26.0, -1)
				};
				for (int j = 0; j < array2.Length; j++)
				{
					var (num, num2) = array2[j];
					d.DrawLine(pen, new Point(item, num), new Point(item + (double)(54 * item2), num));
					d.DrawLine(pen, new Point(item, num), new Point(item, num + (double)(54 * num2)));
				}
			}
		}
	}

	private readonly StackPanel karta = new StackPanel();

	private readonly Border tlo = new Border();

	private readonly ContentControl gora = new ContentControl();

	private StanUslugi st;

	private List<SztabD> sztaby = new List<SztabD>();

	private string ekran = "";

	private bool doSztabu;

	public Start(string powod)
	{
		ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.25, GridUnitType.Star)
		});
		ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star),
			MinWidth = 470.0
		});
		Grid l = new Grid
		{
			ClipToBounds = true
		};
		l.SetResourceReference(Panel.BackgroundProperty, "Kamuflaz");
		StackPanel child = U.Pion(new Sokol(430.0).Kol("NaAktywnym").Poz(HorizontalAlignment.Center), Srodek(U.N("SOKÓŁ", 118.0, "NaAktywnym")).M(0.0, 10.0, 0.0, -14.0), Srodek(U.N("G-FORCE", 70.0, "NaAktywnym")), new PasOstrzegawczy(9.0).M(40.0, 12.0, 40.0, 12.0), Srodek(U.T("SZTAB DOWODZENIA", 30.0, "NaAktywnym", gruby: true, zawin: false)));
		Viewbox element = new Viewbox
		{
			Child = child,
			StretchDirection = StretchDirection.DownOnly,
			Margin = new Thickness(50.0)
		};
		l.Children.Add(element);
		Rama element2 = new Rama();
		l.Children.Add(element2);
		Children.Add(l);
		tlo.SetResourceReference(Border.BackgroundProperty, "Tlo1");
		Grid.SetColumn(tlo, 1);
		Children.Add(tlo);
		karta.MaxWidth = 460.0;
		karta.Margin = new Thickness(34.0, 26.0, 34.0, 26.0);
		karta.VerticalAlignment = VerticalAlignment.Center;
		ScrollViewer element3 = U.Przewin(karta);
		Grid.SetColumn(element3, 1);
		Children.Add(element3);
		Border border = new Border
		{
			Width = 3.0,
			HorizontalAlignment = HorizontalAlignment.Left
		};
		border.SetResourceReference(Border.BackgroundProperty, "Aktywny");
		Grid.SetColumn(border, 1);
		Children.Add(border);
		Przycisk przycisk = U.P("", "noc", Okno.Ja.Noc, Rodzaj.Duch).Dymek("Tryb nocny (F9)");
		przycisk.Poz(HorizontalAlignment.Right, VerticalAlignment.Top).M(0.0, 12.0, 14.0);
		Grid.SetColumn(przycisk, 1);
		Children.Add(przycisk);
		SizeChanged += delegate
		{
			bool flag = ActualWidth < 1000.0;
			ColumnDefinitions[0].Width = new GridLength(flag ? 0.0 : 1.25, GridUnitType.Star);
			l.Wid(!flag);
		};
		if (powod != null)
		{
			Dispatcher.BeginInvoke((Action)(() =>
			{
				Okno.Ja.Komunikat(powod, blad: true);
			}));
		}
		Sprawdz();
	}

	private static T Srodek<T>(T e) where T : FrameworkElement
	{
		e.HorizontalAlignment = HorizontalAlignment.Center;
		return e;
	}

	private void Karta(string nazwa, string tytul, string opis, params UIElement[] e)
	{
		ekran = nazwa;
		karta.Children.Clear();
		karta.Children.Add(U.N(tytul, 30.0).M(0.0, 0.0, 40.0, 4.0));
		if (opis != null)
		{
			karta.Children.Add(U.T(opis, 16.0, "Mut").M(0.0, 0.0, 0.0, 18.0));
		}
		foreach (UIElement uIElement in e)
		{
			if (uIElement != null)
			{
				karta.Children.Add(uIElement);
			}
		}
		U.Pojaw(karta);
		Dispatcher.BeginInvoke((Func<bool?>)(() => Okno.Znajdz<Control>(karta).FirstOrDefault((Control c) =>
		{
			if (c is TextBox textBox)
			{
				if (!(textBox.Text == ""))
				{
					goto IL_0026;
				}
			}
			else if (!(c is PasswordBox))
			{
				goto IL_0026;
			}
			return true;
			IL_0026:
			return false;
		})?.Focus()), DispatcherPriority.Input);
	}

	private static PasswordBox H()
	{
		return new PasswordBox
		{
			MaxLength = 128
		};
	}

	private UIElement Wroc(Action k = null)
	{
		return U.P("Wróć", "lewo", k ?? new Action(Logowanie), Rodzaj.Duch).Poz(HorizontalAlignment.Left).M(-10.0, 8.0);
	}

	private static void Enter(Przycisk p, params Control[] c)
	{
		for (int i = 0; i < c.Length; i++)
		{
			c[i].KeyDown += (object _, KeyEventArgs e) =>
			{
				if (e.Key == Key.Return && !p.Czeka)
				{
					p.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
					e.Handled = true;
				}
			};
		}
	}

	private async Task Sprawdz()
	{
		if (!Klient.Polaczony)
		{
			Polacz();
			return;
		}
		Karta("stan", "Łączę z serwerem", Klient.MaLokalny ? "Sprawdzam usługę na tym komputerze…" : "Szukam serwera sztabu…");
		int i;
		if (Klient.Rola == "zapasowy")
		{
			i = 0;
			while (true)
			{
				try
				{
					SerwerD serwerD = await SerwerTu();
					if (!serwerD.polaczony)
					{
						ZapasKod();
						return;
					}
					if (serwerD.odcisk != null)
					{
						Klient.UstawLacze(serwerD.glowny, serwerD.odcisk);
					}
					if (serwerD.stan != "czynny" && !doSztabu)
					{
						ZapasStan(serwerD);
						return;
					}
				}
				catch (BladApi bladApi)
				{
					if (i >= 3)
					{
						Awaria(bladApi.Message);
						return;
					}
					await Task.Delay(900);
					i++;
					continue;
				}
				break;
			}
		}
		i = 0;
		while (true)
		{
			try
			{
				st = await Klient.Stan();
				if (!st.prowadzi)
				{
					throw new BladApi(0, "Prowadzi teraz drugi serwer, ale program nie może się z nim połączyć. Sprawdź, czy tamten komputer jest włączony.");
				}
				if (!st.baza)
				{
					throw new BladApi(0, "Serwer działa, ale baza danych nie jest gotowa.");
				}
				sztaby = (await Klient.Api("sztaby")).Deserialize<List<SztabD>>(Klient.J);
				if (st.skonfigurowany)
				{
					Logowanie();
				}
				else
				{
					Pierwszy();
				}
				break;
			}
			catch (BladApi bladApi2) when (i < 3 && bladApi2.Message.StartsWith("Brak połączenia"))
			{
				await Task.Delay(900);
			}
			catch (BladApi bladApi3)
			{
				Awaria(bladApi3.Message);
				break;
			}
			catch (Exception ex)
			{
				App.Zapisz(ex);
				Awaria("Nie udało się sprawdzić serwera: " + ex.Message);
				break;
			}
			i++;
		}
	}

	private void Awaria(string t)
	{
		Karta("awaria", "Serwer nie odpowiada", null, U.Ramka(U.Pion(U.T(t, 16.0, "Tekst", gruby: true), Klient.MaLokalny ? U.T("Dziennik: " + Path.Combine(Klient.KatDanych, "dziennik", "usluga.log"), 14.0, "Mut").M(0.0, 8.0) : null), "Panel2", "Linia", 14.0, "Czerwony").M(0.0, 0.0, 0.0, 16.0), U.Zawin(U.Pa("Ponów", "ponow", Sprawdz, Rodzaj.Glowny), Klient.MaLokalny ? U.Pa("Napraw", "klucz", async () =>
		{
			await Lacznosc.Napraw();
			await Sprawdz();
		}) : U.P("Szukaj sztabu", "szukaj", Polacz)), Klient.MaLokalny ? U.T("„Napraw” uruchamia ponownie usługę i wymaga zgody administratora Windows.", 14.0, "Mut").M(0.0, 6.0) : null);
	}

	private void Polacz()
	{
		Szukaj(null);
	}

	private async Task Szukaj(string adres)
	{
		Karta("szukam", "Szukam sztabu", "Sprawdzam Twoją sieć…");
		List<Klient.Znaleziony> list;
		try
		{
			list = await Klient.Szukaj(adres);
		}
		catch (BladApi bladApi)
		{
			Okno.Ja.Komunikat(bladApi.Message, blad: true);
			list = new List<Klient.Znaleziony>();
		}
		if (ekran != "szukam")
		{
			return;
		}
		StackPanel stackPanel = U.Pion();
		foreach (Klient.Znaleziony z in list)
		{
			stackPanel.Children.Add(Dlugi(z.Nazwa, "sztab", "Numer sztabu: " + z.Numer, () =>
			{
				Wejdz(() =>
				{
					Klient.UstawSztab(z);
				});
			}));
		}
		TextBox ad = U.Tx("", "np. 192.168.1.20", 100);
		StackPanel inne = U.Pion(U.Pole("Adres komputera z serwerem", U.Siatka("*,8,auto", null, ad, null, U.P("Sprawdź", "szukaj", () =>
		{
			if (ad.Text.Trim() != "")
			{
				Szukaj(ad.Text);
			}
		}))));
		inne.Wid(list.Count == 0);
		Karta("polacz", (list.Count > 0) ? "Wybierz sztab" : "Nie znalazłem sztabu", (list.Count > 0) ? "Numer musi być taki sam jak w programie administratora, w zakładce Telefony." : "Sprawdź, czy serwer jest włączony i czy ten komputer jest w tej samej sieci.", stackPanel, U.Zawin(U.P("Szukaj ponownie", "ponow", Polacz, (list.Count <= 0) ? Rodzaj.Glowny : Rodzaj.Zwykly), (list.Count > 0) ? U.P("Inny adres", "edycja", () =>
		{
			inne.Wid(w: true);
		}) : null, U.P("Mam kod", "klucz", ZKodu)).M(0.0, 8.0, 0.0, 14.0), inne);
	}

	private async Task Wejdz(Action ustaw)
	{
		try
		{
			ustaw();
			st = await Klient.Stan();
			if (!st.prowadzi)
			{
				throw new BladApi(0, "Serwer odpowiada, ale teraz nie prowadzi.");
			}
			Klient.Zapamietaj();
			sztaby = new List<SztabD>();
			Logowanie();
		}
		catch (BladApi bladApi)
		{
			Okno.Ja.Komunikat(bladApi.Message, blad: true);
		}
	}

	private void ZKodu()
	{
		TextBox k = Dlugie("SGF1.…");
		Karta("kodsieci", "Kod od administratora", "Ten sam kod, który skanują telefony.", U.Pole("Kod", k), U.Zawin(U.Pa("Połącz", "lacznosc", () => Wejdz(() =>
		{
			Klient.UstawKod(k.Text);
		}), Rodzaj.Glowny), ZPliku(k)), Wroc(Polacz));
	}

	private static async Task<SerwerD> SerwerTu()
	{
		return (await Klient.Lokalnie("serwer")).Deserialize<SerwerD>(Klient.J);
	}

	private static async Task<string> ZgodaWindows()
	{
		string zg = (await Klient.Lokalnie("sztab/przygotuj", new { })).GetProperty("zgoda").GetString();
		using Process pr = Podniesione.Uruchom("--potwierdz " + zg);
		if (pr != null)
		{
			await pr.WaitForExitAsync();
		}
		bool flag = pr == null;
		if (!flag)
		{
			flag = !(await Klient.Lokalnie("sztab/zgoda", new
			{
				zgoda = zg
			})).GetProperty("ok").GetBoolean();
		}
		if (flag)
		{
			throw new BladApi(403, "Potrzebna jest zgoda administratora Windows.");
		}
		return zg;
	}

	private void ZapasKod()
	{
		TextBox k = Dlugie("ZAPAS1.…");
		Przycisk przycisk = null;
		przycisk = U.Pa("Połącz z głównym", "serwer", async () =>
		{
			string zgoda = await ZgodaWindows();
			await Klient.Lokalnie("zapas/polacz", new
			{
				kod = k.Text,
				zgoda = zgoda
			});
			Okno.Ja.Komunikat("Serwer zapasowy działa.");
			await Sprawdz();
		}, Rodzaj.Glowny);
		przycisk.MinHeight = 46.0;
		Karta("zapaskod", "Serwer zapasowy", "Na komputerze z serwerem głównym otwórz Łączność i wybierz „Podłącz serwer zapasowy”. Wklej tu kod, działa godzinę.", U.Pole("Kod serwera zapasowego", k), U.Zawin(przycisk, ZPliku(k)));
	}

	private void ZapasStan(SerwerD z)
	{
		UIElement[] array = new UIElement[4];
		UIElement[] array2 = new UIElement[3];
		string opis = z.opis;
		array2[0] = U.T((opis != null && opis.Length > 0) ? opis : "Czekam na pierwszą kopię.", 17.0, "Tekst", gruby: true);
		array2[1] = U.Wiersz("Ostatnia kopia", (z.kopia > 0) ? Geo.Dhm(z.kopia) : "jeszcze nie było");
		array2[2] = U.Wiersz("Serwer główny", z.glowny?.FirstOrDefault()?.Replace("https://", "") ?? "?");
		array[0] = U.Ramka(U.Pion(array2), "Panel2", "Linia", 14.0, "Zielony").M(0.0, 0.0, 0.0, 16.0);
		array[1] = U.Zawin(U.Pa("Zaloguj się do sztabu", "prawo", async () =>
		{
			doSztabu = true;
			await Sprawdz();
		}, Rodzaj.Glowny), U.Pa("Odśwież", "ponow", Sprawdz));
		array[2] = U.P("Przejmij prowadzenie teraz", "alarm", () =>
		{
			Okno.Ja.Zapytaj("Przejąć prowadzenie?", "Zrób to tylko wtedy, gdy serwer główny nie działa albo zaraz zostanie wyłączony. Telefony i komputery przełączą się same.", "Przejmij", async delegate
			{
				await Klient.Lokalnie("zapas/przejmij", new
				{
					zgoda = await ZgodaWindows()
				});
				await Sprawdz();
			}, grozne: true);
		}, Rodzaj.Grozny).Poz(HorizontalAlignment.Left).M(0.0, 14.0);
		array[3] = U.P("Wklej nowy kod", "klucz", ZapasKod, Rodzaj.Duch).Poz(HorizontalAlignment.Left).M(-10.0, 8.0);
		Karta("zapas", "Serwer zapasowy czeka", "Kopiuje dane z głównego. Gdy główny zamilknie na 30 sekund, przejmie jego pracę.", array);
	}

	public void Logowanie()
	{
		TextBox l = U.Tx(Ustawienia.Czytaj("login") ?? "", "", 64);
		PasswordBox h = H();
		TextBox k2 = U.Tx("", "6 cyfr albo kod zapasowy", 16);
		StackPanel pk2 = U.Pole("Kod z aplikacji w telefonie", k2);
		pk2.Visibility = Visibility.Collapsed;
		ContentControl inf = new ContentControl();
		Przycisk przycisk = null;
		przycisk = U.Pa("Zaloguj", "prawo", async () =>
		{
			_ = 1;
			try
			{
				Klient.Token = (await Klient.Api("logowanie", new
				{
					login = l.Text,
					haslo = h.Password,
					kod2 = k2.Text.Trim(),
					urzadzenie = Klient.Urzadzenie,
					nazwaurzadzenia = Environment.MachineName,
					rodzaj = "windows"
				})).GetProperty("token").GetString();
				Ustawienia.Zapisz("login", l.Text.Trim());
				Okno ja = Okno.Ja;
				Okno okno = ja;
				okno.PokazSztab(await Klient.PobierzDane(0L));
			}
			catch (BladApi bladApi)
			{
				bool drugi = bladApi.Stan == "kod2";
				bool pierwszyRaz = drugi && pk2.Visibility != Visibility.Visible;
				k2.Text = "";
				if (drugi)
				{
					// hasło było dobre: zostaje, brakuje tylko kodu
					pk2.Visibility = Visibility.Visible;
					k2.Focus();
				}
				else
				{
					h.Clear();
					h.Focus();
				}
				string pasek = ((bladApi.Stan == "oczekuje" || pierwszyRaz) ? "Bursztyn" : "Czerwony");
				inf.Content = U.Ramka(U.Pion(U.T(bladApi.Message, 16.0, "Tekst", gruby: true), null), "Panel2", "Linia", 13.0, pasek).M(0.0, 0.0, 0.0, 14.0);
			}
		}, Rodzaj.Glowny);
		przycisk.MinHeight = 46.0;
		Enter(przycisk, l, h, k2);
		Karta("logowanie", "Logowanie", "Wejdź do swojego sztabu.", inf, U.Pole("Login", l), U.Pole("Hasło", h), pk2, przycisk, U.Kreska(20.0), U.Pion(Dlugi("Załóż konto", "osoba", "Zatwierdzi je sztab", Wniosek), Dlugi("Nie pamiętam hasła", "klucz", "Jak ustawić nowe", Zapomniane), Dlugi("Film i instrukcja", "start", "Zdjęcia, film, certyfikat", () => Materialy.Otworz(Materialy.Pakiet, "index.html")), (Klient.Rola == "sztabowiec") ? Dlugi("Zmień serwer", "serwer", "Teraz: " + Klient.Gdzie, Polacz) : null), U.T("Sokół G-Force V12, wersja " + st.wersja, 13.0, "Mut").M(0.0, 14.0));
	}

	private static Przycisk Dlugi(string t, string i, string o, Action k)
	{
		Przycisk przycisk = U.P(t, null, k);
		przycisk.Content = U.Siatka("auto,*,auto", null, new Ikona(i, 26.0).Kol("Aktywny").M(2.0, 0.0, 14.0), U.Pion(U.T(t, 17.0, "Tekst", gruby: true), U.T(o, 14.0, "Mut")), new Ikona("prawo", 18.0));
		przycisk.HorizontalContentAlignment = HorizontalAlignment.Stretch;
		przycisk.Margin = new Thickness(0.0, 0.0, 0.0, 9.0);
		przycisk.MinHeight = 58.0;
		return przycisk;
	}

	private void Wniosek()
	{
		bool zd = Klient.Zdalnie;
		TextBox im = U.Tx("", "", 40);
		TextBox nz = U.Tx();
		TextBox stp = U.Tx("", "np. druh (niekonieczne)", 40);
		TextBox lg = U.Tx("", "np. jan.kowalski", 32);
		TextBox sta = U.Tx("", "np. ratownik (niekonieczne)");
		TextBox org = U.Tx("", "np. PTG Sokół Stalowa Wola", 80);
		PasswordBox h1 = H();
		PasswordBox h2 = H();
		ComboBox sz = U.Lista(sztaby.Select((SztabD s) => (id: s.id, nazwa: s.nazwa)));
		Przycisk przycisk = null;
		przycisk = U.Pa("Załóż konto", "ok", async () =>
		{
			JsonElement jsonElement = await Klient.Api("wniosek", new
			{
				imie = im.Text,
				nazwisko = nz.Text,
				stopien = stp.Text,
				login = lg.Text,
				sztab = (zd ? "" : (sz.Wyb() ?? "")),
				zaproszenie = (zd ? Klient.Zdalny.Zaproszenie : null),
				stanowisko = sta.Text,
				organizacja = org.Text,
				haslo = h1.Password,
				haslo2 = h2.Password
			});
			Ustawienia.Zapisz("login", lg.Text.Trim());
			Karta("wyslano", "Konto założone", null, U.Ramka(U.Pion(U.T(jsonElement.GetProperty("komunikat").GetString(), 18.0, "Tekst", gruby: true), U.T("Po akceptacji zaloguj się swoim loginem i hasłem.", 15.0, "Mut").M(0.0, 8.0)), "Panel2", "Linia", 16.0, "Bursztyn"), U.P("Przejdź do logowania", "prawo", Logowanie, Rodzaj.Glowny).M(0.0, 16.0));
		}, Rodzaj.Glowny);
		przycisk.MinHeight = 46.0;
		Enter(przycisk, im, nz, stp, sta, org, lg, h1, h2);
		Karta("wniosek", "Załóż konto", "Zatwierdzi je administrator albo sztabowiec.", U.Siatka("*,12,*", null, U.Pole("Imię", im), null, U.Pole("Nazwisko", nz)), U.Siatka("*,12,*", null, U.Pole("Stopień", stp), null, U.Pole("Funkcja", sta)), U.Pole("Przynależność: organizacja, formacja (niekoniecznie)", org), (zd || sztaby.Count < 2) ? null : U.Pole("Sztab", sz), U.Pole("Login", lg), U.Siatka("*,12,*", null, U.Pole("Hasło", h1), null, U.Pole("Powtórz hasło", h2)), U.T("Hasło: co najmniej 8 znaków.", 14.0, "Mut").M(0.0, -6.0, 0.0, 12.0), przycisk, Wroc());
	}

	private void Zapomniane()
	{
		Karta("zapomniane", "Nie pamiętam hasła", null, U.T("Poproś administratora sztabu. W zakładce Zespół ustawi Ci nowe hasło.", 18.0).M(0.0, 0.0, 0.0, 18.0), Klient.Zdalnie ? null : U.Ramka(U.Pion(U.T("Jesteś administratorem?", 17.0, "Tekst", gruby: true), U.T("Odzyskasz dostęp na tym komputerze, po potwierdzeniu w Windows.", 15.0, "Mut").M(0.0, 4.0, 0.0, 12.0), U.Zawin(U.P("Wydaj kod", "klucz", () =>
		{
			Podniesione.Uruchom("--odzyskaj");
		}, Rodzaj.Glowny), U.P("Mam już kod", null, Kod))), "Panel2", "Linia", 14.0), Wroc());
	}

	private void Kod()
	{
		TextBox l = U.Tx(Ustawienia.Czytaj("login") ?? "", "", 64);
		TextBox k = U.Tx("", "XXXXX-XXXXX", 16);
		k.FontFamily = Czcionki.Stala;
		k.CharacterCasing = CharacterCasing.Upper;
		PasswordBox h1 = H();
		PasswordBox h2 = H();
		Przycisk przycisk = null;
		przycisk = U.Pa("Ustaw hasło", "ok", async () =>
		{
			await Klient.Api("aktywacja", new
			{
				login = l.Text,
				kod = k.Text,
				haslo = h1.Password,
				haslo2 = h2.Password
			});
			Ustawienia.Zapisz("login", l.Text.Trim());
			Logowanie();
			Okno.Ja.Komunikat("Hasło ustawione. Możesz się zalogować.");
		}, Rodzaj.Glowny);
		przycisk.MinHeight = 46.0;
		Enter(przycisk, l, k, h1, h2);
		Karta("kod", "Nowe hasło", "Kod działa raz, przez godzinę.", U.Pole("Login", l), U.Pole("Kod", k), U.Pole("Nowe hasło (co najmniej 8 znaków)", h1), U.Pole("Powtórz hasło", h2), przycisk, Wroc(Zapomniane));
	}

	private void Pierwszy()
	{
		(UIElement, Przycisk) tuple = FormularzAdmina(async () =>
		{
			st = await Klient.Stan();
			sztaby = (await Klient.Api("sztaby")).Deserialize<List<SztabD>>(Klient.J);
			Logowanie();
			Okno.Ja.Komunikat("Konto administratora gotowe. Zaloguj się.");
		});
		UIElement item = tuple.Item1;
		Przycisk item2 = tuple.Item2;
		item2.MinHeight = 46.0;
		Karta("pierwszy", "Konto administratora", "Pierwsze konto na tym serwerze. Administrator zatwierdza konta pozostałych osób.", item, item2.M(0.0, 6.0));
	}

	public static (UIElement, Przycisk) FormularzAdmina(Action po)
	{
		TextBox im = U.Tx("", "", 40);
		TextBox nz = U.Tx();
		TextBox s = U.Tx("", "niekonieczne", 40);
		TextBox sz = U.Tx("Sztab Sokół");
		TextBox l = U.Tx("", "np. adam.burdzy", 32);
		PasswordBox h1 = H();
		PasswordBox h2 = H();
		Przycisk przycisk = U.Pa("Załóż konto", "ok", async () =>
		{
			await Klient.Lokalnie("pierwszy", new
			{
				nazwa = sz.Text,
				imie = im.Text,
				nazwisko = nz.Text,
				stopien = s.Text,
				login = l.Text,
				haslo = h1.Password,
				haslo2 = h2.Password
			});
			Ustawienia.Zapisz("login", l.Text.Trim());
			po();
		}, Rodzaj.Glowny);
		Enter(przycisk, im, nz, s, sz, l, h1, h2);
		return (U.Pion(U.Siatka("*,16,*", null, U.Pole("Imię", im), null, U.Pole("Nazwisko", nz)), U.Siatka("*,16,*", null, U.Pole("Stopień", s), null, U.Pole("Nazwa sztabu", sz)), U.Pole("Login", l), U.Siatka("*,16,*", null, U.Pole("Hasło", h1), null, U.Pole("Powtórz hasło", h2)), U.T("Hasło: co najmniej 8 znaków.", 14.0, "Mut").M(0.0, -6.0)), przycisk);
	}

	public static StackPanel Udostepnij(string kod, string plik)
	{
		TextBox t = new TextBox
		{
			Text = kod,
			IsReadOnly = true,
			TextWrapping = TextWrapping.Wrap,
			FontFamily = Czcionki.Stala,
			FontSize = 13.0,
			MaxHeight = 170.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			VerticalContentAlignment = VerticalAlignment.Top
		};
		return U.Pion(t.M(0.0, 0.0, 0.0, 10.0), U.Zawin(U.P("Kopiuj", "kopiuj", () =>
		{
			try
			{
				Clipboard.SetText(kod);
				Okno.Ja.Komunikat("Skopiowano.");
			}
			catch (COMException)
			{
				t.SelectAll();
				t.Focus();
				Okno.Ja.Komunikat("Schowek jest zajęty. Naciśnij Ctrl+C.", blad: true);
			}
		}), U.P("Zapisz do pliku", "plik", () =>
		{
			SaveFileDialog saveFileDialog = new SaveFileDialog
			{
				FileName = plik,
				Filter = "Plik tekstowy|*.txt"
			};
			if (saveFileDialog.ShowDialog() == true)
			{
				File.WriteAllText(saveFileDialog.FileName, kod);
				Okno.Ja.Komunikat("Zapisano plik.");
			}
		})));
	}

	public static Przycisk ZPliku(TextBox t)
	{
		return U.P("Wczytaj z pliku", "plik", () =>
		{
			OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Filter = "Plik tekstowy|*.txt|Wszystkie|*.*"
			};
			if (openFileDialog.ShowDialog() == true && new FileInfo(openFileDialog.FileName).Length < 20000)
			{
				t.Text = File.ReadAllText(openFileDialog.FileName);
			}
		});
	}

	private static TextBox Dlugie(string ph)
	{
		TextBox textBox = U.Tx("", ph, 20000, wiele: true);
		textBox.FontFamily = Czcionki.Stala;
		textBox.FontSize = 13.0;
		textBox.MaxHeight = 150.0;
		return textBox;
	}
}
