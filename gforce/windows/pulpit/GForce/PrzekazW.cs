using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace GForce;

public class PrzekD
{
	public string nr { get; set; }

	public string sluzba { get; set; }

	public string przyjmuje { get; set; }

	public string autor { get; set; }

	public long czas { get; set; }
}

/// <summary>Protokół przekazania: cała dokumentacja operacji dla policji, straży albo innej służby. Program niczego sam nie wysyła.</summary>
public abstract class PrzekazW : Widok
{
	public static async Task Pokaz(string id, string nazwa)
	{
		List<PrzekD> byly = (await Klient.Api("przekazanie/" + id)).GetProperty("lista").Deserialize<List<PrzekD>>(Klient.J);
		TextBox sl = U.Tx("", "np. Komenda Powiatowa Policji", 120);
		TextBox pr = U.Tx("", "stopień, imię i nazwisko (można wpisać ręcznie na wydruku)", 120);
		TextBox od = U.Tx(D.ja.Nazwa, "", 120);
		TextBox us = U.Tx("", "co ustalono, co znaleziono", 3000, wiele: true);
		TextBox za = U.Tx("", "co zostało do zrobienia", 3000, wiele: true);
		CheckBox zd = U.Ptak("Dołącz zdjęcia", v: true);
		StackPanel l = U.Pion(U.T("Powstanie protokół z miejscem na podpisy, a za nim mapa, sektory, ludzie, alarmy, rozkazy, meldunki, zdjęcia i dziennik. Bez czatu i bez wewnętrznej oceny.", 15.0, "Mut").M(0.0, 0.0, 0.0, 12.0), U.Pole("Służba", sl), U.Pole("Przyjmuje", pr), U.Pole("Przekazuje", od), U.Pole("Ustalenia", us), U.Pole("Co trzeba zrobić dalej", za), zd.M(0.0, 6.0));
		if (byly.Count > 0)
		{
			l.Children.Add(U.T("Wydane protokoły", 16.0, "Tekst", gruby: true).M(0.0, 10.0));
			foreach (PrzekD x in byly)
			{
				l.Children.Add(U.Wiersz("nr " + x.nr + ", " + x.sluzba, Geo.Dhm(x.czas) + ", " + x.autor));
			}
		}
		Okno.Ja.Dialog("Przekaż służbom: " + nazwa, "tarcza", U.Pion(new ScrollViewer
		{
			Content = l,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			MaxHeight = 580.0
		}, U.Zawin(U.Pa("Utwórz protokół", "ok", async () =>
		{
			JsonElement r = await Klient.Api("przekazanie/" + id, new
			{
				sluzba = sl.Text,
				przyjmuje = pr.Text,
				przekazuje = od.Text,
				ustalenia = us.Text,
				zalecenia = za.Text,
				zdjecia = zd.IsChecked == true
			});
			string nr = r.GetProperty("numer").GetString();
			if (DziennikW.Zachowaj(r, "Protokół", "Protokół " + nr + " zapisany. W przeglądarce kliknij „Drukuj albo zapisz PDF”. Wydrukuj dwa egzemplarze."))
			{
				Okno.Ja.ZamknijDialog();
			}
			else
			{
				Okno.Ja.Komunikat("Protokół " + nr + " dostał numer, ale plik nie został zapisany. Następny dostanie nowy numer.", blad: true);
			}
		}, Rodzaj.Glowny), U.P("Zamknij", null, Okno.Ja.ZamknijDialog)).M(0.0, 12.0)), 640.0);
	}
}
