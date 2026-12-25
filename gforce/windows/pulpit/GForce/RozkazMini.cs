using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GForce;

public sealed class RozkazMini : StackPanel
{
	private static readonly (string k, string t)[] Gotowe = new (string, string)[5]
	{
		("Tutaj", "Kierujcie się do wskazanego miejsca."),
		("Przeszukać", "Przeszukajcie wskazane miejsce. Meldunek po zakończeniu."),
		("Czekać", "Zatrzymajcie się i czekajcie na dalsze rozkazy."),
		("Powrót", "Wracajcie do punktu zbiórki."),
		("Meldunek", "Zameldujcie położenie i sytuację.")
	};

	private readonly ComboBox doK = new ComboBox
	{
		FontFamily = Czcionki.Tekst
	};

	private readonly TextBox t = U.Tx("", "Co mają zrobić?", 2000, wiele: true);

	private readonly Przycisk[] pil;

	private readonly ContentControl cel = new ContentControl();

	private string dla = "wszyscy";

	private string obszar = "";

	private string miejsce = "";

	private string pilnosc = "rutynowy";

	private double? lat;

	private double? lon;

	private readonly bool naMapie;

	private readonly Action zamknij;

	private static Dane D => Sztab.D;

	private static Mapa M => Okno.Ja.Sztab.Mapa.M;

	public static void Otworz(string dla = null, string obszar = null, double? lat = null, double? lon = null, string tresc = null)
	{
		if (D.operacja?.stan != "trwa")
		{
			Okno.Ja.Komunikat("Rozkazy wydasz po rozpoczęciu operacji.", blad: true);
			return;
		}
		Sztab sztab = Okno.Ja.Sztab;
		string teraz = sztab.Teraz;
		if ((teraz == "sztab" || teraz == "mapa") ? true : false)
		{
			sztab.Mapa.PokazRozkaz(dla, obszar, lat, lon, tresc);
			return;
		}
		RozkazMini rozkazMini = new RozkazMini(naMapie: false, Okno.Ja.ZamknijDialog);
		rozkazMini.Ustaw(dla, obszar, lat, lon, tresc);
		Okno.Ja.Dialog("Rozkaz", "rozkazy", rozkazMini, 420.0);
	}

	public RozkazMini(bool naMapie, Action zamknij)
	{
		this.naMapie = naMapie;
		this.zamknij = zamknij;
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
				t.CaretIndex = x.Length;
			});
			przycisk.Padding = new Thickness(6.0, 2.0, 6.0, 3.0);
			przycisk.MinHeight = 28.0;
			przycisk.FontSize = 13.0;
			wrapPanel.Children.Add(przycisk.M(0.0, 0.0, 4.0, 5.0));
		}
		pil = new (string, string)[3]
		{
			("rutynowy", "Zwykły"),
			("pilny", "Pilny"),
			("natychmiast", "Natychmiast")
		}.Select(((string, string) tuple2) =>
		{
			Przycisk przycisk2 = U.P(tuple2.Item2, null, () =>
			{
				pilnosc = tuple2.Item1;
				Pil();
			});
			przycisk2.Tag = tuple2.Item1;
			przycisk2.Padding = new Thickness(4.0, 4.0, 4.0, 5.0);
			przycisk2.MinHeight = 34.0;
			return przycisk2;
		}).ToArray();
		doK.SelectionChanged += (object _, SelectionChangedEventArgs _) =>
		{
			string text = doK.Wyb();
			if (text != null)
			{
				dla = text;
			}
		};
		t.MinHeight = 62.0;
		t.MaxHeight = 120.0;
		t.PreviewKeyDown += async (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return && Keyboard.Modifiers == ModifierKeys.Control)
			{
				e.Handled = true;
				try
				{
					await Wydaj();
				}
				catch (BladApi bladApi)
				{
					Okno.Ja.Komunikat(bladApi.Message, blad: true);
				}
			}
		};
		Children.Add(doK.M(0.0, 0.0, 0.0, 8.0));
		Children.Add(wrapPanel);
		Children.Add(t.M(0.0, 1.0, 0.0, 8.0));
		Children.Add(cel);
		Children.Add(U.Siatka("*,5,*,5,*", null, pil[0], null, pil[1], null, pil[2]).M(0.0, 0.0, 0.0, 8.0));
		Children.Add(U.Pa("Wydaj rozkaz", "wyslij", Wydaj, Rodzaj.Glowny).Dymek("Wydaj rozkaz (Ctrl+Enter)"));
		Pil();
	}

	private void Pil()
	{
		Przycisk[] array = pil;
		foreach (Przycisk obj in array)
		{
			obj.Aktywny = (string)obj.Tag == pilnosc;
		}
	}

	public void Ustaw(string d, string o, double? la, double? lo, string tr)
	{
		if (d != null)
		{
			dla = d;
		}
		if (o != null)
		{
			obszar = o;
			if (t.Text == "" && o != "")
			{
				t.Text = "Kierujcie się do wskazanego obszaru.";
			}
		}
		if (la.HasValue)
		{
			Miejsce(la.Value, lo.Value);
		}
		if (tr != null)
		{
			t.Text = tr;
		}
		Odswiez();
		if (IsLoaded)
		{
			t.Focus();
			return;
		}
		Loaded += (object _, RoutedEventArgs _) =>
		{
			t.Focus();
		};
	}

	private void Miejsce(double la, double lo)
	{
		lat = la;
		lon = lo;
		obszar = "";
		miejsce = Geo.Mgrs(la, lo, 4);
		if (naMapie)
		{
			M.CelRozkazu = (la, lo);
			M.InvalidateVisual();
		}
		Cel();
	}

	public void Klik(string r, string id, double la, double lo)
	{
		if (r == "telefon")
		{
			TelD tl = D.telefony.Find((TelD x) => x.id == id);
			if (tl != null && D.konta.Any((Osoba x) => x.id == tl.konto && x.id != D.ja.id))
			{
				dla = "k:" + tl.konto;
				goto IL_0198;
			}
		}
		if (r == "jednostka")
		{
			dla = "j:" + id;
		}
		else if (r == "obszar" && D.obszary.Find((ObszarD x) => x.id == id)?.rodzaj == "sektor")
		{
			obszar = id;
			lat = (lon = null);
			M.CelRozkazu = null;
			Cel();
		}
		else
		{
			if (r == "punkt")
			{
				PunktD punktD = D.punkty.Find((PunktD x) => x.id == id);
				if (punktD != null)
				{
					Miejsce(punktD.lat, punktD.lon);
					miejsce = punktD.nazwa;
					Cel();
					goto IL_0198;
				}
			}
			if ((r == null || r == "obszar") ? true : false)
			{
				Miejsce(la, lo);
			}
		}
		goto IL_0198;
		IL_0198:
		Odswiez();
	}

	private void Cel()
	{
		string text = D.obszary.Find((ObszarD x) => x.id == obszar)?.nazwa;
		string text2 = text ?? (lat.HasValue ? miejsce : null);
		if (text2 == null)
		{
			cel.Content = (naMapie ? U.T("Kliknij na mapie miejsce, sektor albo osobę.", 14.0, "Mut").M(0.0, 0.0, 0.0, 8.0) : null);
			return;
		}
		cel.Content = U.Siatka("auto,*,auto", null, new Ikona((text != null) ? "sektor" : "punkt", 19.0).Kol("Bursztyn").M(0.0, 0.0, 8.0), U.T(text2, 15.0, "Tekst", gruby: true, zawin: false), U.P("", "x", () =>
		{
			obszar = "";
			lat = (lon = null);
			if (naMapie)
			{
				M.CelRozkazu = null;
				M.InvalidateVisual();
			}
			Cel();
		}, Rodzaj.Duch).Dymek("Bez miejsca")).M(0.0, -4.0, 0.0, 4.0);
	}

	public void Odswiez()
	{
		if (doK.IsDropDownOpen)
		{
			return;
		}
		string k = dla;
		doK.Items.Clear();
		foreach (var (tag, text) in new (string, string)[1] { ("wszyscy", "Wszyscy") }.Concat(from x in D.Drzewo()
			select ("j:" + x.j.id, nazwa: x.j.nazwa)).Concat(from osoba in D.konta
			where osoba.stan == "aktywne" && osoba.id != D.ja.id
			select ("k:" + osoba.id, Nazwa: osoba.Nazwa)))
		{
			doK.Items.Add(new ComboBoxItem
			{
				Tag = tag,
				Content = "Dla: " + text,
				FontFamily = Czcionki.Tekst
			});
		}
		doK.Ustaw(k);
		if (doK.SelectedItem == null)
		{
			doK.SelectedIndex = 0;
		}
		Cel();
	}

	private async Task Wydaj()
	{
		if (t.Text.Trim() == "")
		{
			throw new BladApi(400, "Napisz, co mają zrobić.");
		}
		JsonElement jsonElement = await Klient.Api("rozkazy", new
		{
			rodzaj = "FRAGO",
			pilnosc = pilnosc,
			dokogo = dla,
			tresc = t.Text,
			obszar = obszar,
			lat = lat,
			lon = lon,
			miejsce = (lat.HasValue ? miejsce : "")
		});
		string text = D.Adresat(dla);
		zamknij();
		Okno.Ja.Komunikat(U.Kod("FRAGO", jsonElement.GetProperty("numer").GetInt32()) + " wysłany: " + text);
		await Okno.Ja.Sztab.Pobierz();
	}
}
