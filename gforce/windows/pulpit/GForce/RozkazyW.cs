using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace GForce;

public sealed class RozkazyW : Widok
{
	private readonly StackPanel l = new StackPanel();

	private readonly ComboBox doK = new ComboBox
	{
		FontFamily = Czcionki.Tekst
	};

	private readonly ComboBox ob = new ComboBox
	{
		FontFamily = Czcionki.Tekst
	};

	private readonly ComboBox rodz = U.Lista(new (string, string)[4]
	{
		("FRAGO", "FRAGO: rozkaz"),
		("OPORD", "OPORD: rozkaz operacyjny"),
		("WARNO", "WARNO: zapowiedź, przygotujcie się"),
		("komunikat", "Komunikat")
	});

	private readonly ComboBox pil = U.Lista(new (string, string)[3]
	{
		("rutynowy", "Rutynowy"),
		("pilny", "Pilny"),
		("natychmiast", "Natychmiast")
	});

	private readonly TextBox t = U.Tx("", "Co mają zrobić?", 2000, wiele: true);

	private readonly Grid form;

	private string dla = "";

	private string obs = "";

	private readonly ContentControl autor = new ContentControl();

	private static readonly (string k, string t)[] Gotowe = new (string, string)[5]
	{
		("Do obszaru", "Kierujcie się do wskazanego obszaru."),
		("Przeszukać", "Przeszukajcie wskazany obszar tyralierą. Meldunek po zakończeniu."),
		("Czekać", "Zatrzymajcie się i czekajcie na dalsze rozkazy."),
		("Powrót", "Wracajcie do punktu zbiórki."),
		("Meldunek", "Zameldujcie położenie i sytuację.")
	};

	private static readonly Dictionary<string, (string t, string k)> St = new Dictionary<string, (string, string)>
	{
		["wysłany"] = ("wysłano", "Mut"),
		["dostarczony"] = ("dostarczono", "Mut"),
		["przyjęty"] = ("przyjął", "Aktywny"),
		["w toku"] = ("wykonuje", "Bursztyn"),
		["wykonany"] = ("wykonał", "Zielony"),
		["odmowa"] = ("nie może", "Czerwony")
	};

	public RozkazyW()
	{
		Margin = new Thickness(8.0);
		WrapPanel wrapPanel = new WrapPanel();
		(string, string)[] gotowe = Gotowe;
		for (int i = 0; i < gotowe.Length; i++)
		{
			(string, string) tuple = gotowe[i];
			string item = tuple.Item1;
			string x = tuple.Item2;
			Przycisk przycisk = U.P(item, null, () =>
			{
				t.Text = x;
			});
			przycisk.Padding = new Thickness(10.0, 4.0, 10.0, 5.0);
			przycisk.MinHeight = 32.0;
			wrapPanel.Children.Add(przycisk.M(0.0, 0.0, 6.0, 6.0));
		}
		doK.SelectionChanged += delegate
		{
			string text = doK.Wyb();
			if (text != null)
			{
				dla = text;
			}
		};
		ob.SelectionChanged += delegate
		{
			string text = ob.Wyb();
			if (text != null)
			{
				obs = text;
			}
		};
		StackPanel tresc = U.Pion(autor.M(0.0, 0.0, 0.0, 16.0), U.Pole("Dla kogo", doK), U.Pole("Rodzaj", rodz), U.Pole("Treść", t), wrapPanel.M(0.0, -4.0, 0.0, 10.0), U.Pole("Obszar", ob), U.P("Narysuj nowy obszar na mapie", "sektor", () =>
		{
			if (Widok.D.operacja != null)
			{
				Widok.S.Idz("mapa");
				MapaW.Obszar("sektor", () =>
				{
					obs = Sztab.D.obszary.LastOrDefault()?.id ?? "";
					Widok.S.Idz("rozkazy");
				});
			}
		}).Poz(HorizontalAlignment.Left).M(0.0, -4.0, 0.0, 12.0), U.Pole("Pilność", pil), U.Pa("Wydaj rozkaz", "wyslij", Wydaj, Rodzaj.Glowny));
		form = U.Panel("Nowy rozkaz", "rozkazy", tresc, null, przewijaj: true, 18.0);
		Grid grid = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = new GridLength(400.0)
				},
				new ColumnDefinition()
			}
		};
		form.W(grid, 0);
		U.Panel("Wydane rozkazy i komunikaty", "lista", l).M(8.0).W(grid, 0, 1);
		Children.Add(grid);
	}

	public void Dla(string k, string o = null)
	{
		dla = k;
		if (o != null)
		{
			obs = o;
			t.Text = Gotowe[0].t;
		}
		Odswiez();
		t.Focus();
	}

	private async Task Wydaj()
	{
		if (dla == "")
		{
			throw new BladApi(400, "Wybierz, dla kogo jest rozkaz.");
		}
		await Widok.Api("rozkazy", new
		{
			rodzaj = rodz.Wyb(),
			pilnosc = pil.Wyb(),
			dokogo = dla,
			tresc = t.Text,
			obszar = obs
		});
		t.Text = "";
		obs = "";
		pil.SelectedIndex = 0;
		Odswiez();
		Okno.Ja.Komunikat("Rozkaz wydany.");
	}

	public override void Odswiez()
	{
		Grid grid = (Grid)form.Parent;
		form.Wid(Widok.D.Dowodzi);
		ColumnDefinition columnDefinition = grid.ColumnDefinitions[0];
		int num;
		if (!Widok.D.Dowodzi)
		{
			num = 0;
		}
		else
		{
			double actualWidth = ActualWidth;
			num = ((actualWidth > 0.0 && actualWidth < 1000.0) ? 330 : 410);
		}
		columnDefinition.Width = new GridLength(num);
		if (Widok.D.Dowodzi)
		{
			autor.Content = SztabW.Podpis(Widok.D.ja, (Widok.D.ja.mafoto == 1) ? "Rozkaz pokaże się z Twoim zdjęciem" : "Dodaj zdjęcie w swojej karcie, pokaże się przy rozkazach", 64.0);
			Wyp(doK, (from k in Widok.D.konta
				where k.stan == "aktywne" && k.id != Widok.D.ja.id
				select ("k:" + k.id, Nazwa: k.Nazwa)).Prepend(("wszyscy", "Wszyscy")).Concat(from x in Widok.D.Drzewo()
				select ("j:" + x.j.id, nazwa: x.j.nazwa)).Prepend(("", "wybierz")), dla);
			Wyp(ob, (from x in Widok.D.obszary
				where x.rodzaj == "sektor"
				select (id: x.id, nazwa: x.nazwa)).Prepend(("", "bez obszaru")), obs);
		}
		l.Children.Clear();
		if (Widok.D.rozkazy.Count == 0)
		{
			l.Children.Add(U.T((Widok.D.operacja?.stan == "trwa") ? "Nie ma jeszcze rozkazów." : "Rozkazy wydasz po rozpoczęciu operacji.", 16.0, "Mut"));
		}
		foreach (RozkazD r in Widok.D.rozkazy)
		{
			bool moj = Widok.D.odpowiedzi.Any((OdpD o) => o.rozkaz == r.id && o.konto == Widok.D.ja.id);
			UIElementCollection children = l.Children;
			StackPanel e = KartaRozkazu(r, moj);
			string pasek;
			if (r.odwolany.HasValue)
			{
				pasek = "Mut";
			}
			else if (r.pilnosc == "natychmiast")
			{
				pasek = "Czerwony";
			}
			else
			{
				pasek = ((r.pilnosc == "pilny") ? "Bursztyn" : "Aktywny");
			}
			children.Add(U.Ramka(e, "Panel2", "Linia", 14.0, pasek).M(0.0, 0.0, 0.0, 10.0));
		}
	}

	private static void Wyp(ComboBox c, IEnumerable<(string, string)> z, string w)
	{
		if (c.IsDropDownOpen)
		{
			return;
		}
		c.Items.Clear();
		foreach (var (tag, content) in z)
		{
			c.Items.Add(new ComboBoxItem
			{
				Tag = tag,
				Content = content,
				FontFamily = Czcionki.Tekst
			});
		}
		c.Ustaw(w);
		if (c.SelectedItem == null)
		{
			c.SelectedIndex = 0;
		}
	}

	public static StackPanel KartaRozkazu(RozkazD r, bool moj, Action po = null)
	{
		Osoba osoba = Widok.D.O(r.autor);
		UIElement[] array = new UIElement[2];
		UIElement[] array2 = new UIElement[2];
		string text = osoba?.stanowisko;
		ref UIElement reference = ref array2[0];
		string pod;
		if (text != null && text.Length > 0)
		{
			pod = text;
		}
		else
		{
			pod = ((osoba != null) ? U.Rola(osoba.rola) : "");
		}
		reference = SztabW.Podpis(osoba, pod, (po != null) ? 96 : 64);
		array2[1] = U.Pion(U.Poziom(r.odwolany.HasValue ? U.Plakietka("ODWOŁANY").M(0.0, 0.0, 6.0) : ((r.pilnosc != "rutynowy") ? U.Plakietka(r.pilnosc.ToUpper(), (r.pilnosc == "pilny") ? "Bursztyn" : "Czerwony", pelna: true).M(0.0, 0.0, 6.0) : null), U.Plakietka(U.Kod(r.rodzaj, r.numer), "Aktywny").Dymek(U.Rodz(r.rodzaj))).Poz(HorizontalAlignment.Right), U.T(Geo.Dhm(r.czas), 14.0, "Mut", gruby: false, zawin: false).Poz(HorizontalAlignment.Right).M(0.0, 4.0), U.T("Dla: " + Widok.D.Adresat(r.dokogo), 14.0, "Mut", gruby: true, zawin: false).Poz(HorizontalAlignment.Right));
		array[0] = U.Siatka("*,auto", null, array2);
		array[1] = U.T(r.tresc, (po != null) ? 21 : 18, "Tekst", gruby: true).M(0.0, 12.0, 0.0, 8.0);
		StackPanel stackPanel = U.Pion(array);
		ObszarD ob = Widok.D.obszary.Find((ObszarD o) => o.id == r.obszar);
		if (ob != null)
		{
			double lat = ob.K.Average((double[] p) => p[0]);
			double lon = ob.K.Average((double[] p) => p[1]);
			stackPanel.Children.Add(U.Poziom(new Ikona("sektor", 20.0).Kol("Aktywny").M(0.0, 0.0, 8.0), U.T($"{ob.nazwa}, {Geo.Ha(Geo.Pole(ob.K))}, {Geo.Mgrs(lat, lon, 4)}", 15.0), U.P("Pokaż", "mapa", () =>
			{
				Okno.Ja.ZamknijDialog();
				Okno.Ja.Sztab.Idz("mapa");
				Okno.Ja.Sztab.Mapa.M.Wybrany = ob.id;
				Okno.Ja.Sztab.Mapa.M.Pokaz(ob.K);
			}).M(12.0)).M(0.0, 0.0, 0.0, 8.0));
		}
		List<OdpD> list = Widok.D.odpowiedzi.Where((OdpD o) => o.rozkaz == r.id).ToList();
		if (moj && !r.odwolany.HasValue)
		{
			OdpD odpD = list.Find((OdpD o) => o.konto == Widok.D.ja.id);
			UIElementCollection children = stackPanel.Children;
			string text2 = odpD?.stan;
			UIElement uIElement = ((text2 == "przyjęty" || text2 == "w toku") ? null : U.Pa("Przyjąłem", "ok", () => Odp("przyjęty"), Rodzaj.Glowny));
			Func<Task> k = () => Odp("wykonany");
			string text3 = odpD?.stan;
			bool flag = ((text3 == "przyjęty" || text3 == "w toku") ? true : false);
			children.Add(U.Zawin(uIElement, U.Pa("Wykonane", "tarcza", k, flag ? Rodzaj.Glowny : Rodzaj.Zwykly), U.P("Nie mogę", "x", () =>
			{
				Okno.Ja.Zapytaj("Nie możesz wykonać rozkazu?", "Napisz krótko dlaczego. Sztab zobaczy to od razu.", "Wyślij", (string v) => Odp("odmowa", v), grozne: true, "Powód");
			}, Rodzaj.Grozny)).M(0.0, 6.0));
			flag = odpD != null;
			if (flag)
			{
				text3 = odpD.stan;
				flag = (!(text3 == "dostarczony") && !(text3 == "wysłany")) || 1 == 0;
			}
			if (flag)
			{
				UIElementCollection children2 = stackPanel.Children;
				DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(19, 3);
				defaultInterpolatedStringHandler.AppendLiteral("Twoja odpowiedź: ");
				defaultInterpolatedStringHandler.AppendFormatted(St[odpD.stan].t);
				defaultInterpolatedStringHandler.AppendLiteral(", ");
				defaultInterpolatedStringHandler.AppendFormatted(Geo.Hm(odpD.czas));
				text3 = odpD.powod;
				defaultInterpolatedStringHandler.AppendFormatted((text3 != null && text3.Length > 0) ? (", " + odpD.powod) : "");
				children2.Add(U.T(defaultInterpolatedStringHandler.ToStringAndClear(), 15.0, St[odpD.stan].k, gruby: true).M(0.0, 8.0));
			}
		}
		if (Widok.D.Dowodzi && po == null)
		{
			if (list.Count == 0)
			{
				stackPanel.Children.Add(U.T("Nikt z adresatów nie ma jeszcze konta. Przekaż rozkaz przez radio.", 14.0, "Bursztyn"));
			}
			else
			{
				stackPanel.Children.Add(U.T($"Adresaci: {list.Count}, przyjęło: {Enumerable.Count(list, (OdpD o) =>
				{
					switch (o.stan)
					{
					case "przyjęty":
					case "w toku":
					case "wykonany":
						return true;
					default:
						return false;
					}
				})}, wykonało: {Enumerable.Count(list, (OdpD o) => o.stan == "wykonany")}, nie może: {Enumerable.Count(list, (OdpD o) => o.stan == "odmowa")}", 14.0, "Mut", gruby: true).M(0.0, 2.0, 0.0, 4.0));
				foreach (OdpD item3 in list)
				{
					(string t, string k) tuple = St[item3.stan];
					string item = tuple.t;
					string item2 = tuple.k;
					UIElementCollection children3 = stackPanel.Children;
					UIElement[] array3 = new UIElement[3]
					{
						U.T(Widok.D.O(item3.konto)?.Nazwa ?? "?", 15.0, "Tekst", gruby: false, zawin: false),
						null,
						null
					};
					string text4 = Geo.Hm(item3.czas);
					string powod = item3.powod;
					array3[1] = U.T(item + ", " + text4 + ((powod != null && powod.Length > 0) ? (": " + item3.powod) : ""), 15.0, item2, item3.stan == "odmowa");
					array3[2] = ((!r.odwolany.HasValue && item3.stan != "wykonany" && item3.konto != Widok.D.ja.id) ? Radio(item3.konto) : null);
					children3.Add(U.Siatka("190,*,auto", null, array3).M(0.0, 2.0, 0.0, 2.0));
				}
			}
			if (!r.odwolany.HasValue)
			{
				stackPanel.Children.Add(U.P("Odwołaj rozkaz", "x", () =>
				{
					Okno.Ja.Zapytaj("Odwołać rozkaz?", r.tresc, "Odwołaj", (string _) => Widok.Api("rozkazy/" + r.id + "/odwolaj", new { }), grozne: true);
				}, Rodzaj.Duch).Poz(HorizontalAlignment.Left).M(-10.0, 4.0));
			}
		}
		return stackPanel;
		async Task Odp(string st, string p = "", string text5 = null)
		{
			await Widok.Api("rozkazy/" + r.id + "/odpowiedz", new
			{
				stan = st,
				powod = p,
				konto = (text5 ?? "")
			});
			po?.Invoke();
		}
		Przycisk Radio(string text5)
		{
			Przycisk przycisk = U.P("Przez radio", null, () =>
			{
				ComboBox c = U.Lista(new (string, string)[3]
				{
					("przyjęty", "Przyjął"),
					("wykonany", "Wykonał"),
					("odmowa", "Nie może")
				});
				TextBox pw = U.Tx("", "Opcjonalnie", 300);
				Okno.Ja.Dialog("Odpowiedź przez radio", "lacznosc", U.Pion(U.Pole("Odpowiedź", c), U.Pole("Uwagi", pw), U.Zawin(U.Pa("Zapisz", "ok", async () =>
				{
					await Odp(c.Wyb(), pw.Text, text5);
					Okno.Ja.ZamknijDialog();
				}, Rodzaj.Glowny), U.P("Anuluj", null, Okno.Ja.ZamknijDialog))));
			}, Rodzaj.Duch);
			przycisk.Padding = new Thickness(8.0, 2.0, 8.0, 3.0);
			przycisk.MinHeight = 28.0;
			przycisk.FontSize = 14.0;
			return przycisk;
		}
	}
}
