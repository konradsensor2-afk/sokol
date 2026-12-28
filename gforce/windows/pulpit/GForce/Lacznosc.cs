using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace GForce;

public sealed class Lacznosc : Widok
{
	private readonly StackPanel st = new StackPanel();

	private readonly StackPanel ur = new StackPanel();

	private readonly StackPanel pl = new StackPanel();

	private StanUslugi stan;

	private string blad;

	private readonly StackPanel zp = new StackPanel();

	private ZapisyD zap;

	private DispatcherTimer zeg;

	public Lacznosc()
	{
		Margin = new Thickness(8.0);
		Children.Add(U.Siatka("1*,8,1.35*", "auto,*", U.Panel("Serwer", "serwer", st, null, przewijaj: false, 16.0), null, null, null));
		Grid g = (Grid)Children[0];
		U.Panel("Plan łączności", "lacznosc", pl, null, przewijaj: true, 16.0).M(0.0, 8.0).W(g, 1);
		U.Siatka("*", "*,8,*", U.Panel("Zapisy serwera", "baza", zp, null, przewijaj: true, 16.0), null, U.Panel("Urządzenia i stanowiska", "telefon", ur, null, przewijaj: true, 16.0)).W(g, 0, 2, 2);
	}

	public override void Pokazano()
	{
		Sprawdz();
	}

	private void Proby()
	{
		if (stan?.proby == null)
		{
			return;
		}
		st.Children.Add(U.Kreska(8.0));
		st.Children.Add(U.T("Urządzenia, które szukały sztabu", 16.0, "Tekst", gruby: true).M(0.0, 0.0, 0.0, 6.0));
		if (stan.proby.Count == 0)
		{
			st.Children.Add(U.T("Żadne urządzenie z sieci jeszcze tu nie dotarło. Jeśli telefon już próbował, jest w innej sieci albo blokuje go antywirus lub router.", 15.0, "Bursztyn"));
			return;
		}
		foreach (ProbaD item in stan.proby)
		{
			UIElementCollection children = st.Children;
			string text = item.ip + ", " + Geo.Hm(item.czas);
			UIElementCollection uIElementCollection = children;
			string l = text;
			uIElementCollection.Add(U.Wiersz(l, item.etap switch
			{
				3 => "połączone", 
				2 => "połączone, bez odpowiedzi", 
				1 => "przerwane szyfrowanie", 
				_ => "znalazło sztab, jeszcze bez połączenia", 
			}, (item.etap == 3) ? "Zielony" : "Bursztyn"));
		}
	}

	private async Task Sprawdz()
	{
		if (zeg == null)
		{
			zeg = new DispatcherTimer
			{
				Interval = TimeSpan.FromSeconds(6L)
			};
			zeg.Tick += async delegate
			{
				if (IsVisible)
				{
					await Sprawdz();
				}
			};
			zeg.Start();
		}
		try
		{
			stan = await Klient.Stan();
			blad = null;
		}
		catch (BladApi bladApi)
		{
			stan = null;
			blad = bladApi.Message;
		}
		if (Widok.D.tuserwer)
		{
			try
			{
				zap = (await Klient.Api("zapisy")).Deserialize<ZapisyD>(Klient.J);
			}
			catch (BladApi)
			{
			}
		}
		Odswiez();
	}

	private void Zap()
	{
		zp.Children.Clear();
		if (!Widok.D.tuserwer)
		{
			zp.Children.Add(U.T("Zapisy obsługujesz na komputerze z serwerem.", 16.0, "Mut"));
			return;
		}
		if (stan != null)
		{
			zp.Children.Add(U.Wiersz("Serwer działa od", Geo.Dhm(stan.od)));
			UIElementCollection children = zp.Children;
			long? zapis = stan.zapis;
			object obj = ((!zapis.HasValue) ? "jeszcze nie było" : Geo.Dhm(zapis.GetValueOrDefault()));
			children.Add(U.Wiersz("Ostatni zapis", (string)obj));
		}
		zp.Children.Add(U.T("Każda zmiana trafia do bazy od razu. Co godzinę oraz przy starcie i końcu operacji powstaje dodatkowy zapis. Po włączeniu komputera serwer wczytuje się sam.", 15.0, "Mut").M(0.0, 4.0, 0.0, 10.0));
		if (zap == null)
		{
			return;
		}
		if (zap.poStarcie != null)
		{
			zp.Children.Add(U.Ramka(U.T(zap.poStarcie, 15.0, "Tekst", gruby: true), "Panel2", "Linia", 10.0, "Bursztyn").M(0.0, 0.0, 0.0, 10.0));
		}
		if (Widok.D.Admin)
		{
			zp.Children.Add(U.Pa("Zapisz stan serwera", "ok", async () =>
			{
				await Klient.Api("zapisy", new { });
				await Sprawdz();
				Okno.Ja.Komunikat("Stan serwera zapisany.");
			}, Rodzaj.Glowny).Poz(HorizontalAlignment.Left));
			zp.Children.Add(U.Zawin(zap.wolno ? U.P("Zaszyfrowana kopia", "klodka", Szyfrowana) : null, U.Pa("Raport diagnostyczny", "dziennik", Diagnostyka)).M(0.0, 8.0));
		}
		if (zap.wolno)
		{
			CheckBox c = U.Ptak("Nie usypiaj komputera, gdy serwer działa (praca całą dobę)", zap.czuwanie);
			c.Click += async delegate
			{
				await Widok.Rob(() => Klient.Api("zapisy/czuwanie", new
				{
					wlacz = (c.IsChecked == true)
				}));
				await Sprawdz();
			};
			zp.Children.Add(c.M(0.0, 12.0, 0.0, 8.0));
		}
		foreach (ZapD x in zap.lista)
		{
			zp.Children.Add(U.Ramka(U.Siatka("*,auto,auto", null, U.Pion(U.T(Geo.Dhm(x.czas), 16.0, "Tekst", gruby: true), U.T($"{x.rodzaj}, {(double)x.rozmiar / 1024.0:F0} KB", 14.0, "Mut")), U.Plakietka(x.rodzaj.ToUpper(), (x.rodzaj == "ręczny") ? "Bursztyn" : "Aktywny").M(8.0, 0.0, 10.0).Srodek(), zap.wolno ? U.P("Wczytaj", "ponow", () =>
			{
				Wczytaj(x);
			}) : null), "Panel2", "Linia", 8.0).M(0.0, 0.0, 0.0, 6.0));
		}
		if (zap.katalog != null)
		{
			zp.Children.Add(U.T("Folder: " + zap.katalog, 14.0, "Mut").M(0.0, 6.0));
		}
	}

	private void Szyfrowana()
	{
		PasswordBox a = new PasswordBox
		{
			MaxLength = 128
		};
		PasswordBox b = new PasswordBox
		{
			MaxLength = 128
		};
		Okno.Ja.Dialog("Zaszyfrowana kopia", "klodka", U.Pion(U.T("Do wyniesienia na pendrive. Bez hasła nikt jej nie otworzy, my też nie, więc zapisz je w bezpiecznym miejscu. Kopia zawiera bazę: konta, operacje i ślady. Zdjęć i nagrań w niej nie ma.").M(0.0, 0.0, 0.0, 12.0), U.Pole("Hasło kopii (co najmniej 8 znaków)", a), U.Pole("Powtórz hasło", b), U.Zawin(U.Pa("Zrób kopię", "ok", async () =>
		{
			JsonElement w = await Klient.Api("zapisy/eksport", new
			{
				haslokopii = a.Password,
				haslokopii2 = b.Password
			});
			Okno.Ja.ZamknijDialog();
			Okno.Ja.Komunikat("Gotowe: " + Path.Combine(w.GetProperty("katalog").GetString(), w.GetProperty("nazwa").GetString()));
			await Sprawdz();
		}, Rodzaj.Glowny), U.P("Anuluj", null, Okno.Ja.ZamknijDialog))));
	}

	/// <summary>Raport najpierw widać w całości, dopiero potem można go skopiować albo zapisać.</summary>
	private static async Task Diagnostyka()
	{
		JsonElement w = await Klient.Api("diagnostyka");
		Okno.Ja.Dialog("Raport diagnostyczny", "dziennik", U.Pion(U.T("Możesz go wysłać osobie, która naprawia program. Nie ma w nim nazwisk, loginów, adresów, treści ani pozycji. Program sam nic nie wysyła.", 15.0, "Mut").M(0.0, 0.0, 0.0, 12.0), Start.Udostepnij(w.GetProperty("tekst").GetString(), w.GetProperty("nazwa").GetString())), 700.0);
	}

	private void Wczytaj(ZapD x)
	{
		bool szyfr = x.rodzaj == "zaszyfrowany";
		PasswordBox hk = new PasswordBox
		{
			MaxLength = 128
		};
		PasswordBox h = new PasswordBox
		{
			MaxLength = 128
		};
		Okno.Ja.Dialog("Wczytać zapis serwera?", "alarm", U.Pion(U.T("Konta, formacje i operacje wrócą do stanu z " + Geo.Dhm(x.czas) + ". Wrócą też ówczesne hasła, a wszyscy zostaną wylogowani. Zawieszone konta i odłączone urządzenia zostaną zablokowane. Obecny stan zapisze się przed zmianą.").M(0.0, 0.0, 0.0, 14.0), U.Pole("Twoje hasło", h), szyfr ? U.Pole("Hasło kopii", hk) : null, U.Zawin(U.Pa("Wczytaj zapis", "alarm", async () =>
		{
			await Klient.Api("zapisy/wczytaj", new
			{
				nazwa = x.nazwa,
				haslo = h.Password,
				haslokopii = szyfr ? hk.Password : null
			});
			Okno.Ja.PokazStart("Zapis serwera wczytany. Zaloguj się ponownie.");
		}, Rodzaj.Grozny), U.P("Anuluj", null, Okno.Ja.ZamknijDialog))));
	}

	private static bool Usluga()
	{
		try
		{
			return Process.GetProcessesByName("SokolGForce.Usluga").Length != 0;
		}
		catch (InvalidOperationException)
		{
			return false;
		}
	}

	private void Siec()
	{
		SerwerD s = Widok.D.serwer;
		if (s == null)
		{
			return;
		}
		st.Children.Add(U.Kreska(8.0));
		if (!s.siec)
		{
			st.Children.Add(U.T("Połączenia z sieci nie działają. " + (s.blad ?? "Uruchom ponownie instalator."), 15.0, "Bursztyn", gruby: true));
			return;
		}
		if (s.blad != null)
		{
			st.Children.Add(U.Ramka(U.T(s.blad, 15.0, "Tekst", gruby: true), "Panel2", "Linia", 12.0, "Czerwony").M(0.0, 8.0));
		}
		st.Children.Add(U.Wiersz("Adresy serwera", string.Join(", ", (s.adresy ?? Widok.D.serwery ?? new List<string>()).Select((string a) => a.Replace("https://", "")))));
		UIElementCollection children = st.Children;
		string v;
		if (s.rola == "zapasowy")
		{
			v = "teraz prowadzi";
		}
		else if (s.zapas)
		{
			v = ((Sztab.Czas - s.zapasBylo < 90000) ? "gotowy, kopiuje dane" : ("ostatnio " + Geo.Dhm(s.zapasBylo)));
		}
		else
		{
			v = "nie podłączono";
		}
		children.Add(U.Wiersz("Serwer zapasowy", v, s.zapas ? "Zielony" : "Bursztyn"));
		if (!Widok.D.Admin || !Widok.D.tuserwer)
		{
			return;
		}
		st.Children.Add(U.Zawin((Widok.D.ja.super == 1 && s.rola == "glowny") ? U.Pa(s.zapas ? "Podłącz inny zapasowy" : "Podłącz serwer zapasowy", "serwer", async () =>
		{
			JsonElement jsonElement = await Klient.Api("zapas/kod", new { });
			Okno.Ja.Dialog("Kod serwera zapasowego", "serwer", U.Pion(U.T("Na drugim komputerze zainstaluj program jako „Serwer zapasowy” i wklej ten kod. Działa godzinę. Traktuj go jak hasło: daje dostęp do wszystkich danych.").M(0.0, 0.0, 0.0, 12.0), Start.Udostepnij(jsonElement.GetProperty("kod").GetString(), "serwer-zapasowy.txt")), 600.0);
		}) : null, (Widok.D.ja.super == 1 && s.rola == "zapasowy") ? U.P("Oddaj prowadzenie głównemu", "ponow", () =>
		{
			Okno.Ja.Zapytaj("Oddać prowadzenie?", "Serwer główny musi być włączony. Dostanie wszystko, co zapisano w czasie awarii.", "Oddaj", async delegate
			{
				await Klient.Lokalnie("zapas/oddaj", new { });
				Okno.Ja.Komunikat("Prowadzi znowu serwer główny.");
			});
		}, Rodzaj.Glowny) : null, U.P("Dodatkowy adres", "edycja", () =>
		{
			TextBox t = U.Tx(string.Join(", ", s.wlasne ?? new List<string>()), "np. adres z VPN", 300);
			Okno.Ja.Dialog("Dodatkowe adresy serwera", "lacznosc", U.Pion(U.T("Potrzebne tylko wtedy, gdy telefony łączą się przez VPN lub własną nazwę. Oddziel adresy przecinkiem.", 15.0, "Mut").M(0.0, 0.0, 0.0, 12.0), U.Pole("Adresy", t), U.Zawin(U.Pa("Zapisz", "ok", async () =>
			{
				await Klient.Api("zapas/ustaw", new
				{
					adresy = t.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
				});
				Okno.Ja.ZamknijDialog();
				await Widok.S.Pobierz(pelne: true);
			}, Rodzaj.Glowny), U.P("Anuluj", null, Okno.Ja.ZamknijDialog))));
		}, Rodzaj.Duch)).M(0.0, 10.0));
	}

	public static async Task Napraw()
	{
		string text = Path.Combine(AppContext.BaseDirectory, "SokolGForce.Usluga.exe");
		if (!File.Exists(text))
		{
			Okno.Ja.Komunikat("Nie ma pliku usługi. Uruchom ponownie instalator SOKÓŁ G-Force.", blad: true);
			return;
		}
		using Process p = Podniesione.Uruchom($"--instalacja start --dane \"{Klient.KatDanych}\" --port {Klient.Port}", text);
		if (p == null)
		{
			Okno.Ja.Komunikat("Naprawa wymaga zgody administratora Windows.", blad: true);
			return;
		}
		await p.WaitForExitAsync();
		Okno.Ja.Komunikat((p.ExitCode == 0) ? "Usługa działa." : "Nie udało się uruchomić usługi. Uruchom ponownie instalator, dane zostaną.", p.ExitCode != 0);
	}

	public override void Odswiez()
	{
		st.Children.Clear();
		bool flag = stan != null || (Klient.MaLokalny && Usluga());
		bool flag2 = stan?.baza ?? false;
		bool flag3 = stan != null && Widok.S.Polaczony;
		st.Children.Add(L(flag, (Widok.D.serwer?.rola == "zapasowy") ? "Serwer zapasowy (prowadzi)" : "Serwer główny", flag ? "działa" : "nie odpowiada"));
		st.Children.Add(L(flag2, "Baza danych", flag2 ? "gotowa" : "niegotowa"));
		st.Children.Add(L(flag3, "Połączenie programu", flag3 ? "połączony" : "brak"));
		if (blad != null)
		{
			st.Children.Add(U.Ramka(U.T(blad, 15.0, "Tekst", gruby: true), "Panel2", "Linia", 12.0, "Czerwony").M(0.0, 8.0));
		}
		st.Children.Add(U.Zawin(U.Pa("Ponów", "ponow", Sprawdz, (blad != null) ? Rodzaj.Glowny : Rodzaj.Zwykly), (Widok.D.tuserwer || Klient.Rola == "glowny") ? U.Pa("Napraw", "klucz", async () =>
		{
			await Napraw();
			await Sprawdz();
		}) : null).M(0.0, 12.0));
		st.Children.Add(U.T($"Program łączy się przez: {Klient.Gdzie}. Wersja {stan?.wersja ?? "?"}.", 14.0, "Mut").M(0.0, 6.0));
		Siec();
		Proby();
		if (Widok.D.tuserwer)
		{
			st.Children.Add(U.T("Dziennik: " + Path.Combine(Klient.KatDanych, "dziennik", "usluga.log"), 14.0, "Mut"));
		}
		Zap();
		pl.Children.Clear();
		if (Widok.D.Dowodzi)
		{
			pl.Children.Add(U.Zawin(U.P("Radio bez internetu (MeshCore)", "lacznosc", RadioW.Pokaz), U.P("Krótkofalówki / CB — audio", "lacznosc", RadioAudioW.Pokaz), U.P("NFC — rejestr tagów", "telefon", NfcW.Pokaz), U.P("Starlink / Wi-Fi / anteny", "lacznosc", SprzetSieciW.Pokaz), U.P("Mapa na wyjazd", "mapa", StrazW.Wyjazd)).M(0.0, 0.0, 0.0, 12.0));
		}
		Dictionary<string, string> dictionary = Widok.D.operacja?.Rozkaz;
		(string, string)[] array = new (string, string)[5]
		{
			("pierwotna", "Podstawowa"),
			("zapasowa", "Zapasowa"),
			("awaryjna", "Awaryjna"),
			("ostateczna", "Ostateczna"),
			("sygnaly", "Hasła i sygnały")
		};
		for (int num = 0; num < array.Length; num++)
		{
			(string, string) tuple = array[num];
			string item = tuple.Item1;
			string item2 = tuple.Item2;
			UIElementCollection children = pl.Children;
			UIElement[] array2 = new UIElement[2]
			{
				U.T(item2, 14.0, "Mut", gruby: true),
				null
			};
			string text = ((dictionary != null) ? dictionary.GetValueOrDefault(item) : null);
			array2[1] = U.T((text != null && text.Length > 0) ? text : "nie ustalono");
			children.Add(U.Pion(array2).M(0.0, 0.0, 0.0, 9.0));
		}
		if (Widok.D.Dowodzi)
		{
			pl.Children.Add(U.P("Ustal w rozkazie operacyjnym", "edycja", () =>
			{
				Widok.S.Idz("operacja");
			}).Poz(HorizontalAlignment.Left).M(0.0, 4.0));
		}
		ur.Children.Clear();
		ur.Children.Add(U.T(Widok.D.Dowodzi ? "Zgubiony telefon lub komputer odłączysz tutaj od operacji. Działa natychmiast." : "Listę urządzeń widzi dowództwo.", 15.0, "Mut"));
		foreach (UrzD urzadzenium in Widok.D.urzadzenia)
		{
			ur.Children.Add(ZespolW.WierszUrz(urzadzenium, zNazwa: true));
		}
		if (Widok.D.Dowodzi)
		{
			ur.Children.Add(U.P("Dołącz telefon lub komputer", "qr", () =>
			{
				Widok.S.Idz("telefony");
			}).Poz(HorizontalAlignment.Left).M(0.0, 12.0));
		}
		static UIElement L(bool ok, string t, string o)
		{
			return U.Siatka("auto,*,auto", null, new Ikona(ok ? "ok" : "alarm", 24.0).Kol(ok ? "Zielony" : "Czerwony").M(0.0, 0.0, 12.0), U.T(t, 17.0, "Tekst", gruby: true), U.T(o, 15.0, ok ? "Mut" : "Czerwony", gruby: true, zawin: false)).M(0.0, 5.0, 0.0, 5.0);
		}
	}
}
