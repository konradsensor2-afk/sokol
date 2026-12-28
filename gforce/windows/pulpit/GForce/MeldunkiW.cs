using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace GForce;

public sealed class MeldunkiW : Widok
{
	private static readonly Dictionary<string, (string op, (string k, string t)[] p)> F = new Dictionary<string, (string, (string, string)[])>
	{
		["SITREP"] = ("Meldunek o sytuacji", new (string, string)[4]
		{
			("sytuacja", "Sytuacja"),
			("dzialania", "Wykonane i trwające działania"),
			("potrzeby", "Potrzeby"),
			("zamiar", "Co dalej")
		}),
		["SALUTE"] = ("Meldunek z obserwacji", new (string, string)[6]
		{
			("ile", "Ile (osób, pojazdów)"),
			("dzialanie", "Co robią"),
			("miejsce", "Gdzie"),
			("kto", "Kto, znaki szczególne"),
			("czas", "Kiedy"),
			("wyposazenie", "Wyposażenie")
		}),
		["MEDEVAC"] = ("Ewakuacja medyczna, 9 linii", new (string, string)[9]
		{
			("l1", "1. Miejsce podjęcia (współrzędne)"),
			("l2", "2. Częstotliwość i znak wywoławczy"),
			("l3", "3. Liczba poszkodowanych i pilność"),
			("l4", "4. Potrzebny sprzęt"),
			("l5", "5. Leżący i chodzący"),
			("l6", "6. Zagrożenia w miejscu podjęcia"),
			("l7", "7. Oznaczenie miejsca"),
			("l8", "8. Kim są poszkodowani"),
			("l9", "9. Teren i przeszkody")
		}),
		["LOGSTAT"] = ("Stan zaopatrzenia", new (string, string)[6]
		{
			("woda", "Woda"),
			("zywnosc", "Żywność"),
			("paliwo", "Paliwo"),
			("baterie", "Baterie"),
			("medyczne", "Środki medyczne"),
			("potrzeby", "Najpilniejsze potrzeby")
		}),
		["NFC"] = ("Odczyt znacznika NFC", new (string, string)[4]
		{
			("znacznik", "Znacznik"),
			("tresc", "Treść"),
			("stan", "Status w rejestrze"),
			("nazwa", "Nazwa przypisana")
		}),
		["RAPORT"] = ("Raport z działań", new (string, string)[4]
		{
			("przebieg", "Przebieg"),
			("problemy", "Problemy"),
			("wnioski", "Wnioski"),
			("osoby", "Osób na koniec")
		})
	};

	private readonly ComboBox rodz = U.Lista(F.Where((KeyValuePair<string, (string op, (string k, string t)[] p)> x) =>
	{
		string key = x.Key;
		return (!(key == "NFC") && !(key == "RAPORT")) || 1 == 0;
	}).Select((KeyValuePair<string, (string op, (string k, string t)[] p)> x) =>
	{
		KeyValuePair<string, (string, (string, string)[])> keyValuePair = x;
		string key = keyValuePair.Key;
		keyValuePair = x;
		return (Key: key, op: keyValuePair.Value.Item1);
	}));

	private readonly StackPanel pola = new StackPanel();

	private readonly StackPanel l = new StackPanel();

	private readonly Dictionary<string, TextBox> t = new Dictionary<string, TextBox>();

	private readonly Wsp w = Wsp.Pole(null, null, "Położenie (opcjonalnie)");

	public MeldunkiW()
	{
		Margin = new Thickness(8.0);
		rodz.SelectionChanged += delegate
		{
			Form();
		};
		Grid element = U.Siatka("410,8,*", null, U.Panel("Nowy meldunek", "meldunki", U.Pion(U.Pole("Wzór", rodz), pola, w, U.Pa("Wyślij meldunek", "wyslij", Wyslij, Rodzaj.Glowny)), null, przewijaj: true, 18.0), null, U.Panel("Meldunki", "lista", l));
		Children.Add(element);
		Form();
	}

	private void Form()
	{
		pola.Children.Clear();
		t.Clear();
		string text = rodz.Wyb();
		if (text == "MEDEVAC")
		{
			pola.Children.Add(U.Ramka(U.T("Prawdziwy wypadek: najpierw zadzwoń pod 112.", 15.0, "Tekst", gruby: true), "Panel2", "Linia", 10.0, "Czerwony").M(0.0, 0.0, 0.0, 12.0));
		}
		(string, string)[] item = F[text].p;
		for (int i = 0; i < item.Length; i++)
		{
			(string, string) tuple = item[i];
			string item2 = tuple.Item1;
			string item3 = tuple.Item2;
			TextBox textBox = U.Tx("", "", 600);
			t[item2] = textBox;
			pola.Children.Add(U.Pole(item3, textBox));
		}
	}

	private async Task Wyslij()
	{
		(double, double)? wartosc = w.Wartosc;
		if (!wartosc.HasValue && w.T.Text.Trim() != "")
		{
			throw new BladApi(400, "Nie rozpoznaję współrzędnych.");
		}
		await Widok.Api("meldunki", new
		{
			rodzaj = rodz.Wyb(),
			pola = t.ToDictionary((KeyValuePair<string, TextBox> x) => x.Key, (KeyValuePair<string, TextBox> x) => x.Value.Text),
			lat = wartosc?.Item1,
			lon = wartosc?.Item2
		});
		Form();
		w.T.Text = "";
		Okno.Ja.Komunikat("Meldunek wysłany.");
	}

	public override void Odswiez()
	{
		l.Children.Clear();
		if (Widok.D.meldunki.Count == 0)
		{
			l.Children.Add(U.T((Widok.D.operacja?.stan == "trwa") ? "Nie ma jeszcze meldunków." : "Meldunki działają podczas operacji.", 16.0, "Mut"));
		}
		foreach (MeldD m in Widok.D.meldunki)
		{
			Osoba o = Widok.D.O(m.autor);
			StackPanel stackPanel = U.Pion(U.Siatka("*,auto", null, SztabW.Podpis(o, Widok.D.Je(m.jednostka)?.nazwa ?? "bez formacji", 46.0), U.Pion(U.Plakietka(U.Kod(m.rodzaj, m.numer), (m.rodzaj == "MEDEVAC") ? "Czerwony" : "Swoj", m.rodzaj == "MEDEVAC").Poz(HorizontalAlignment.Right), U.T(Geo.Dtg(m.czas), 14.0, "Mut", gruby: false, zawin: false).M(0.0, 4.0))));
			(string, string)[] item = F[m.rodzaj].p;
			for (int i = 0; i < item.Length; i++)
			{
				(string, string) tuple = item[i];
				string item2 = tuple.Item1;
				string item3 = tuple.Item2;
				string valueOrDefault = m.Pola.GetValueOrDefault(item2);
				if (valueOrDefault != null && valueOrDefault.Length > 0)
				{
					stackPanel.Children.Add(U.Siatka("210,*", null, U.T(item3, 15.0, "Mut"), U.T(valueOrDefault, 16.0, "Tekst", gruby: true)).M(0.0, 6.0));
				}
			}
			double? lat = m.lat;
			if (lat.HasValue)
			{
				double la = lat.GetValueOrDefault();
				stackPanel.Children.Add(U.Poziom(U.Mono(Geo.Mgrs(la, m.lon.Value), 15.0, "Aktywny"), U.P("Pokaż", "mapa", () =>
				{
					Widok.S.Idz("mapa");
					Widok.S.Mapa.M.Idz(la, m.lon.Value, 16.0);
				}).M(12.0)).M(0.0, 8.0));
			}
			UIElementCollection children = stackPanel.Children;
			long? przyjeto = m.przyjeto;
			UIElement element;
			if (przyjeto.HasValue)
			{
				element = U.T(string.Concat("Przyjął ", str3: Geo.Hm(przyjeto.GetValueOrDefault()), str1: m.przyjal, str2: ", "), 14.0, "Zielony", gruby: true).M(0.0, 8.0);
			}
			else
			{
				element = (Widok.D.Dowodzi ? ((UIElement)U.Pa("Przyjmij meldunek", "ok", () => Widok.Api("meldunki/" + m.id, new { }), Rodzaj.Glowny).Poz(HorizontalAlignment.Left).M(0.0, 10.0)) : ((UIElement)U.T("Czeka na przyjęcie przez sztab", 14.0, "Bursztyn").M(0.0, 8.0)));
			}
			children.Add(element);
			l.Children.Add(U.Ramka(stackPanel, "Panel2", "Linia", 14.0, (m.rodzaj == "MEDEVAC") ? "Czerwony" : "Swoj").M(0.0, 0.0, 0.0, 10.0));
		}
	}
}
