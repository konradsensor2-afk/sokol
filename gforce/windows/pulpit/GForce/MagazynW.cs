using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace GForce;

public class MagSkrot
{
	public int pilne { get; set; }

	public int uwagi { get; set; }
}

public class MagUwaga
{
	public string t { get; set; }

	public bool pilne { get; set; }
}

public class MagWydanie
{
	public string id { get; set; }

	public long ilosc { get; set; }

	public string komu { get; set; }

	public string termin { get; set; }

	public long wydano { get; set; }

	public string wydal { get; set; }
}

public class MagWpis
{
	public long czas { get; set; }

	public string co { get; set; }

	public string kto { get; set; }

	public string opis { get; set; }
}

public class MagRzecz
{
	public string id { get; set; }

	public string rodzaj { get; set; }

	public string nazwa { get; set; }

	public string numer { get; set; }

	public long ilosc { get; set; }

	public long minimum { get; set; }

	public long wolne { get; set; }

	public string miejsce { get; set; }

	public string opis { get; set; }

	public bool sprawny { get; set; }

	public string usterka { get; set; }

	public string waznosc { get; set; }

	public string przeglad { get; set; }

	public string nad { get; set; }

	public long wersja { get; set; }

	public List<MagUwaga> uwagi { get; set; } = new List<MagUwaga>();

	public List<MagWydanie> wydane { get; set; } = new List<MagWydanie>();
}

public class MagStan
{
	public string dzis { get; set; }

	public List<MagRzecz> rzeczy { get; set; } = new List<MagRzecz>();
}

/// <summary>Magazyn sztabu: sprzęt, pojazdy, apteczki i środki medyczne. Wszystkie zasady są na serwerze, tu jest tylko widok.</summary>
public abstract class MagazynW : Widok
{
	private static readonly (string k, string t)[] Rodz = new (string, string)[4] { ("sprzet", "Sprzęt"), ("pojazd", "Pojazd"), ("apteczka", "Apteczka"), ("medyczne", "Środek medyczny") };

	private static string filtr = "uwagi";

	private static string szukane = "";

	public static void Pokaz() => Rob(async () => Buduj(await Pobierz()));

	private static async Task<MagStan> Pobierz() => (await Klient.Api("magazyn")).Deserialize<MagStan>(Klient.J);

	private static string Rodzaj1(string k) => Rodz.First(((string k, string t) x) => x.k == k).t;

	private static async Task Wyslij(string sciezka, object d, string ok)
	{
		await Klient.Api("magazyn" + sciezka, d);
		Okno.Ja.Komunikat(ok);
		await Okno.Ja.Sztab.Pobierz();
		Buduj(await Pobierz());
	}

	private static void Buduj(MagStan m)
	{
		ComboBox f = U.Lista(new (string, string)[6] { ("uwagi", "Do sprawdzenia"), ("", "Wszystko"), ("sprzet", "Sprzęt"), ("pojazd", "Pojazdy"), ("apteczka", "Apteczki"), ("medyczne", "Środki medyczne") }, filtr);
		TextBox sz = U.Tx(szukane, "Szukaj: nazwa, numer, miejsce, osoba", 60);
		StackPanel l = new StackPanel();
		void Lista()
		{
			filtr = f.Wyb() ?? "";
			szukane = sz.Text;
			l.Children.Clear();
			string q = szukane.Trim().ToLowerInvariant();
			List<MagRzecz> w = m.rzeczy.Where((MagRzecz x) => (filtr == "" || (filtr == "uwagi" ? x.uwagi.Count > 0 : x.rodzaj == filtr)) && (q == "" || string.Join(" ", new string[4] { x.nazwa, x.numer, x.miejsce, string.Join(" ", x.wydane.Select((MagWydanie y) => y.komu)) }).ToLowerInvariant().Contains(q))).OrderByDescending((MagRzecz x) => x.uwagi.Count((MagUwaga y) => y.pilne)).ToList();
			if (w.Count == 0)
			{
				l.Children.Add(U.T(m.rzeczy.Count == 0 ? "Magazyn jest pusty. Dodaj pierwszą rzecz." : (filtr == "uwagi" && q == "") ? "Nic nie wymaga uwagi." : "Nic nie znaleziono.", 16.0, "Mut"));
			}
			foreach (MagRzecz x in w.Take(200))
			{
				l.Children.Add(Wiersz(m, x));
			}
			if (w.Count > 200)
			{
				l.Children.Add(U.T($"Pokazano 200 z {w.Count}. Zawęź wyszukiwanie.", 14.0, "Mut"));
			}
		}
		Lista();
		f.SelectionChanged += delegate
		{
			Lista();
		};
		sz.TextChanged += delegate
		{
			Lista();
		};
		ScrollViewer sc = new ScrollViewer
		{
			Content = l,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			MaxHeight = 540.0
		};
		Okno.Ja.Dialog("Magazyn, pojazdy, apteczki", "logistyka", U.Pion(U.Zawin(U.P("Dodaj", "plus", () =>
		{
			Edytuj(m, null, null);
		}, Rodzaj.Glowny), U.P("Zapisz do Excela", "plik", () =>
		{
			Csv(m);
		}), U.P("Odśwież", "ponow", Pokaz)).M(0.0, 0.0, 0.0, 10.0), U.Siatka("220,10,*", null, f, null, sz).M(0.0, 0.0, 0.0, 10.0), sc), 900.0);
	}

	private static UIElement Wiersz(MagStan m, MagRzecz x)
	{
		bool jeden = x.rodzaj == "pojazd" || x.rodzaj == "apteczka";
		string w = m.rzeczy.FirstOrDefault((MagRzecz a) => a.id == x.nad)?.nazwa;
		string gdzie = string.Join(" • ", new string[4] { Rodzaj1(x.rodzaj), string.IsNullOrEmpty(x.numer) ? null : "nr " + x.numer, w == null ? null : "w: " + w, string.IsNullOrEmpty(x.miejsce) ? null : x.miejsce }.Where((string t) => t != null));
		string stan = jeden ? ((x.wydane.Count > 0) ? "WYDANE" : "NA MIEJSCU") : $"{x.wolne} z {x.ilosc} szt.";
		StackPanel p = U.Pion(U.Wiersz(x.nazwa, stan, (x.wolne > 0) ? "Zielony" : "Bursztyn"), U.T(gdzie, 14.0, "Mut"));
		foreach (MagUwaga u in x.uwagi)
		{
			p.Children.Add(U.T(u.t, 15.0, u.pilne ? "Czerwony" : "Bursztyn", gruby: true));
		}
		foreach (MagWydanie y in x.wydane)
		{
			p.Children.Add(U.Siatka("*,auto", null, U.T($"{y.komu}: {y.ilosc} szt., od {Geo.Dhm(y.wydano)}" + ((y.termin == null) ? "" : ", do " + y.termin), 15.0).Srodek(), U.P("Przyjmij zwrot", "ponow", () =>
			{
				Zwrot(x, y);
			})).M(0.0, 4.0));
		}
		p.Children.Add(U.Zawin((x.wolne > 0 && x.sprawny) ? U.P("Wydaj", "prawo", () =>
		{
			Wydaj(x);
		}) : null, jeden ? null : U.P("Zużyto", "minus", () =>
		{
			Zuzyj(x);
		}), U.P("Przegląd", "ok", () =>
		{
			Przeglad(x);
		}), (x.rodzaj == "apteczka") ? U.P("Dodaj do apteczki", "plus", () =>
		{
			Edytuj(m, null, x.id);
		}) : null, U.P("Edytuj", "edycja", () =>
		{
			Edytuj(m, x, x.nad);
		}), U.Pa("Historia", "dziennik", () => Rob(() => Historia(x))), U.P("Wycofaj", "kosz", () =>
		{
			Okno.Ja.Zapytaj("Wycofać z magazynu?", x.nazwa + " zniknie z listy. Historia zostanie w bazie.", "Wycofaj", async delegate(string v)
			{
				await Klient.Api("magazyn/" + x.id + "/wycofaj", new
				{
					powod = v
				});
				Pokaz();
			}, grozne: true, "Powód", wymagane: true);
		}, Rodzaj.Duch)).M(0.0, 8.0));
		return U.Ramka(p, "Panel2", "Linia", 11.0, x.uwagi.Any((MagUwaga u) => u.pilne) ? "Czerwony" : ((x.uwagi.Count > 0) ? "Bursztyn" : null)).M(0.0, 0.0, 6.0, 8.0);
	}

	/// <summary>Pusty tekst = brak daty. Zły zapis zatrzymuje formularz tutaj, zanim cokolwiek pójdzie na serwer.</summary>
	private static string Data(DatePicker d, string opis)
	{
		if (d.SelectedDate is DateTime x)
		{
			return x.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
		}
		if (!string.IsNullOrWhiteSpace(d.Text))
		{
			throw new BladApi(400, "Popraw datę: " + opis + ".");
		}
		return "";
	}

	private static DatePicker Kal(string v)
	{
		return new DatePicker
		{
			SelectedDate = DateTime.TryParse(v, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime d) ? d : (DateTime?)null,
			MinHeight = 38.0,
			FontSize = 16.0
		};
	}

	private static long Liczba(TextBox t, string opis)
	{
		return long.TryParse(t.Text.Trim(), out long n) ? n : throw new BladApi(400, opis + ": wpisz liczbę.");
	}

	private static void Edytuj(MagStan m, MagRzecz x, string nad)
	{
		ComboBox rd = U.Lista(Rodz, x?.rodzaj ?? ((nad == null) ? "sprzet" : "medyczne"));
		TextBox n = U.Tx(x?.nazwa ?? "", "np. Radiotelefon", 80);
		TextBox nr = U.Tx(x?.numer ?? "", "niekonieczne", 40);
		TextBox il = U.Tx((x?.ilosc ?? 1).ToString(), "", 6);
		TextBox mn = U.Tx((x?.minimum ?? 0).ToString(), "", 6);
		TextBox gd = U.Tx(x?.miejsce ?? "", "np. Regał 2", 80);
		TextBox op = U.Tx(x?.opis ?? "", "", 300, wiele: true);
		DatePicker wa = Kal(x?.waznosc);
		DatePicker pr = Kal(x?.przeglad);
		ComboBox ap = U.Lista(m.rzeczy.Where((MagRzecz a) => a.rodzaj == "apteczka").Select((MagRzecz a) => (k: a.id, t: a.nazwa + (string.IsNullOrEmpty(a.numer) ? "" : ", nr " + a.numer))).Prepend((k: "", t: "Nie, leży osobno")), nad ?? "");
		Grid ile = U.Siatka("*,12,*", null, U.Pole("Ilość", il), null, U.Pole("Najmniejszy zapas", mn));
		StackPanel wAp = U.Pole("Czy leży w apteczce?", ap);
		void Pola()
		{
			Visibility v = (rd.Wyb() == "pojazd" || rd.Wyb() == "apteczka") ? Visibility.Collapsed : Visibility.Visible;
			ile.Visibility = v;
			wAp.Visibility = v;
		}
		Pola();
		rd.SelectionChanged += delegate
		{
			Pola();
		};
		Okno.Ja.Dialog((x == null) ? "Dodaj do magazynu" : "Edytuj: " + x.nazwa, "logistyka", U.Pion(U.Pole("Rodzaj", rd), U.Pole("Nazwa", n), U.Siatka("*,12,*", null, U.Pole("Numer ewidencyjny", nr), null, U.Pole("Miejsce", gd)), ile, wAp, U.Siatka("*,12,*", null, U.Pole("Ważne do", wa), null, U.Pole("Następny przegląd", pr)), U.Pole("Uwagi", op), U.Zawin(U.Pa("Zapisz", "ok", async () =>
		{
			bool jeden = rd.Wyb() == "pojazd" || rd.Wyb() == "apteczka";
			await Wyslij((x == null) ? "" : "/" + x.id, new
			{
				rodzaj = rd.Wyb(),
				nazwa = n.Text,
				numer = nr.Text,
				ilosc = jeden ? 1 : Liczba(il, "Ilość"),
				minimum = jeden ? 0 : Liczba(mn, "Najmniejszy zapas"),
				miejsce = gd.Text,
				opis = op.Text,
				waznosc = Data(wa, "ważne do"),
				przeglad = Data(pr, "następny przegląd"),
				nad = jeden ? "" : (ap.Wyb() ?? ""),
				wersja = x?.wersja ?? 0
			}, "Zapisano.");
		}, Rodzaj.Glowny), U.P("Wróć", null, Pokaz)).M(0.0, 10.0)), 620.0);
	}

	private static void Wydaj(MagRzecz x)
	{
		TextBox k = U.Tx("", "imię i nazwisko albo formacja", 80);
		TextBox il = U.Tx("1", "", 6);
		DatePicker t = Kal(null);
		object Dane1(bool mimo)
		{
			return new
			{
				komu = k.Text,
				ilosc = Liczba(il, "Ilość"),
				termin = Data(t, "termin zwrotu"),
				mimo = mimo
			};
		}
		Okno.Ja.Dialog("Wydaj: " + x.nazwa, "logistyka", U.Pion(U.Pole("Komu", k), (x.rodzaj == "pojazd" || x.rodzaj == "apteczka") ? null : U.Pole($"Ilość (wolne: {x.wolne})", il), U.Pole("Zwrot do (niekonieczne)", t), U.Zawin(U.Pa("Wydaj", "ok", async () =>
		{
			string uwaga = null;
			try
			{
				await Wyslij("/" + x.id + "/wydaj", Dane1(mimo: false), "Wydano.");
			}
			catch (BladApi b) when (b.Stan == "ostrzezenie")
			{
				uwaga = b.Message;
			}
			if (uwaga != null)
			{
				Okno.Ja.Zapytaj("Wydać mimo ostrzeżenia?", uwaga + " Decyzja zostanie zapisana w historii.", "Wydaj mimo to", async delegate
				{
					await Klient.Api("magazyn/" + x.id + "/wydaj", Dane1(mimo: true));
					Okno.Ja.Komunikat("Wydano mimo ostrzeżenia.");
					Pokaz();
				}, grozne: true);
			}
		}, Rodzaj.Glowny), U.P("Wróć", null, Pokaz)).M(0.0, 10.0)));
	}

	private static void Zwrot(MagRzecz x, MagWydanie y)
	{
		TextBox il = U.Tx(y.ilosc.ToString(), "", 6);
		TextBox u = U.Tx("", "np. pęknięta antena", 200);
		CheckBox zle = U.Ptak("Wróciło niesprawne");
		Okno.Ja.Dialog("Zwrot: " + x.nazwa, "ponow", U.Pion(U.T(y.komu, 17.0, "Tekst", gruby: true).M(0.0, 0.0, 0.0, 10.0), U.Pole($"Ile oddano (z {y.ilosc})", il, "Brakujące sztuki zostaną odjęte ze stanu."), U.Pole("Uwagi", u), zle, U.Zawin(U.Pa("Przyjmij", "ok", async () =>
		{
			await Wyslij("/" + x.id + "/zwrot", new
			{
				wydanie = y.id,
				ilosc = Liczba(il, "Oddano"),
				uwagi = u.Text,
				niesprawne = zle.IsChecked == true
			}, "Zwrot przyjęty.");
		}, Rodzaj.Glowny), U.P("Wróć", null, Pokaz)).M(0.0, 10.0)));
	}

	private static void Przeglad(MagRzecz x)
	{
		CheckBox ok = U.Ptak("Sprawne, można używać", v: true);
		TextBox o = U.Tx("", "co sprawdzono albo co jest zepsute", 300, wiele: true);
		DatePicker n = Kal(null);
		Okno.Ja.Dialog("Przegląd: " + x.nazwa, "ok", U.Pion(ok, U.Pole("Opis", o), U.Pole("Następny przegląd (niekonieczne)", n), U.Zawin(U.Pa("Zapisz przegląd", "ok", async () =>
		{
			await Wyslij("/" + x.id + "/przeglad", new
			{
				sprawne = ok.IsChecked == true,
				opis = o.Text,
				nastepny = Data(n, "następny przegląd")
			}, "Przegląd zapisany.");
		}, Rodzaj.Glowny), U.P("Wróć", null, Pokaz)).M(0.0, 10.0)));
	}

	private static void Zuzyj(MagRzecz x)
	{
		TextBox il = U.Tx("1", "", 6);
		TextBox o = U.Tx("", "np. opatrunek na ćwiczeniach", 200);
		Okno.Ja.Dialog("Zużyto: " + x.nazwa, "minus", U.Pion(U.Pole($"Ile sztuk (wolne: {x.wolne})", il), U.Pole("Na co (bez danych chorego)", o), U.Zawin(U.Pa("Zapisz", "ok", async () =>
		{
			await Wyslij("/" + x.id + "/zuzyj", new
			{
				ilosc = Liczba(il, "Ilość"),
				opis = o.Text
			}, "Zapisano.");
		}, Rodzaj.Glowny), U.P("Wróć", null, Pokaz)).M(0.0, 10.0)));
	}

	private static async Task Historia(MagRzecz x)
	{
		List<MagWpis> h = (await Klient.Api("magazyn/" + x.id)).GetProperty("wpisy").Deserialize<List<MagWpis>>(Klient.J);
		StackPanel l = new StackPanel();
		foreach (MagWpis w in h)
		{
			l.Children.Add(U.Ramka(U.Pion(U.Wiersz(w.co.ToUpperInvariant(), Geo.Dhm(w.czas)), U.T(w.opis, 15.0), U.T(w.kto, 14.0, "Mut")), "Panel2", "Linia", 9.0).M(0.0, 0.0, 6.0, 6.0));
		}
		Okno.Ja.Dialog("Historia: " + x.nazwa, "dziennik", U.Pion(new ScrollViewer
		{
			Content = l,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			MaxHeight = 500.0
		}, U.P("Wróć", "lewo", Pokaz).Poz(HorizontalAlignment.Left)), 640.0);
	}

	private static void Csv(MagStan m)
	{
		SaveFileDialog z = new SaveFileDialog
		{
			FileName = "magazyn-" + m.dzis + ".csv",
			Filter = "Arkusz CSV|*.csv"
		};
		if (z.ShowDialog() != true)
		{
			return;
		}
		IEnumerable<string[]> w = m.rzeczy.Select((MagRzecz x) => new string[12]
		{
			Rodzaj1(x.rodzaj), x.nazwa, x.numer, x.ilosc.ToString(), x.wolne.ToString(), x.minimum.ToString(), m.rzeczy.FirstOrDefault((MagRzecz a) => a.id == x.nad)?.nazwa ?? x.miejsce, x.sprawny ? "tak" : "nie", x.waznosc, x.przeglad,
			string.Join(", ", x.wydane.Select((MagWydanie y) => $"{y.komu} ({y.ilosc})")), string.Join(", ", x.uwagi.Select((MagUwaga y) => y.t))
		}).Prepend(new string[12] { "Rodzaj", "Nazwa", "Numer", "Ilość", "Wolne", "Najmniejszy zapas", "Miejsce", "Sprawne", "Ważne do", "Następny przegląd", "Wydane", "Uwagi" });
		try
		{
			File.WriteAllText(z.FileName, string.Join("\r\n", w.Select((string[] r) => string.Join(";", r.Select(Q)))), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
			Okno.Ja.Komunikat("Zapisano plik.");
		}
		catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
		{
			Okno.Ja.Komunikat("Nie udało się zapisać pliku: " + e.Message, blad: true);
		}
		static string Q(string s)
		{
			s = (s ?? "").Replace("\n", " ");
			if (s.Length > 0 && "=+-@".Contains(s[0]))
			{
				s = "'" + s;
			}
			return "\"" + s.Replace("\"", "\"\"") + "\"";
		}
	}
}
