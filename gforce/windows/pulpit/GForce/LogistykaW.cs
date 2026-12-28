using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace GForce;

public sealed class LogistykaW : Widok
{
	private readonly StackPanel s = new StackPanel();

	private static readonly (string k, string t)[] Kl = new (string, string)[6]
	{
		("gotowosc", "Gotowość"),
		("woda", "Woda"),
		("zywnosc", "Żywność"),
		("paliwo", "Paliwo"),
		("baterie", "Baterie"),
		("medyczne", "Medyczne")
	};

	public LogistykaW()
	{
		Margin = new Thickness(8.0);
		Children.Add(U.Panel("Zaopatrzenie i gotowość", "logistyka", s, null, przewijaj: true, 16.0));
	}

	private static string W(Jednostka j, string k)
	{
		return k switch
		{
			"gotowosc" => j.gotowosc, 
			"woda" => j.woda, 
			"zywnosc" => j.zywnosc, 
			"paliwo" => j.paliwo, 
			"baterie" => j.baterie, 
			_ => j.medyczne, 
		};
	}

	public override void Odswiez()
	{
		s.Children.Clear();
		if (Widok.D.Dowodzi)
		{
			MagSkrot m = Widok.D.magazyn;
			bool pilne = m != null && m.pilne > 0;
			s.Children.Add(U.Siatka("auto,*", null, U.P("Magazyn, pojazdy, apteczki", "logistyka", MagazynW.Pokaz, Rodzaj.Glowny), U.T(m == null ? "" : (pilne ? $"Pilne: {m.pilne}. " : "") + ((m.uwagi > 0) ? $"Do sprawdzenia: {m.uwagi}." : (pilne ? "" : "Terminy i stany w porządku.")), 16.0, pilne ? "Czerwony" : ((m != null && m.uwagi > 0) ? "Bursztyn" : "Mut"), gruby: true).M(14.0).Srodek()).M(0.0, 0.0, 0.0, 14.0));
		}
		if (Widok.D.jednostki.Count == 0)
		{
			s.Children.Add(U.T("Najpierw dodaj formacje w zakładce Formacje.", 16.0, "Mut"));
			return;
		}
		UniformGrid uniformGrid = new UniformGrid
		{
			Rows = 1,
			Margin = new Thickness(0.0, 0.0, 0.0, 16.0)
		};
		(string, string)[] kl = Kl;
		for (int i = 0; i < kl.Length; i++)
		{
			(string, string) tuple = kl[i];
			string k = tuple.Item1;
			string item = tuple.Item2;
			int num = Enumerable.Count(Widok.D.jednostki, (Jednostka j2) =>
			{
				string text = W(j2, k);
				return (text == "czerwony" || text == "czarny") ? true : false;
			});
			int num2 = Enumerable.Count(Widok.D.jednostki, (Jednostka j2) => W(j2, k) == "zolty");
			UIElementCollection children = uniformGrid.Children;
			StackPanel e = U.Pion(U.T(item, 14.0, "Mut", gruby: true, zawin: false), U.N((num > 0) ? (num + " źle") : ((num2 > 0) ? (num2 + " uwaga") : "OK"), 20.0, (num > 0) ? "Czerwony" : ((num2 > 0) ? "Zolty" : "Zielony")));
			string pasek;
			if (num > 0)
			{
				pasek = "Czerwony";
			}
			else
			{
				pasek = ((num2 > 0) ? "Zolty" : "Zielony");
			}
			children.Add(U.Ramka(e, "Panel2", "Linia", 10.0, pasek).M(0.0, 0.0, 8.0));
		}
		s.Children.Add(uniformGrid);
		string kolumny = "2.2*,90," + string.Join(",", Kl.Select(((string k, string t) _) => "142"));
		List<UIElement> list = new List<UIElement>();
		list.Add(U.T("Formacja", 14.0, "Mut", gruby: true));
		list.Add(U.T("Osoby", 14.0, "Mut", gruby: true));
		list.AddRange(Kl.Select(((string k, string t) x) => U.T(x.t, 14.0, "Mut", gruby: true)));
		Grid e2 = U.Siatka(kolumny, null, list.ToArray());
		StackPanel stackPanel = new StackPanel
		{
			MinWidth = 1130.0
		};
		stackPanel.Children.Add(e2.M(8.0, 0.0, 8.0, 6.0));
		foreach (var item3 in Widok.D.Drzewo())
		{
			Jednostka j = item3.j;
			int item2 = item3.p;
			List<UIElement> list2 = new List<UIElement>();
			list2.Add(U.Poziom(new Symbol(j, 32.0).M(item2 * 16, 0.0, 10.0), U.T(j.nazwa, 16.0, "Tekst", gruby: true, zawin: false)));
			list2.Add(U.T(Widok.D.Suma(j).opis, 16.0, Widok.D.Suma(j).brak ? "Bursztyn" : "Tekst", gruby: true, zawin: false));
			list2.AddRange(Kl.Select(((string k, string t) x) => JednostkiW.Kolory(j, x.k, W(j, x.k), wolno: true, 28.0)));
			Grid e3 = U.Siatka(kolumny, null, list2.ToArray());
			stackPanel.Children.Add(U.Ramka(e3, "Panel2", "Linia", 6.0).M(0.0, 0.0, 0.0, 3.0));
		}
		s.Children.Add(new ScrollViewer
		{
			Content = stackPanel,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Focusable = false
		});
		s.Children.Add(U.T("Z: pełny zapas, Ż: ograniczony, C: krytyczny, –: brak. Kliknij pole, aby zmienić.", 14.0, "Mut").M(0.0, 10.0));
	}
}
