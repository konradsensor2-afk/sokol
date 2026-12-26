using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace GForce;

public class OcenaK
{
	public string k { get; set; }

	public string t { get; set; }

	public int p { get; set; }
}

public class OcenaD
{
	public List<string[]> wyniki { get; set; } = new List<string[]>();

	public List<OcenaK> kryteria { get; set; } = new List<OcenaK>();

	public string dobrze { get; set; }

	public string poprawic { get; set; }

	public string autor { get; set; }
}

/// <summary>Wyniki zakończonej operacji policzone przez serwer i ocena, którą wpisuje człowiek. Program sam nikogo nie ocenia.</summary>
public abstract class OcenaW : Widok
{
	public static async Task Pokaz(string id, string nazwa)
	{
		OcenaD d = (await Klient.Api("ocena/" + id)).Deserialize<OcenaD>(Klient.J);
		StackPanel l = new StackPanel();
		foreach (string[] w in d.wyniki)
		{
			l.Children.Add(U.Wiersz(w[0], w[1]));
		}
		l.Children.Add(U.T("Ocena prowadzącego", 18.0, "Tekst", gruby: true).M(0.0, 16.0, 0.0, 6.0));
		Dictionary<string, ComboBox> p = new Dictionary<string, ComboBox>();
		foreach (OcenaK k in d.kryteria)
		{
			ComboBox c = U.Lista(new (string, string)[6] { ("0", "nie oceniam"), ("1", "1 – źle"), ("2", "2 – słabo"), ("3", "3 – wystarczająco"), ("4", "4 – dobrze"), ("5", "5 – bardzo dobrze") }, k.p.ToString());
			p[k.k] = c;
			l.Children.Add(U.Siatka("*,200", null, U.T(k.t).Srodek(), c).M(0.0, 3.0, 6.0, 3.0));
		}
		TextBox dob = U.Tx(d.dobrze ?? "", "", 2000, wiele: true);
		TextBox pop = U.Tx(d.poprawic ?? "", "", 2000, wiele: true);
		l.Children.Add(U.Pole("Co poszło dobrze", dob));
		l.Children.Add(U.Pole("Co poprawić", pop));
		if (d.autor != null)
		{
			l.Children.Add(U.T("Ostatnio ocenił: " + d.autor, 14.0, "Mut"));
		}
		Okno.Ja.Dialog("Wyniki i ocena: " + nazwa, "ok", U.Pion(new ScrollViewer
		{
			Content = l,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			MaxHeight = 600.0
		}, U.Zawin(U.Pa("Zapisz ocenę", "ok", async () =>
		{
			await Klient.Api("ocena/" + id, new
			{
				punkty = p.ToDictionary((KeyValuePair<string, ComboBox> x) => x.Key, (KeyValuePair<string, ComboBox> x) => int.Parse(x.Value.Wyb() ?? "0")),
				dobrze = dob.Text,
				poprawic = pop.Text
			});
			Okno.Ja.ZamknijDialog();
			Okno.Ja.Komunikat("Ocena zapisana. Będzie też w raporcie.");
		}, Rodzaj.Glowny), U.P("Zamknij", null, Okno.Ja.ZamknijDialog)).M(0.0, 12.0)), 640.0);
	}
}
