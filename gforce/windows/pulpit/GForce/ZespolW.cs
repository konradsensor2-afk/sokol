using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace GForce;

public sealed class ZespolW : Widok
{
	private readonly StackPanel l = new StackPanel();

	private readonly StackPanel p = new StackPanel();

	private string id;

	private string filtr = "wszyscy";

	private readonly TextBox szuk = U.Tx("", "Szukaj: nazwisko, login");

	private readonly WrapPanel filtry = new WrapPanel();

	private readonly TextBlock licz = U.T("", 15.0, "Bursztyn", gruby: true);

	private bool nowe;

	private string slad;

	public ZespolW()
	{
		Margin = new Thickness(8.0);
		Children.Add(U.Siatka("1*,8,1.35*", null, U.Panel("Konta", "zespol", U.Pion(licz.M(8.0, 4.0, 8.0, 8.0), szuk.M(6.0, 0.0, 6.0, 8.0), filtry.M(6.0, 0.0, 0.0, 6.0), l), U.P("Dodaj osobę", "plus", () =>
		{
			nowe = true;
			slad = null;
			Karta();
		}).M(0.0, 0.0, 6.0), przewijaj: true, 6.0), null, U.Panel("Karta osoby", "osoba", p, null, przewijaj: true, 18.0)));
		szuk.TextChanged += delegate
		{
			Lista();
		};
	}

	private static string StanOp(Osoba o)
	{
		return o.stan switch
		{
			"oczekuje" => "oczekuje na decyzję", 
			"aktywne" => "konto aktywne", 
			"zawieszone" => "zawieszone", 
			"odrzucone" => "wniosek odrzucony", 
			_ => "czeka na aktywację", 
		};
	}

	private static string StanK(Osoba o)
	{
		switch (o.stan)
		{
		case "oczekuje":
			return "Bursztyn";
		case "aktywne":
			return "Zielony";
		case "zawieszone":
		case "odrzucone":
			return "Czerwony";
		default:
			return "Mut";
		}
	}

	public override void Odswiez()
	{
		int num = Enumerable.Count(Widok.D.konta, (Osoba k) => k.stan == "oczekuje");
		licz.Text = ((num == 0) ? "Brak oczekujących wniosków" : $"Oczekujące wnioski: {num}");
		licz.Kol((num == 0) ? "Mut" : "Bursztyn");
		if (id == null && num > 0)
		{
			id = Widok.D.konta.First((Osoba k) => k.stan == "oczekuje").id;
		}
		Lista();
		if (!nowe)
		{
			Karta();
		}
	}

	private void Lista()
	{
		filtry.Children.Clear();
		(string, string)[] array = new (string, string)[4]
		{
			("wszyscy", "Wszyscy"),
			("oczekuje", "Oczekujący"),
			("aktywne", "Aktywni"),
			("zawieszone", "Zawieszeni")
		};
		for (int i = 0; i < array.Length; i++)
		{
			(string, string) tuple = array[i];
			string k = tuple.Item1;
			Przycisk przycisk = U.P(tuple.Item2, null, () =>
			{
				filtr = k;
				Lista();
			});
			przycisk.Aktywny = filtr == k;
			przycisk.Padding = new Thickness(10.0, 3.0, 10.0, 4.0);
			przycisk.MinHeight = 30.0;
			przycisk.FontSize = 15.0;
			filtry.Children.Add(przycisk.M(0.0, 0.0, 6.0, 6.0));
		}
		l.Children.Clear();
		string q = szuk.Text.Trim();
		foreach (Osoba o in from osoba in Widok.D.konta
			where (filtr == "wszyscy" || osoba.stan == filtr) && (q == "" || $"{osoba.imie} {osoba.nazwisko} {osoba.login}".Contains(q, StringComparison.CurrentCultureIgnoreCase))
			orderby (!(osoba.stan == "oczekuje")) ? 1 : 0, osoba.nazwisko
			select osoba)
		{
			Portret f = new Portret(40.0)
			{
				Inicjaly = o.Inicjaly
			};
			f.Foto = Klient.Foto(o, () =>
			{
				f.Foto = Klient.Foto(o, () =>
				{
				});
			});
			Przycisk przycisk2 = new Przycisk(Rodzaj.Wiersz);
			przycisk2.Aktywny = !nowe && o.id == id;
			przycisk2.Pasek = StanK(o);
			przycisk2.HorizontalContentAlignment = HorizontalAlignment.Stretch;
			przycisk2.Padding = new Thickness(12.0, 5.0, 10.0, 6.0);
			przycisk2.Content = U.Siatka("auto,*,auto", null, f, U.Pion(U.T(o.Nazwa, 16.0, "Tekst", gruby: true, zawin: false), U.T(o.login + ", " + ((o.stan == "aktywne") ? (Widok.D.Je(o.jednostka)?.nazwa ?? "bez formacji") : StanOp(o)), 14.0, "Mut", gruby: false, zawin: false)).Srodek().M(12.0), (o.rola != "uczestnik" && o.stan == "aktywne") ? U.Plakietka(U.Rola(o.rola), (o.rola == "administrator") ? "Bursztyn" : "Aktywny") : null);
			Przycisk przycisk3 = przycisk2;
			przycisk3.Click += delegate
			{
				id = o.id;
				nowe = false;
				slad = null;
				Lista();
				Karta();
			};
			l.Children.Add(przycisk3);
		}
		if (l.Children.Count == 0)
		{
			l.Children.Add(U.T("Nikogo nie znaleziono.", 15.0, "Mut").M(8.0));
		}
	}

	private ComboBox Jedn(string w)
	{
		return U.Lista((from x in Widok.D.Drzewo()
			select (id: x.j.id, nazwa: x.j.nazwa)).Prepend(("", "Bez formacji")), w ?? "");
	}

	private void Haslo(Osoba o)
	{
		TextBox h = U.Tx("", "co najmniej 8 znaków", 128);
		Okno.Ja.Dialog("Nowe hasło: " + o.Nazwa, "klucz", U.Pion(U.T("Wpisz hasło i przekaż je tej osobie. Może je potem zmienić w swojej karcie. Zostanie wylogowana ze wszystkich komputerów.", 16.0, "Mut").M(0.0, 0.0, 0.0, 14.0), U.Pole("Nowe hasło", h), U.Zawin(U.Pa("Ustaw hasło", "ok", async () =>
		{
			await Widok.Api("konta/" + o.id + "/haslo", new
			{
				haslo = h.Text
			});
			Okno.Ja.ZamknijDialog();
			Okno.Ja.Komunikat("Hasło ustawione.");
		}, Rodzaj.Glowny), U.P("Anuluj", null, Okno.Ja.ZamknijDialog))));
	}

	private void Karta()
	{
		if (nowe)
		{
			Nowe();
			return;
		}
		Osoba o = Widok.D.O(id) ?? Widok.D.konta.FirstOrDefault();
		if (o == null)
		{
			return;
		}
		id = o.id;
		List<UrzD> list = Widok.D.urzadzenia.Where((UrzD u) => u.konto == o.id).ToList();
		string text = $"{o.id}{o.wersja}{o.fotowersja}{o.stan}{Widok.D.jednostki.Count}{string.Join("", list.Select((UrzD u) => u.id + u.odlaczono + u.sesje))}{Widok.D.Admin}";
		if (text == slad)
		{
			return;
		}
		slad = text;
		p.Children.Clear();
		A(new UIElement[4]
		{
			SztabW.Podpis(o, StanOp(o), 96.0).M(0.0, 0.0, 0.0, 14.0),
			U.Wiersz("Login", o.login),
			U.Wiersz("Sztab", Widok.D.sztab.nazwa),
			U.Wiersz("Zgłoszono", Geo.Dhm(o.utworzono))
		});
		if (o.super == 1)
		{
			A(U.Wiersz("Poziom dostępu", "Superadministrator"));
		}
		bool mojSuper = Widok.D.ja.super == 1 && Widok.D.Admin;
		if (mojSuper && o.id != Widok.D.ja.id &&
			(o.super == 1 || (o.rola == "administrator" && o.stan == "aktywne")))
		{
			bool nadanie = o.super != 1;
			A(U.P(nadanie ? "Nadaj uprawnienia superadministratora" : "Odbierz uprawnienia superadministratora", "klucz", () =>
			{
				PasswordBox h = new PasswordBox { MaxLength = 128 };
				Okno.Ja.Dialog(nadanie ? "Drugi superadministrator" : "Odbieranie uprawnień", "klucz",
					U.Pion(U.T(nadanie ? "Nadajesz pełne uprawnienia tej osobie. Maksymalnie dwa konta superadministratora. Osoba zaloguje się ponownie." : "Osoba pozostanie administratorem. Jej wcześniejsze sesje zostaną zakończone."),
					U.Pole("Twoje obecne hasło", h),
					U.Zawin(U.Pa("Potwierdź", "ok", async () =>
					{
						await Klient.Api("konta/" + o.id + "/super", new { wlacz = nadanie, haslo = h.Password });
						Okno.Ja.ZamknijDialog();
						await Widok.S.Pobierz(pelne: true);
						Odswiez();
					}, Rodzaj.Glowny), U.P("Anuluj", null, Okno.Ja.ZamknijDialog))));
			}).M(0.0, 8.0));
		}
		if (o.super == 1 && !mojSuper)
		{
			A(U.T("Zmiany konta są dostępne tylko dla superadministratora.", 15.0, "Mut"));
			return;
		}
		if (!string.IsNullOrEmpty(o.organizacja))
		{
			A(new UIElement[1] { U.Wiersz("Przynależność", o.organizacja) });
		}
		if (o.stan == "oczekuje")
		{
			UIElement[] array = new UIElement[1];
			string proponowane = o.proponowane;
			array[0] = U.Wiersz("Proponowane stanowisko", (proponowane != null && proponowane.Length > 0) ? proponowane : "brak");
			A(array);
			if (Widok.D.konta.Any((Osoba k) => k.id != o.id && k.imie.Equals(o.imie, StringComparison.CurrentCultureIgnoreCase) && k.nazwisko.Equals(o.nazwisko, StringComparison.CurrentCultureIgnoreCase)))
			{
				A(new UIElement[1] { U.Ramka(U.T("Istnieje już konto o tym imieniu i nazwisku. Zapytaj tę osobę, zanim zdecydujesz.", 15.0, "Tekst", gruby: true), "Panel2", "Linia", 10.0, "Bursztyn").M(0.0, 8.0) });
			}
			ComboBox e = U.Lista(new (string, string)[1] { (Widok.D.sztab.id, Widok.D.sztab.nazwa) });
			ComboBox j = Jedn(null);
			IEnumerable<(string, string)> z;
			if (!Widok.D.Admin)
			{
				IEnumerable<(string, string)> subArray = U.Role[..1];
				z = subArray;
			}
			else
			{
				IEnumerable<(string, string)> subArray = U.Role;
				z = subArray;
			}
			ComboBox ro = U.Lista(z, "uczestnik");
			TextBox st = U.Tx(o.proponowane);
			A(new UIElement[6]
			{
				U.Kreska(),
				U.N("DECYZJA", 19.0, "Bursztyn").M(0.0, 0.0, 0.0, 10.0),
				U.Pole("Sztab", e),
				U.Siatka("*,12,*", null, U.Pole("Formacja", j), null, Widok.D.Admin ? U.Pole("Rola w programie", ro) : null),
				U.Pole("Stanowisko", st, "Stanowisko nie nadaje uprawnień. Decyduje rola."),
				U.Zawin(U.Pa("Zaakceptuj", "ok", async () =>
				{
					await Widok.Rob(() => Widok.Api("konta/" + o.id + "/decyzja", new
					{
						decyzja = "akceptuj",
						jednostka = j.Wyb(),
						rola = ro.Wyb(),
						stanowisko = st.Text
					}), "Konto zaakceptowane: " + o.Nazwa);
				}, Rodzaj.Glowny), U.P("Odrzuć z uzasadnieniem", "x", () =>
				{
					Okno.Ja.Zapytaj("Odrzucić wniosek?", o.Nazwa + " zobaczy uzasadnienie przy próbie logowania.", "Odrzuć wniosek", (string v) => Widok.Rob(() => Widok.Api("konta/" + o.id + "/decyzja", new
					{
						decyzja = "odrzuc",
						powod = v
					})), grozne: true, "Uzasadnienie", wymagane: true);
				}, Rodzaj.Grozny), U.P("Wróć", "lewo", () =>
				{
					id = Widok.D.konta.FirstOrDefault((Osoba k) => k.stan != "oczekuje")?.id;
					Odswiez();
				})).M(0.0, 4.0)
			});
			return;
		}
		string decyzja = o.decyzja;
		if (decyzja != null && decyzja.Length > 0)
		{
			UIElement[] array2 = new UIElement[1];
			string decyzja2 = o.decyzja;
			string decyzjakto = o.decyzjakto;
			long? decyzjaczas = o.decyzjaczas;
			object obj;
			if (decyzjaczas.HasValue)
			{
				long valueOrDefault = decyzjaczas.GetValueOrDefault();
				obj = ", " + Geo.Dhm(valueOrDefault);
			}
			else
			{
				obj = "";
			}
			array2[0] = U.Wiersz("Decyzja", decyzja2 + ", " + decyzjakto + (string)obj);
			A(array2);
		}
		decyzja = o.powod;
		if (decyzja != null && decyzja.Length > 0)
		{
			A(new UIElement[1] { U.Wiersz("Uzasadnienie", o.powod) });
		}
		if (o.stan == "odrzucone")
		{
			if (!Widok.D.Dowodzi)
			{
				return;
			}
			A(new UIElement[1] { U.P("Usuń wniosek", "kosz", () =>
			{
				Okno.Ja.Zapytaj("Usunąć odrzucony wniosek?", "Login " + o.login + " będzie znowu wolny. Wpis w historii zostanie.", "Usuń", (string _) => Widok.Api("konta/" + o.id + "/usun", new { }), grozne: true);
			}, Rodzaj.Grozny).Poz(HorizontalAlignment.Left).M(0.0, 12.0) });
			return;
		}
		ComboBox jd = Jedn(o.jednostka);
		ComboBox rl = U.Lista(U.Role, o.rola);
		TextBox sn = U.Tx(o.stanowisko);
		TextBox sp = U.Tx(o.stopien, "", 40);
		rl.IsEnabled = Widok.D.Admin && o.super != 1;
		bool flag = Widok.D.Admin || o.rola == "uczestnik";
		UIElement uIElement = U.Kreska();
		UIElement uIElement2 = U.Siatka("*,12,*", null, U.Pole("Formacja", jd), null, U.Pole("Rola w programie", rl));
		UIElement uIElement3 = U.Siatka("*,12,*", null, U.Pole("Stanowisko", sn), null, U.Pole("Stopień", sp));
		UIElement uIElement4 = U.Pa("Zapisz zmiany", "ok", () => Widok.Rob(() => Widok.Api("konta/" + o.id, Widok.D.Admin ? ((object)new
		{
			jednostka = jd.Wyb(),
			rola = rl.Wyb(),
			stanowisko = sn.Text,
			stopien = sp.Text,
			wersja = o.wersja
		}) : ((object)new
		{
			jednostka = jd.Wyb(),
			stanowisko = sn.Text,
			stopien = sp.Text,
			wersja = o.wersja
		})), "Zapisano zmiany"), Rodzaj.Glowny);
		UIElement uIElement5 = (Widok.D.Admin ? U.P("Zdjęcie", "foto", () =>
		{
			KartaW.ZmienFoto(o.id);
		}) : null);
		bool flag2 = flag;
		if (flag2)
		{
			decyzja = o.stan;
			flag2 = ((decyzja == "aktywne" || decyzja == "do aktywacji") ? true : false);
		}
		A(new UIElement[4]
		{
			uIElement,
			uIElement2,
			uIElement3,
			U.Zawin(uIElement4, uIElement5, flag2 ? U.P("Nowe hasło", "klucz", () =>
			{
				Haslo(o);
			}) : null, (flag && o.stan == "aktywne") ? U.P("Zawieś dostęp", "klodka", () =>
			{
				Okno.Ja.Zapytaj("Zawiesić dostęp?", o.Nazwa + " zostanie od razu wylogowany ze wszystkich urządzeń.", "Zawieś", (string v) => Widok.Rob(() => Widok.Api("konta/" + o.id + "/zawies", new
				{
					powod = v
				}), "Dostęp zawieszony"), grozne: true, "Powód (opcjonalnie)");
			}, Rodzaj.Grozny) : null, (flag && o.stan == "zawieszone") ? U.Pa("Przywróć konto", "ponow", () => Widok.Rob(() => Widok.Api("konta/" + o.id + "/przywroc", new { }), "Konto przywrócone"), Rodzaj.Glowny) : null).M(0.0, 2.0)
		});
		A(new UIElement[2]
		{
			U.Kreska(14.0),
			U.T("Urządzenia tej osoby", 16.0, "Tekst", gruby: true)
		});
		if (list.Count == 0)
		{
			A(new UIElement[1] { U.T("Jeszcze się nie logowała.", 15.0, "Mut").M(0.0, 4.0) });
		}
		foreach (UrzD item in list)
		{
			A(new UIElement[1] { WierszUrz(item, zNazwa: false) });
		}
		void A(params UIElement[] array3)
		{
			foreach (UIElement uIElement6 in array3)
			{
				if (uIElement6 != null)
				{
					p.Children.Add(uIElement6);
				}
			}
		}
	}

	public static UIElement WierszUrz(UrzD u, bool zNazwa)
	{
		bool flag = u.sesje > 0 && Sztab.Czas - u.ostatnio < 90000;
		long? odlaczono = u.odlaczono;
		object obj;
		if (!odlaczono.HasValue)
		{
			obj = (flag ? "teraz połączone" : ("ostatnio " + Geo.Dhm(u.ostatnio)));
		}
		else
		{
			long valueOrDefault = odlaczono.GetValueOrDefault();
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(12, 3);
			defaultInterpolatedStringHandler.AppendLiteral("odłączone ");
			defaultInterpolatedStringHandler.AppendFormatted(Geo.Dhm(valueOrDefault));
			defaultInterpolatedStringHandler.AppendLiteral(", ");
			defaultInterpolatedStringHandler.AppendFormatted(u.odlaczyl);
			string powod = u.powod;
			defaultInterpolatedStringHandler.AppendFormatted((powod != null && powod.Length > 0) ? (": " + u.powod) : "");
			obj = defaultInterpolatedStringHandler.ToStringAndClear();
		}
		string text = (string)obj;
		bool flag2 = u.id == Klient.Urzadzenie && u.konto == Widok.D.ja.id;
		return U.Ramka(U.Siatka("auto,*,auto", null, new Ikona((u.rodzaj == "telefon") ? "telefon" : "sztab", 26.0).Kol(u.odlaczono.HasValue ? "Czerwony" : (flag ? "Zielony" : "Mut")).M(0.0, 0.0, 12.0), U.Pion(U.T(u.nazwa + (flag2 ? " (to urządzenie)" : ""), 16.0, "Tekst", gruby: true), U.T((zNazwa ? (Widok.D.O(u.konto)?.Nazwa + ", ") : "") + text, 14.0, u.odlaczono.HasValue ? "Czerwony" : "Mut")), flag2 ? null : ((!u.odlaczono.HasValue) ? U.P("Odłącz od operacji", "odlacz", () =>
		{
			Okno.Ja.Zapytaj("Odłączyć urządzenie?", "„" + u.nazwa + "” natychmiast straci dostęp do sztabu i operacji. Użyj po zgubieniu lub kradzieży. Konto osoby będzie działać na innych urządzeniach.", "Odłącz", (string v) => Widok.Rob(() => Widok.Api("urzadzenie/" + u.konto + "/" + u.id, new
			{
				powod = v
			}), "Urządzenie odłączone"), grozne: true, "Powód (opcjonalnie)");
		}, Rodzaj.Grozny) : U.Pa("Dopuść ponownie", "ok", () => Widok.Rob(() => Widok.Api("urzadzenie/" + u.konto + "/" + u.id, new
		{
			dopusc = true
		}), "Urządzenie dopuszczone")))), "Panel2", "Linia", 10.0).M(0.0, 8.0);
	}

	private void Nowe()
	{
		p.Children.Clear();
		TextBox im = U.Tx("", "", 40);
		TextBox nz = U.Tx();
		TextBox s = U.Tx("", "", 40);
		TextBox sn = U.Tx("", "np. S6 Łączność");
		TextBox lg = U.Tx("", "np. jan.kowalski", 32);
		TextBox hs = U.Tx("", "co najmniej 8 znaków", 128);
		ComboBox j = Jedn(null);
		IEnumerable<(string, string)> z;
		if (!Widok.D.Admin)
		{
			IEnumerable<(string, string)> subArray = U.Role[..1];
			z = subArray;
		}
		else
		{
			IEnumerable<(string, string)> subArray = U.Role;
			z = subArray;
		}
		ComboBox ro = U.Lista(z, "uczestnik");
		UIElement[] array = new UIElement[7]
		{
			U.N("NOWA OSOBA W EKIPIE", 24.0),
			U.T("Konto działa od razu. Przekaż tej osobie login i hasło.", 16.0, "Mut").M(0.0, 2.0, 0.0, 16.0),
			U.Siatka("*,12,*", null, U.Pole("Imię", im), null, U.Pole("Nazwisko", nz)),
			U.Siatka("*,12,*", null, U.Pole("Stopień", s), null, U.Pole("Stanowisko", sn)),
			U.Siatka("*,12,*", null, U.Pole("Login", lg), null, U.Pole("Hasło", hs)),
			U.Siatka("*,12,*", null, U.Pole("Formacja", j), null, Widok.D.Admin ? U.Pole("Rola w programie", ro) : null),
			U.Zawin(U.Pa("Utwórz konto", "ok", async () =>
			{
				JsonElement jsonElement = await Klient.Api("konta", new
				{
					imie = im.Text,
					nazwisko = nz.Text,
					stopien = s.Text,
					stanowisko = sn.Text,
					login = lg.Text,
					haslo = hs.Text,
					jednostka = j.Wyb(),
					rola = ro.Wyb()
				});
				nowe = false;
				slad = null;
				id = jsonElement.GetProperty("id").GetString();
				await Widok.S.Pobierz();
				Odswiez();
				Okno.Ja.Komunikat("Konto utworzone.");
			}, Rodzaj.Glowny), U.P("Anuluj", null, () =>
			{
				nowe = false;
				slad = null;
				Karta();
			}))
		};
		foreach (UIElement element in array)
		{
			p.Children.Add(element);
		}
	}
}
