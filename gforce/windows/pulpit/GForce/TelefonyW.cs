using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace GForce;

public sealed class TelefonyW : Widok
{
	private readonly StackPanel l = new StackPanel();

	private readonly StackPanel p = new StackPanel();

	private readonly StackPanel z = new StackPanel();

	private string id;

	private Podglad pod;

	private string slad;

	private readonly CheckBox bezKodu = U.Ptak("Nowe osoby w tej sieci mogą zakładać konta same", v: true);

	private static string Slad => string.Join("|", Widok.D.telefony.Select((TelD t) => t.id + t.zgoda + t.odlaczono + t.kamera + t.woperacji + t.znak + t.konto + Online(t) + t.bateria + t.pozczas / 15000));

	private static string Apk => Path.Combine(AppContext.BaseDirectory, "SOKOL-G-FORCE.apk");

	public TelefonyW()
	{
		Margin = new Thickness(8.0);
		Children.Add(U.Siatka("1.05*,8,1.35*", null, U.Siatka("*", "auto,8,*", U.Panel("Dołącz telefon", "telefon", z, null, przewijaj: false, 16.0), null, U.Panel("Telefony", "zespol", l, null, przewijaj: true, 8.0)), null, U.Panel("Karta telefonu", "lista", p, null, przewijaj: true, 18.0)));
		bezKodu.Click += async delegate
		{
			await Widok.Rob(() => Widok.Api("zapas/ustaw", new
			{
				wnioski = (bezKodu.IsChecked == true)
			}));
		};
	}

	public static bool Online(TelD t)
	{
		if (!t.odlaczono.HasValue)
		{
			return Sztab.Czas - t.ostatnio < 100000;
		}
		return false;
	}

	public void Wybierz(string i)
	{
		id = i;
		slad = null;
		Odswiez();
	}

	public override void Odswiez()
	{
		string text = Slad + id + Widok.D.konta.Sum((Osoba k) => k.wersja) + Widok.D.zaproszenia.Sum((ZaprD zaprD) => zaprD.uzyto + 1) + Widok.D.serwer?.siec + Widok.D.serwer?.wnioski + Motyw.Nocny;
		if (text == slad)
		{
			return;
		}
		slad = text;
		z.Children.Clear();
		SerwerD serwer = Widok.D.serwer;
		if ((serwer != null && !serwer.siec) || Widok.D.odcisk == null)
		{
			z.Children.Add(U.T("Serwer nie przyjmuje połączeń z sieci. " + (Widok.D.serwer?.blad ?? "Uruchom instalator na komputerze z serwerem i wybierz „Serwer główny”."), 16.0, "Bursztyn"));
		}
		else
		{
			z.Children.Add(U.Ramka(U.Siatka("*,auto", null, U.Pion(U.T("Numer tego sztabu", 14.0, "Mut", gruby: true), U.Mono(Widok.D.serwer?.numer ?? "?", 30.0, "Bursztyn")), new Ikona("tarcza", 40.0).Kol("Mut").Srodek()), "Pole").M(0.0, 0.0, 0.0, 12.0));
			z.Children.Add(U.T("1. Zainstaluj na telefonie aplikację SOKÓŁ G-FORCE.\n2. W tej samej sieci telefon sam znajdzie sztab. Sprawdź, czy pokazuje ten sam numer.\n3. Osoba zakłada konto, a Ty zatwierdzasz je w zakładce Zespół.\n\nTelefon spoza tej sieci (VPN) połączysz kodem QR.").M(0.0, 0.0, 0.0, 12.0));
			z.Children.Add(U.Zawin(U.P("Pokaż kod QR", "qr", Zapros, Rodzaj.Glowny), File.Exists(Apk) ? U.P("Zapisz aplikację APK", "plik", ZapiszApk) : null));
		}
		if (Widok.D.Admin && Widok.D.tuserwer)
		{
			SerwerD serwer2 = Widok.D.serwer;
			if (serwer2 != null && serwer2.siec)
			{
				bezKodu.IsChecked = serwer2.wnioski;
				(bezKodu.Parent as Panel)?.Children.Remove(bezKodu);
				z.Children.Add(bezKodu.M(0.0, 8.0, 0.0, 4.0));
			}
		}
		foreach (ZaprD x in Widok.D.zaproszenia)
		{
			UIElementCollection children = z.Children;
			UIElement[] array = new UIElement[2];
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(19, 4);
			string nazwa = x.nazwa;
			defaultInterpolatedStringHandler.AppendFormatted((nazwa != null && nazwa.Length > 0) ? x.nazwa : "Zaproszenie");
			defaultInterpolatedStringHandler.AppendLiteral(": użyto ");
			defaultInterpolatedStringHandler.AppendFormatted(x.uzyto);
			defaultInterpolatedStringHandler.AppendFormatted((x.max > 0) ? (" z " + x.max) : "");
			defaultInterpolatedStringHandler.AppendLiteral(", ważne do ");
			defaultInterpolatedStringHandler.AppendFormatted(Geo.Dhm(x.wygasa));
			array[0] = U.T(defaultInterpolatedStringHandler.ToStringAndClear(), 14.0, "Mut");
			array[1] = U.P("Unieważnij", "x", () =>
			{
				Okno.Ja.Zapytaj("Unieważnić zaproszenie?", "Nowe telefony nie dołączą tym kodem. Te, które już dołączyły, działają dalej.", "Unieważnij", (string _) => Widok.Api("zaproszenia/" + x.id + "/usun", new { }), grozne: true);
			}, Rodzaj.Duch);
			children.Add(U.Siatka("*,auto", null, array).M(0.0, 6.0));
		}
		l.Children.Clear();
		if (Widok.D.telefony.Count == 0)
		{
			l.Children.Add(U.T("Żaden telefon jeszcze nie dołączył.", 16.0, "Mut").M(8.0));
		}
		using (List<TelD>.Enumerator enumerator2 = Widok.D.telefony.GetEnumerator())
		{
			UIElement[] array3;
			object obj;
			TelD t;
			UIElement[] array2;
			Przycisk przycisk;
			Przycisk przycisk2;
			for (; enumerator2.MoveNext(); array3[0] = U.T((string)obj, 15.0, (t.bateria < 20) ? "Czerwony" : "Mut", gruby: true, zawin: false).Poz(HorizontalAlignment.Right), array3[1] = ((t.kamera == "wlaczona") ? U.Plakietka("KAMERA", "Czerwony", pelna: true) : null), array2[2] = U.Pion(array3), przycisk.Content = U.Siatka("auto,*,auto", null, array2), przycisk2 = przycisk, przycisk2.Click += delegate
			{
				id = t.id;
				slad = null;
				Odswiez();
			}, l.Children.Add(przycisk2))
			{
				t = enumerator2.Current;
				Osoba osoba = Widok.D.O(t.konto);
				przycisk = new Przycisk(Rodzaj.Wiersz);
				przycisk.Aktywny = t.id == id;
				ref string pasek = ref przycisk.Pasek;
				string text2;
				if (t.odlaczono.HasValue)
				{
					text2 = "Czerwony";
				}
				else
				{
					text2 = (Online(t) ? "Zielony" : "Czarny");
				}
				pasek = text2;
				przycisk.HorizontalContentAlignment = HorizontalAlignment.Stretch;
				przycisk.Padding = new Thickness(12.0, 6.0, 10.0, 7.0);
				array2 = new UIElement[3]
				{
					new Ikona("telefon", 26.0).Kol(Online(t) ? "Aktywny" : "Mut"),
					U.Pion(U.T(t.znak + "  " + osoba?.Nazwa, 16.0, "Tekst", gruby: true, zawin: false), U.T(Opis(t, osoba), 14.0, "Mut", gruby: false, zawin: false)).Srodek().M(12.0),
					null
				};
				array3 = new UIElement[2];
				int? bateria = t.bateria;
				if (bateria.HasValue)
				{
					int valueOrDefault = bateria.GetValueOrDefault();
					if (valueOrDefault >= 0)
					{
						obj = valueOrDefault + "%";
						continue;
					}
				}
				obj = "";
			}
		}
		Karta();
	}

	private static string Opis(TelD t, Osoba k)
	{
		if (!t.odlaczono.HasValue)
		{
			if (t.zgoda != 0)
			{
				if (!(k?.stan == "oczekuje"))
				{
					return (Online(t) ? "połączony" : ("ostatnio " + Geo.Dhm(t.ostatnio))) + ((t.woperacji == 1) ? ", w operacji" : ", w lobby");
				}
				return "czeka na zgodę w zakładce Zespół";
			}
			return "nowy telefon, czeka na zgodę";
		}
		return "odłączony od operacji";
	}

	private void Karta()
	{
		TelD t = Widok.D.telefony.Find((TelD x) => x.id == id) ?? Widok.D.telefony.FirstOrDefault();
		p.Children.Clear();
		if (t == null)
		{
			pod = null;
			p.Children.Add(U.T("Tu pojawi się karta wybranego telefonu.", 16.0, "Mut"));
			return;
		}
		if (id != t.id)
		{
			id = t.id;
		}
		Osoba osoba = Widok.D.O(t.konto);
		if (pod?.Id != t.id)
		{
			pod = null;
		}
		UIElement[] array = new UIElement[1];
		string znak = t.znak;
		string text = osoba?.stanowisko;
		array[0] = SztabW.Podpis(osoba, znak + ", " + ((text != null && text.Length > 0) ? text : t.funkcja), 84.0).M(0.0, 0.0, 0.0, 14.0);
		A(array);
		if (osoba?.stan == "oczekuje")
		{
			A(new UIElement[1] { U.Ramka(U.Siatka("*,auto", null, U.T("To konto czeka na zgodę sztabu.", 16.0, "Tekst", gruby: true), U.P("Rozpatrz", "zespol", () =>
			{
				Widok.S.Idz("zespol");
			}, Rodzaj.Glowny)), "Panel2", "Linia", 12.0, "Bursztyn").M(0.0, 0.0, 0.0, 12.0) });
		}
		if (t.zgoda == 0)
		{
			A(new UIElement[1] { U.Ramka(U.Pion(U.T(osoba?.Nazwa + " loguje się na nowym telefonie: " + t.model + ".", 17.0, "Tekst", gruby: true), U.T("Po zgodzie stary telefon tej osoby straci dostęp. Upewnij się, że to naprawdę ona.", 15.0, "Mut").M(0.0, 4.0, 0.0, 12.0), (Widok.D.Admin || osoba?.rola == "uczestnik") ? ((UIElement)U.Zawin(U.Pa("Dopuść telefon", "ok", () => Widok.Rob(() => Widok.Api("telefony/" + t.id, new
			{
				tak = true
			}), "Telefon dopuszczony"), Rodzaj.Glowny), U.Pa("Odmów", "x", () => Widok.Rob(() => Widok.Api("telefony/" + t.id, new
			{
				tak = false
			}), "Telefon odrzucony"), Rodzaj.Grozny))) : ((UIElement)U.T("Decyduje administrator.", 15.0, "Mut"))), "Panel2", "Linia", 14.0, "Bursztyn") });
			return;
		}
		UIElement[] array2 = new UIElement[5];
		string model = t.model;
		array2[0] = U.Wiersz("Telefon", (model != null && model.Length > 0) ? t.model : "nie podano");
		array2[1] = U.Wiersz("Stan", Opis(t, osoba));
		array2[2] = U.Wiersz("Formacja", Widok.D.Je(osoba?.jednostka)?.nazwa ?? "bez formacji");
		int? bateria = t.bateria;
		object obj;
		if (bateria.HasValue)
		{
			int valueOrDefault = bateria.GetValueOrDefault();
			if (valueOrDefault >= 0)
			{
				obj = valueOrDefault + "%";
				goto IL_048f;
			}
		}
		obj = "brak danych";
		goto IL_048f;
		IL_048f:
		array2[3] = U.Wiersz("Bateria", (string)obj);
		double? lat = t.lat;
		object obj2;
		if (lat.HasValue)
		{
			double valueOrDefault2 = lat.GetValueOrDefault();
			obj2 = $"{Geo.Mgrs(valueOrDefault2, t.lon.Value)}, {Geo.Hm(t.pozczas.Value)}, ±{t.dokl:F0} m";
		}
		else
		{
			obj2 = "telefon podaje je tylko w operacji";
		}
		array2[4] = U.Wiersz("Położenie", (string)obj2);
		A(array2);
		UIElement[] array3 = new UIElement[1];
		UIElement[] array4 = new UIElement[4];
		lat = t.lat;
		object obj3;
		if (lat.HasValue)
		{
			double la = lat.GetValueOrDefault();
			obj3 = U.P("Pokaż na mapie", "mapa", () =>
			{
				Widok.S.Idz("mapa");
				Widok.S.Mapa.M.Idz(la, t.lon.Value, 16.0);
			});
		}
		else
		{
			obj3 = null;
		}
		array4[0] = (UIElement)obj3;
		array4[1] = U.P("Napisz", "czat", () =>
		{
			Widok.S.Rozmowa("k:" + t.konto);
		});
		array4[2] = U.P("Wydaj rozkaz", "rozkazy", () =>
		{
			RozkazMini.Otworz("k:" + t.konto);
		});
		array4[3] = ((!t.odlaczono.HasValue) ? U.P("Odłącz telefon", "odlacz", () =>
		{
			Okno.Ja.Zapytaj("Odłączyć telefon?", "„" + t.znak + "” natychmiast straci dostęp. Użyj po zgubieniu lub kradzieży. Konto osoby zostaje.", "Odłącz", (string powod) => Widok.Rob(() => Widok.Api("urzadzenie/" + t.konto + "/" + t.id, new { powod }), "Telefon odłączony"), grozne: true, "Powód (opcjonalnie)");
		}, Rodzaj.Grozny) : U.Pa("Dopuść ponownie", "ok", () => Widok.Rob(() => Widok.Api("urzadzenie/" + t.konto + "/" + t.id, new
		{
			dopusc = true
		}), "Telefon dopuszczony")));
		array3[0] = U.Zawin(array4).M(0.0, 14.0);
		A(array3);
		A(new UIElement[2]
		{
			U.Kreska(8.0),
			U.N("KAMERA NA ŻYWO", 18.0, "Bursztyn")
		});
		if (t.kamera == "wlaczona")
		{
			if (pod == null)
			{
				pod = new Podglad(t.id);
			}
			(pod.Parent as Panel)?.Children.Remove(pod);
			A(new UIElement[2]
			{
				pod.M(0.0, 8.0, 0.0, 8.0),
				U.Pa("Zakończ podgląd", "stop", () => Widok.Rob(() => Widok.Api("kamera/" + t.id + "/koniec", new { })), Rodzaj.Grozny).Poz(HorizontalAlignment.Left)
			});
			return;
		}
		A(new UIElement[2]
		{
			U.T((t.kamera == "prosba") ? "Czekam na zgodę osoby z telefonem…" : ((t.kamera == "odmowa") ? "Osoba odmówiła podglądu." : "Kamerę zawsze włącza osoba z telefonem. Wyślij jej prośbę."), 15.0, "Mut").M(0.0, 4.0, 0.0, 10.0),
			(t.kamera != "prosba") ? U.Pa("Poproś o obraz", "foto", () => Widok.Rob(() => Widok.Api("kamera/" + t.id + "/prosba", new { }), "Prośba wysłana.")).Poz(HorizontalAlignment.Left) : null
		});
		void A(params UIElement[] e)
		{
			foreach (UIElement uIElement in e)
			{
				if (uIElement != null)
				{
					p.Children.Add(uIElement);
				}
			}
		}
	}

	private static void ZapiszApk()
	{
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			FileName = "SOKOL-G-FORCE.apk",
			Filter = "Aplikacja Android|*.apk"
		};
		if (saveFileDialog.ShowDialog() == true)
		{
			File.Copy(Apk, saveFileDialog.FileName, overwrite: true);
			Okno.Ja.Komunikat("Zapisano. Prześlij plik na telefon i otwórz go tam.");
		}
	}

	private void Zapros()
	{
		if (Widok.D.Dowodzi)
		{
			Widok.Rob(async () =>
			{
				JsonElement r = await Klient.Api("zaproszenia", new
				{
					nazwa = "Kod QR",
					dni = 7,
					max = 50
				});
				await Widok.S.Pobierz();
				Pokaz(r.GetProperty("kod").GetString(), r.GetProperty("wygasa").GetInt64());
			});
		}
	}

	public static void Pokaz(string kod, long wygasa)
	{
		Okno.Ja.Dialog("Zeskanuj w aplikacji SOKÓŁ G-FORCE", "qr", U.Pion(new Qr(kod, 400.0).Poz(HorizontalAlignment.Center), U.T("Kod ważny do " + Geo.Dhm(wygasa) + ". Nie publikuj go: każdy, kto go ma, może wysłać zgłoszenie. Konto i tak zatwierdza sztab.", 15.0, "Mut").M(0.0, 12.0, 0.0, 12.0), U.T("Ten sam kod łączy program na komputerze sztabowca. Skopiuj go i wyślij:", 15.0, "Mut").M(0.0, 0.0, 0.0, 8.0), Start.Udostepnij(kod, "zaproszenie-sokol.txt")), 560.0);
	}

	public override void Ukryto()
	{
		pod = null;
		slad = null;
	}
}
