using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace GForce;

public sealed class Czat : Grid
{
	private readonly ComboBox kan = new ComboBox();

	private readonly StackPanel l = new StackPanel();

	private readonly ScrollViewer s;

	private readonly TextBox t = U.Tx("", "Napisz wiadomość", 1000);

	private string wyb = "wszyscy";

	private string slad = "";

	private bool ust;

	public Czat()
	{
		s = U.Przewin(l.M(12.0, 4.0, 8.0, 8.0));
		Przycisk przycisk = U.P("", "wyslij", () =>
		{
			Wyslij();
		}, Rodzaj.Glowny).Dymek("Wyślij");
		t.KeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return)
			{
				_ = Wyslij();
				e.Handled = true;
			}
		};
		Grid element = U.Siatka("*", "auto,*,auto", kan.M(10.0, 10.0, 10.0, 6.0), s, U.Siatka("*,6,auto", null, t, null, przycisk).M(10.0, 6.0, 10.0, 6.0));
		Children.Add(element);
		kan.FontFamily = Czcionki.Tekst;
		kan.SelectionChanged += delegate
		{
			if (!ust && kan.Wyb() != null)
			{
				wyb = kan.Wyb();
				slad = "";
				Odswiez();
			}
		};
	}

	public void Wybierz(string k)
	{
		wyb = k;
		slad = "";
		Odswiez();
		t.Focus();
	}

	private async Task Wyslij()
	{
		string text = t.Text.Trim();
		if (text == "")
		{
			return;
		}
		try
		{
			await Klient.Api("wiadomosci", new
			{
				kanal = wyb,
				tresc = text
			});
			t.Text = "";
			await Okno.Ja.Sztab.Pobierz();
		}
		catch (BladApi bladApi)
		{
			Okno.Ja.Komunikat(bladApi.Message, blad: true);
		}
	}

	public void Odswiez()
	{
		Dane d = Sztab.D;
		List<(string, string)> list = new List<(string, string)> { ("wszyscy", "Wszyscy") };
		if (d.Dowodzi)
		{
			list.Add(("sztab", "Tylko sztab"));
		}
		foreach (Jednostka item in d.jednostki)
		{
			if (d.Dowodzi || item.id == d.ja.jednostka)
			{
				list.Add(("j:" + item.id, item.nazwa));
			}
		}
		if (d.Dowodzi)
		{
			foreach (string item2 in (from q in (from q in d.telefony
					where !q.odlaczono.HasValue
					select "k:" + q.konto).Concat(from q in d.wiadomosci
					where q.kanal.StartsWith("k:")
					select q.kanal).Append(wyb.StartsWith("k:") ? wyb : null)
				where q != null && q != "k:" + d.ja.id
				select q).Distinct())
			{
				Dane dane = d;
				string text = item2;
				Osoba os = dane.O(text.Substring(2, text.Length - 2));
				if (os != null)
				{
					string text2 = d.telefony.Find((TelD q) => q.konto == os.id)?.znak;
					list.Add((item2, ((text2 != null) ? (text2 + ", ") : "") + os.Nazwa));
				}
			}
		}
		else
		{
			list.Insert(1, ("k:" + d.ja.id, "Sztab (tylko do mnie)"));
		}
		ust = true;
		kan.Items.Clear();
		foreach (var (tag, content) in list)
		{
			kan.Items.Add(new ComboBoxItem
			{
				Tag = tag,
				Content = content,
				FontFamily = Czcionki.Tekst
			});
		}
		kan.Ustaw(wyb);
		if (kan.SelectedItem == null)
		{
			kan.SelectedIndex = 0;
			wyb = "wszyscy";
		}
		ust = false;
		t.IsEnabled = d.operacja != null;
		List<WiadD> list2 = d.wiadomosci.Where((WiadD x) => x.kanal == wyb).ToList();
		string text3 = wyb + list2.Count + list2.LastOrDefault()?.id + d.konta.Sum((Osoba x) => x.fotowersja) + Motyw.Nocny;
		if (text3 == slad)
		{
			return;
		}
		slad = text3;
		l.Children.Clear();
		if (list2.Count == 0)
		{
			l.Children.Add(U.T((d.operacja == null) ? "Komunikator działa podczas operacji." : "Nie ma jeszcze wiadomości w tym kanale.", 15.0, "Mut").M(0.0, 8.0));
		}
		foreach (WiadD item3 in list2)
		{
			Osoba a = d.O(item3.autor);
			bool flag = item3.autor == d.ja.id;
			Portret p = new Portret(34.0)
			{
				Inicjaly = (a?.Inicjaly ?? "?")
			};
			p.Foto = Klient.Foto(a, () =>
			{
				p.Foto = Klient.Foto(a, () =>
				{
				});
			});
			UIElement[] array = new UIElement[3]
			{
				U.Siatka("*,auto", null, U.T(a?.Nazwa ?? "?", 13.0, flag ? "Aktywny" : "Bursztyn", gruby: true, zawin: false), U.T(Geo.Hm(item3.czas), 13.0, "Mut", gruby: false, zawin: false)),
				null,
				null
			};
			string tresc = item3.tresc;
			array[1] = ((tresc != null && tresc.Length > 0) ? U.T(item3.tresc, 15.0) : null);
			array[2] = Zalacznik.Z(item3.dod);
			Border border = U.Ramka(U.Pion(array), flag ? "OliwkaC" : "Panel2", "Linia", 8.0);
			border.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
			l.Children.Add(U.Siatka("auto,*", null, p, border).M(0.0, 0.0, 0.0, 9.0));
		}
		Dispatcher.BeginInvoke(new Action(s.ScrollToEnd), DispatcherPriority.Background);
	}
}
