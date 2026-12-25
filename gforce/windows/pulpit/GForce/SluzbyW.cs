using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace GForce;

public sealed class SluzbyW : Widok
{
	public static readonly (string, string)[] Rodzaje = new (string, string)[6]
	{
		("policja", "Policja"),
		("straz", "Straż pożarna"),
		("pogotowie", "Pogotowie ratunkowe"),
		("wojsko", "Wojsko"),
		("gopr", "GOPR, WOPR, inne ratownictwo"),
		("inna", "Inna służba")
	};

	private readonly StackPanel l = new StackPanel();

	private readonly StackPanel z = new StackPanel();

	private string slad;

	public SluzbyW()
	{
		Margin = new Thickness(8.0);
		Children.Add(U.Siatka("1*,8,1.5*", null, U.Panel("Służby z dostępem", "sluzby", l, null, przewijaj: true, 16.0), null, U.Panel("Zgłoszenia", "lista", z)));
	}

	public override void Odswiez()
	{
		string text = string.Join("|", Widok.D.sluzby.Select((SluzbaD sluzbaD) => sluzbaD.id + sluzbaD.ostatnio.GetValueOrDefault() / 60000 + (Sztab.Czas - sluzbaD.ostatnio.GetValueOrDefault() < 60000))) + string.Join("|", Widok.D.zgloszenia.Select((ZglD zglD) => zglD.id + zglD.stan)) + Motyw.Nocny + Widok.D.operacja?.id;
		if (text == slad)
		{
			return;
		}
		slad = text;
		l.Children.Clear();
		l.Children.Add(U.T("Wyślij służbie link. Otworzy mapę w przeglądarce, bez instalowania, i zaznaczy swoje pozycje, punkty, meldunki i prośby. Nic nie trafi do ludzi, dopóki tego nie przyjmiesz.", 15.0, "Mut").M(0.0, 0.0, 0.0, 12.0));
		l.Children.Add(U.P("Nowy link", "plus", Nowy, Rodzaj.Glowny).Poz(HorizontalAlignment.Left).M(0.0, 0.0, 0.0, 16.0));
		foreach (SluzbaD x in Widok.D.sluzby)
		{
			bool flag = Sztab.Czas - x.ostatnio.GetValueOrDefault() < 60000;
			l.Children.Add(U.Ramka(U.Pion(U.Siatka("auto,*", null, U.Lampka(flag ? "Zielony" : "Czarny").M(0.0, 0.0, 10.0), U.T(x.nazwa, 18.0, "Tekst", gruby: true, zawin: false)), U.T((flag ? "na stronie teraz" : (x.ostatnio.HasValue ? ("ostatnio " + Geo.Dhm(x.ostatnio.Value)) : "jeszcze nie otworzyli linku")) + ". Link ważny do " + Geo.Dhm(x.wygasa) + ((x.ludzie == 1) ? ". Widzą pozycje ludzi." : "."), 14.0, "Mut").M(0.0, 3.0, 0.0, 6.0), U.Zawin(U.Pa("Nowy link", "ponow", async () =>
			{
				Pokaz(await Klient.Api("sluzby/" + x.id + "/odnow", new { }), x.nazwa);
			}).Dymek("Stary link przestanie działać"), U.P("Wyłącz", "odlacz", () =>
			{
				Okno.Ja.Zapytaj("Wyłączyć link?", x.nazwa + " straci dostęp od razu. Przyjęte zgłoszenia zostaną na mapie.", "Wyłącz", (string _) => Widok.Api("sluzby/" + x.id + "/usun", new { }), grozne: true);
			}, Rodzaj.Grozny))), "Panel2", "Linia", 12.0, flag ? "Zielony" : "Czarny").M(0.0, 0.0, 0.0, 8.0));
		}
		z.Children.Clear();
		if (Widok.D.zgloszenia.Count == 0)
		{
			z.Children.Add(U.T((Widok.D.operacja == null) ? "Zgłoszenia działają podczas operacji." : "Nie ma zgłoszeń od służb.", 16.0, "Mut").M(4.0, 4.0));
		}
		foreach (ZglD zgloszenium in Widok.D.zgloszenia)
		{
			z.Children.Add(Karta(zgloszenium, mala: false).M(0.0, 0.0, 0.0, 8.0));
		}
	}

	private void Nowy()
	{
		TextBox n = U.Tx("Policja", "np. Policja, KPP Stalowa Wola", 40);
		ComboBox r = U.Lista(Rodzaje, "policja");
		ComboBox dni = U.Lista(new (string, string)[4]
		{
			("1", "1 dzień"),
			("3", "3 dni"),
			("7", "7 dni"),
			("30", "30 dni")
		});
		CheckBox lu = U.Ptak("Służba widzi na mapie pozycje naszych ludzi");
		r.SelectionChanged += (object _, SelectionChangedEventArgs _) =>
		{
			if (n.Text == "" || Rodzaje.Any(((string, string) x) => x.Item2 == n.Text))
			{
				n.Text = U.Naz(Rodzaje, r.Wyb());
			}
		};
		Okno.Ja.Dialog("Link dla służby", "sluzby", U.Pion(U.Pole("Służba", r), U.Pole("Nazwa na mapie", n), U.Pole("Link ważny", dni), lu.M(0.0, 0.0, 0.0, 16.0), U.Zawin(U.Pa("Utwórz link", "ok", async () =>
		{
			JsonElement w = await Klient.Api("sluzby", new
			{
				nazwa = n.Text,
				rodzaj = r.Wyb(),
				dni = int.Parse(dni.Wyb()),
				ludzie = (lu.IsChecked == true)
			});
			await Widok.S.Pobierz();
			Pokaz(w, n.Text);
		}, Rodzaj.Glowny), U.P("Anuluj", null, Okno.Ja.ZamknijDialog))));
	}

	private static void Pokaz(JsonElement w, string nazwa)
	{
		List<string> list = (from x in w.GetProperty("linki").EnumerateArray()
			select x.GetString()).ToList();
		if (list.Count == 0)
		{
			Okno.Ja.Komunikat("Ten komputer nie ma adresu w sieci. Podłącz go do sieci i utwórz link ponownie.", blad: true);
			return;
		}
		ContentControl kod = new ContentControl();
		TextBox t = U.Tx("", "", 400);
		t.IsReadOnly = true;
		ComboBox ad = U.Lista(list.Select((string x) => (x: x, Host: new Uri(x).Host)));
		ad.SelectionChanged += (object _, SelectionChangedEventArgs _) =>
		{
			Ust();
		};
		Ust();
		Okno.Ja.Dialog("Link: " + nazwa, "sluzby", U.Pion(kod.M(0.0, 0.0, 0.0, 12.0), (list.Count > 1) ? U.Pole("Adres serwera", ad) : null, t.M(0.0, 0.0, 0.0, 10.0), U.Zawin(U.P("Kopiuj link", "kopiuj", () =>
		{
			try
			{
				Clipboard.SetText(t.Text);
				Okno.Ja.Komunikat("Link skopiowany.");
			}
			catch (ExternalException)
			{
				Okno.Ja.Komunikat("Schowek jest zajęty. Spróbuj ponownie.", blad: true);
			}
		}, Rodzaj.Glowny), U.P("Gotowe", null, Okno.Ja.ZamknijDialog)).M(0.0, 0.0, 0.0, 12.0), U.Kreska(4.0), U.T("Skopiuj go teraz, później można tylko utworzyć nowy.\n\nLink działa w tej samej sieci lub VPN. Przeglądarka ostrzeże o certyfikacie serwera: trzeba wybrać „Zaawansowane” i „Przejdź dalej”.\n\nDla służby poza siecią potrzebny jest tunel internetowy. Jego adres wpisz w zakładce Łączność, „Dodatkowy adres”, z końcówką :443.", 14.0, "Mut")), 500.0);
		void Ust()
		{
			t.Text = ad.Wyb();
			kod.Content = new Qr(ad.Wyb(), 250.0).Poz(HorizontalAlignment.Center);
		}
	}

	public static Border Karta(ZglD x, bool mala, string ile = null)
	{
		bool flag = x.stan == "czeka";
		StackPanel stackPanel = U.Pion(U.Siatka("*,auto", null, U.T(x.sluzbanazwa.ToUpper() + ((x.pilne == 1) ? ", PILNE" : ""), 14.0, (x.pilne == 1) ? "Czerwony" : "Swoj", gruby: true, zawin: false), U.T(((ile != null) ? (ile + ", ") : "") + Geo.Hm(x.czas), 14.0, "Mut", gruby: false, zawin: false)), U.T(x.Tytul, mala ? 17 : 18, "Tekst", gruby: true), string.IsNullOrEmpty(x.tresc) ? null : new TextBlock
		{
			Text = x.tresc,
			FontSize = 15.0,
			FontFamily = Czcionki.Tekst,
			TextWrapping = TextWrapping.Wrap,
			MaxHeight = (mala ? 60 : 400),
			TextTrimming = TextTrimming.WordEllipsis
		}.Kol("Tekst"), mala ? null : U.T("Zgłasza: " + x.osoba + (x.lat.HasValue ? (". " + Geo.Mgrs(x.lat.Value, x.lon.Value)) : ""), 14.0, "Mut").M(0.0, 3.0), (!mala && x.plik != null) ? Zalacznik.Z(JsonSerializer.Serialize(new
		{
			kind = "foto",
			file = x.plik
		})) : null);
		Action action = (x.lat.HasValue ? ((Action)(() =>
		{
			string teraz = Widok.S.Teraz;
			if ((!(teraz == "sztab") && !(teraz == "mapa")) || 1 == 0)
			{
				Widok.S.Idz("mapa");
			}
			Widok.S.Mapa.M.Wybrany = x.id;
			Widok.S.Mapa.M.Idz(x.lat.Value, x.lon.Value, 16.0);
		})) : null);
		if (flag)
		{
			stackPanel.Children.Add(U.Zawin(U.Pa("Przyjmij", "ok", () => Przyjmij(x), Rodzaj.Glowny), U.P("Odrzuć", "x", () =>
			{
				Odrzuc(x);
			}), (action == null) ? null : U.P("", "cel", action).Dymek("Pokaż na mapie"), (mala && (x.plik != null || x.tresc.Length > 90)) ? U.P("", "lista", () =>
			{
				Widok.S.Idz("sluzby");
			}).Dymek("Całe zgłoszenie") : null).M(0.0, 8.0));
		}
		else
		{
			stackPanel.Children.Add(U.Siatka("*,auto", null, U.T(((x.stan == "przyjęte") ? "Przyjął " : "Odrzucił ") + x.kto + (x.kiedy.HasValue ? (", " + Geo.Hm(x.kiedy.Value)) : "") + (string.IsNullOrEmpty(x.uwagi) ? "" : (". " + x.uwagi)), 14.0, (x.stan == "przyjęte") ? "Zielony" : "Mut", gruby: true), (action == null) ? null : U.P("Pokaż", "mapa", action, Rodzaj.Duch)).M(0.0, 4.0));
		}
		string tlo = (mala ? "Tlo1" : "Panel2");
		double p = (mala ? 10 : 14);
		string pasek;
		if (flag)
		{
			pasek = ((x.pilne == 1) ? "Czerwony" : "Swoj");
		}
		else
		{
			pasek = "Czarny";
		}
		return U.Ramka(stackPanel, tlo, "Linia", p, pasek);
	}

	private static async Task Przyjmij(ZglD x)
	{
		string typ = x.typ;
		if ((typ == "pozycja" || typ == "punkt") ? true : false)
		{
			await Widok.Api("zgloszenia/" + x.id + "/przyjmij", new { });
			Okno.Ja.Komunikat("Punkt jest na mapie i w telefonach.");
			return;
		}
		ComboBox d = U.Lista(new (string, string)[1] { ("wszyscy", "Wszyscy") }.Concat(from j in Widok.D.Drzewo()
			select ("j:" + j.j.id, nazwa: j.j.nazwa)).Concat(from k in Widok.D.konta
			where k.stan == "aktywne" && k.id != Widok.D.ja.id
			select ("k:" + k.id, Nazwa: k.Nazwa)), "wszyscy");
		TextBox t = U.Tx(x.tresc, "", 1000, wiele: true);
		bool pr = x.typ == "prosba";
		Okno.Ja.Dialog(pr ? "Przyjmij prośbę jako rozkaz" : "Przyjmij meldunek", "sluzby", U.Pion(U.T(x.sluzbanazwa + ", " + x.osoba, 15.0, "Mut").M(0.0, 0.0, 0.0, 12.0), U.Pole(pr ? "Kto to wykona" : "Kto to dostanie", d), U.Pole("Treść", t), U.Zawin(U.Pa(pr ? "Wydaj rozkaz" : "Wyślij do telefonów", "wyslij", async () =>
		{
			await Widok.Api("zgloszenia/" + x.id + "/przyjmij", new
			{
				dokogo = d.Wyb(),
				tresc = t.Text
			});
			Okno.Ja.ZamknijDialog();
			Okno.Ja.Komunikat(pr ? "Rozkaz wydany." : "Meldunek wysłany do telefonów.");
		}, Rodzaj.Glowny), U.P("Anuluj", null, Okno.Ja.ZamknijDialog))), 460.0);
	}

	private static void Odrzuc(ZglD x)
	{
		Okno.Ja.Zapytaj("Odrzucić zgłoszenie?", x.sluzbanazwa + ": " + x.Tytul, "Odrzuć", (string v) => Widok.Api("zgloszenia/" + x.id + "/odrzuc", new
		{
			uwagi = (v ?? "")
		}), grozne: true, "Powód, służba go zobaczy (opcjonalnie)");
	}

	public override void Ukryto()
	{
		slad = null;
	}
}
