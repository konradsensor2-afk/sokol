using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace GForce;

public sealed class EdytorScen : Grid
{
	private readonly List<(TextBox t, TextBox p)> zad = new List<(TextBox, TextBox)>();

	private readonly List<(TextBox m, TextBox t, CheckBox f)> wyd = new List<(TextBox, TextBox, CheckBox)>();

	private readonly StackPanel zadL = new StackPanel();

	private readonly StackPanel wydL = new StackPanel();

	private readonly TextBlock mapa = U.T("", 15.0, "Mut");

	public EdytorScen(ScenD s, string id, Action powrot)
	{
		EdytorScen edytorScen = this;
		TextBox ty = U.Tx(s.tytul, "np. Nocny konwój");
		TextBox kr = U.Tx(s.kryptonim, "np. NOCNY KONWÓJ", 40);
		TextBox pod = U.Tx(s.podtytul, "Jedno zdanie zachęty", 100);
		TextBox lim = U.Tx(s.limit.ToString(), "", 4);
		TextBox pr = U.Tx(s.promien.ToString(), "", 6);
		TextBox lu = U.Tx(s.ludzie, "np. 10–40 osób, dwie strony", 80);
		TextBox fab = U.Tx(s.fabula, "Co się stało i o co toczy się gra?", 4000, wiele: true);
		TextBox prz = U.Tx(s.przygotowanie, "Rekwizyty, oznaczenia stron, ustalenia z właścicielem terenu", 4000, wiele: true);
		IEnumerable<(string, string)> z = new string[3] { "łatwa", "średnia", "trudna" }.Select((string x) => (x, x));
		string trudnosc = s.trudnosc;
		ComboBox tr = U.Lista(z, (trudnosc != null && trudnosc.Length > 0) ? s.trudnosc : "średnia");
		fab.MinHeight = 120.0;
		Dictionary<string, string> dictionary = new Dictionary<string, string>
		{
			["sytuacja"] = "Strona przeciwna, teren, pogoda",
			["silywlasne"] = "Strona własna: formacje i ich możliwości"
		};
		Dictionary<string, TextBox> roz = new Dictionary<string, TextBox>();
		StackPanel stackPanel = new StackPanel();
		string text = "";
		(string, string, string)[] akapity = MisjeW.Akapity;
		for (int num = 0; num < akapity.Length; num++)
		{
			var (text2, defaultValue, text3) = akapity[num];
			if (text3 != text)
			{
				text = text3;
				stackPanel.Children.Add(U.N(text3 + ". " + MisjeW.Punkt5[int.Parse(text3)], 18.0, "Bursztyn").M(0.0, 6.0, 0.0, 8.0));
			}
			TextBox textBox = (roz[text2] = U.Tx(s.rozkaz.GetValueOrDefault(text2), "", 3000, wiele: true));
			TextBox textBox3 = textBox;
			TextBox textBox4 = textBox3;
			textBox3 = textBox4;
			bool flag;
			switch (text2)
			{
			case "pierwotna":
			case "zapasowa":
			case "awaryjna":
			case "ostateczna":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			textBox3.MinHeight = (flag ? 38 : 74);
			stackPanel.Children.Add(U.Pole(dictionary.GetValueOrDefault(text2, defaultValue), textBox4));
		}
		foreach (ZadD zadanium in s.zadania)
		{
			Zad(zadanium.tekst, zadanium.pkt);
		}
		foreach (WydD wydarzenium in s.wydarzenia)
		{
			Wyd(wydarzenium.min, wydarzenium.tekst, wydarzenium.falszywe);
		}
		if (zad.Count == 0)
		{
			Zad();
		}
		Stan(s);
		Grid e = U.Siatka("auto,*,auto", null, U.P("Wróć", "lewo", powrot), U.N((id == null) ? "NOWY SCENARIUSZ" : "EDYCJA SCENARIUSZA", 26.0).M(18.0), U.Pa("Zapisz scenariusz", "ok", Zapisz, Rodzaj.Glowny));
		StackPanel tresc = U.Pion(U.Pole("Tytuł", ty), U.Siatka("*,12,*", null, U.Pole("Kryptonim", kr), null, U.Pole("Trudność", tr)), U.Pole("Podtytuł", pod), U.Siatka("*,12,*", null, U.Pole("Limit czasu w minutach", lim), null, U.Pole("Promień rejonu w metrach", pr)), U.Pole("Uczestnicy", lu), U.Pole("Opis sytuacji", fab), U.Pole("Przygotowanie", prz), U.Kreska(8.0), U.T("Zadania i punkty", 16.0, "Tekst", gruby: true).M(0.0, 0.0, 0.0, 6.0), zadL, U.P("Dodaj zadanie", "plus", () =>
		{
			edytorScen.Zad();
		}).Poz(HorizontalAlignment.Left).M(0.0, 0.0, 0.0, 14.0), U.T("Wydarzenia: minuta, treść, czy to fałszywa informacja", 16.0, "Tekst", gruby: true).M(0.0, 0.0, 0.0, 6.0), wydL, U.P("Dodaj wydarzenie", "plus", () =>
		{
			edytorScen.Wyd();
		}).Poz(HorizontalAlignment.Left).M(0.0, 0.0, 0.0, 14.0), U.Kreska(8.0), U.T("Punkty i sektory", 16.0, "Tekst", gruby: true).M(0.0, 0.0, 0.0, 4.0), mapa.M(0.0, 0.0, 0.0, 8.0), U.P("Weź rozstawienie z mapy", "mapa", () =>
		{
			if (s.ZMapy(Sztab.D))
			{
				edytorScen.Stan(s);
				Okno.Ja.Komunikat("Przejęto punkty i sektory z mapy.");
			}
			else
			{
				Okno.Ja.Komunikat("Najpierw załóż operację ze współrzędnymi i ustaw punkty na mapie.", blad: true);
			}
		}).Poz(HorizontalAlignment.Left));
		Children.Add(U.Siatka("*", "auto,*", e.M(4.0, 2.0, 4.0, 10.0), U.Siatka("*,8,1*", null, U.Panel("Opis, zadania i wydarzenia", "misje", tresc, null, przewijaj: true, 18.0), null, U.Panel("Rozkaz operacyjny", "rozkazy", stackPanel, null, przewijaj: true, 18.0))));
		async Task Zapisz()
		{
			s.tytul = ty.Text;
			s.kryptonim = kr.Text;
			s.podtytul = pod.Text;
			s.limit = I(lim, 60);
			s.promien = I(pr, 1000);
			s.ludzie = lu.Text;
			s.trudnosc = tr.Wyb();
			s.fabula = fab.Text;
			s.przygotowanie = prz.Text;
			s.rozkaz = roz.ToDictionary((KeyValuePair<string, TextBox> x) => x.Key, (KeyValuePair<string, TextBox> x) => x.Value.Text);
			s.zadania = (from tuple2 in edytorScen.zad
				where tuple2.t.Text.Trim() != ""
				select new ZadD
				{
					tekst = tuple2.t.Text,
					pkt = I(tuple2.p, 0)
				}).ToList();
			s.wydarzenia = (from tuple2 in edytorScen.wyd
				where tuple2.t.Text.Trim() != ""
				select new WydD
				{
					min = I(tuple2.m, 0),
					tekst = tuple2.t.Text,
					falszywe = (tuple2.f.IsChecked == true)
				}).ToList();
			await Klient.Api("scenariusze" + ((id == null) ? "" : ("/" + id)), s);
			await Okno.Ja.Sztab.Pobierz();
			Okno.Ja.Komunikat("Scenariusz zapisany.");
			powrot();
			static int I(TextBox t, int d)
			{
				if (!int.TryParse(t.Text, out var result))
				{
					return d;
				}
				return result;
			}
		}
	}

	private void Stan(ScenD s)
	{
		mapa.Text = ((s.punkty.Count + s.obszary.Count == 0) ? "Brak. Możesz je dodać po wczytaniu scenariusza albo przejąć z mapy bieżącej operacji." : $"Punkty: {s.punkty.Count}, sektory i strefy: {s.obszary.Count}. Ustawią się wokół wybranego miejsca.");
	}

	private void Zad(string t = "", int p = 10)
	{
		TextBox textBox = U.Tx(t, "Treść zadania", 300);
		TextBox textBox2 = U.Tx(p.ToString(), "pkt", 4);
		(TextBox a, TextBox b) w = (a: textBox, b: textBox2);
		zad.Add(w);
		Grid r = null;
		r = U.Siatka("*,6,64,6,auto", null, textBox, null, textBox2, null, U.P("", "kosz", () =>
		{
			zad.Remove(w);
			zadL.Children.Remove(r);
		}).Dymek("Usuń zadanie"));
		zadL.Children.Add(r.M(0.0, 0.0, 0.0, 6.0));
	}

	private void Wyd(int m = 10, string t = "", bool f = false)
	{
		TextBox textBox = U.Tx(m.ToString(), "min", 4);
		TextBox textBox2 = U.Tx(t, "Treść wydarzenia", 500);
		CheckBox checkBox = U.Ptak("fałszywe", f);
		(TextBox a, TextBox b, CheckBox c) w = (a: textBox, b: textBox2, c: checkBox);
		wyd.Add(w);
		Grid r = null;
		r = U.Siatka("58,6,*,8,auto,6,auto", null, textBox, null, textBox2, null, checkBox, null, U.P("", "kosz", () =>
		{
			wyd.Remove(w);
			wydL.Children.Remove(r);
		}).Dymek("Usuń wydarzenie"));
		wydL.Children.Add(r.M(0.0, 0.0, 0.0, 6.0));
	}
}
