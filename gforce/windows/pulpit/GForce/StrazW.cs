using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace GForce;

public class StrazD
{
	public long teraz { get; set; }
	public bool wl { get; set; }
	public int cisza { get; set; }
	public int bezruch { get; set; }
	public int zmiana { get; set; }
	public Dictionary<string, int> pokrycie { get; set; } = new();
	public List<StrazO> ludzie { get; set; } = new();
}

public class StrazO
{
	public string id { get; set; }
	public string nazwa { get; set; }
	public long kontakt { get; set; }
	public long stoi { get; set; }
	public long wterenie { get; set; }
	public long odpoczywa { get; set; }
	public string alarm { get; set; } = "";
	public string opis { get; set; } = "";
	public double? lat { get; set; }
	public double? lon { get; set; }
}

/// <summary>Okno „Strażnik ratowników”: kto zamilkł, kto się nie rusza, kogo zmienić.</summary>
public abstract class StrazW : Widok
{
	public static async Task<StrazD> Pobierz() => (await Klient.Api("straz")).Deserialize<StrazD>(Klient.J);

	public static async Task Zrob(string id, string co, string rodzaj = "")
	{
		await Klient.Api("straz/" + id + "/" + co, new { rodzaj });
		await Okno.Ja.Sztab.Straznik();
	}

	private static string Ile(long ms)
	{
		TimeSpan t = TimeSpan.FromMilliseconds(Math.Max(0, ms));
		return t.TotalHours < 2 ? (int)t.TotalMinutes + " min" : $"{(int)t.TotalHours} h {t.Minutes:00} min";
	}

	public static void Pokaz() => Rob(async () => Buduj(await Pobierz()));

	private static void Buduj(StrazD s)
	{
		StackPanel lista = new StackPanel(); string znak = null;
		StackPanel tresc = U.Pion(U.T("Program ostrzega, gdy ktoś zamilknie, długo się nie rusza albo za długo jest w terenie. Brak ostrzeżenia nie znaczy, że wszystko jest w porządku.", 15.0, "Mut").M(0.0, 0.0, 0.0, 12.0),
			U.P("Kiedy ostrzegać", "zegar", () => { Ustawienia(s); }).Poz(HorizontalAlignment.Left).M(0.0, 0.0, 0.0, 14.0), lista);
		Okno.Ja.Dialog("Strażnik ratowników", "tarcza", tresc, 640.0);
		Rysuj();
		DispatcherTimer z = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4.0) };
		z.Tick += async delegate
		{
			if (!tresc.IsVisible) { z.Stop(); return; }
			try { s = await Pobierz(); Rysuj(); } catch (BladApi) { }
		};
		z.Start();

		void Rysuj()
		{
			string n = JsonSerializer.Serialize(s.ludzie) + s.teraz / 30000; if (n == znak) return; znak = n;
			lista.Children.Clear();
			if (s.ludzie.Count == 0) lista.Children.Add(U.T("Nikogo nie ma teraz w terenie.", 16.0, "Mut"));
			foreach (StrazO x in s.ludzie.OrderBy(x => x.alarm == "" ? 1 : 0))
			{
				string op = x.odpoczywa > 0 ? "odpoczywa od " + Geo.Hm(x.odpoczywa) : "w terenie " + Ile(s.teraz - x.wterenie) + ", kontakt " + (x.kontakt > 0 ? Geo.Hm(x.kontakt) : "żaden") + (x.stoi > 0 && s.teraz - x.stoi > 120000 ? ", w miejscu od " + Geo.Hm(x.stoi) : "");
				lista.Children.Add(U.Ramka(U.Pion(U.T(x.alarm != "" ? x.opis : x.nazwa, 16.0, "Tekst", gruby: true), U.T(op, 14.0, "Mut").M(0.0, 0.0, 0.0, 6.0), Przyciski(x, async () => { s = await Pobierz(); Rysuj(); })), "Panel2", "Linia", 10.0, x.alarm != "" ? "Bursztyn" : null).M(0.0, 0.0, 0.0, 6.0));
			}
		}
	}

	private static UIElement Przyciski(StrazO x, Func<Task> po) => U.Zawin(
		x.alarm != "" ? U.Pa("Sprawdzone", "ok", async () => { await Zrob(x.id, "ok", x.alarm); await po(); }, Rodzaj.Glowny) : null,
		x.lat.HasValue && x.lon.HasValue ? U.P("Pokaż na mapie", "mapa", () => { Okno.Ja.ZamknijDialog(); Widok.S.Idz("mapa"); Widok.S.Mapa.M.Idz(x.lat.Value, x.lon.Value, 16.5); }) : null,
		U.Pa(x.odpoczywa > 0 ? "Wraca do operacji" : "Na odpoczynek", "ponow", async () => { await Zrob(x.id, x.odpoczywa > 0 ? "powrot" : "odpoczynek"); await po(); }));

	/// <summary>Bursztynowy pasek nad treścią, pod czerwonymi alarmami.</summary>
	public static UIElement Pasek(StrazO x)
	{
		Border p = new Border { Padding = new Thickness(16.0, 5.0, 12.0, 5.0), Child = U.Siatka("auto,*,auto", null, new Ikona("zegar", 22.0).Kol("NaAktywnym").M(0.0, 0.0, 12.0), U.T(x.opis, 16.0, "NaAktywnym", gruby: true, zawin: false).Srodek(), U.Poziom(
			x.lat.HasValue && x.lon.HasValue ? U.P("Pokaż", "mapa", () => { Widok.S.Idz("mapa"); Widok.S.Mapa.M.Idz(x.lat.Value, x.lon.Value, 16.5); }).M(0.0, 0.0, 6.0) : null, U.Pa("Sprawdzone", "ok", () => Zrob(x.id, "ok", x.alarm)))) };
		p.SetResourceReference(Border.BackgroundProperty, "Bursztyn");
		return p;
	}

	private static void Ustawienia(StrazD s)
	{
		CheckBox wl = U.Ptak("Pilnuj ratowników", s.wl);
		TextBox c = U.Tx(s.cisza.ToString(), "15", 3), b = U.Tx(s.bezruch.ToString(), "20", 3), z = U.Tx(s.zmiana.ToString(), "6", 2);
		Okno.Ja.Dialog("Kiedy ostrzegać", "zegar", U.Pion(wl.M(0.0, 0.0, 0.0, 10.0), U.Pole("Brak kontaktu (minuty)", c), U.Pole("Bez ruchu (minuty)", b), U.Pole("Czas na zmianę (godziny)", z), U.Zawin(U.Pa("Zapisz", "ok", async () =>
		{
			if (!int.TryParse(c.Text, out int cc) || !int.TryParse(b.Text, out int bb) || !int.TryParse(z.Text, out int zz)) throw new BladApi(400, "Wpisz same liczby.");
			await Klient.Api("straz/ustaw", new { wl = wl.IsChecked == true, cisza = cc, bezruch = bb, zmiana = zz });
			Pokaz();
		}, Rodzaj.Glowny), U.P("Wróć", null, Pokaz)).M(0.0, 10.0)), 420.0);
	}

	/// <summary>Zapis mapy okolicy na dysk, żeby działała bez internetu.</summary>
	public static void Wyjazd()
	{
		Mapa m = Widok.S.Mapa.M; double la = m.Lat, lo = m.Lon;
		ComboBox w = U.Lista(new (string, string)[2] { ("orto", "Ortofotomapa"), ("topo", "Topograficzna") }, m.Warstwa), km = U.Lista(new (string, string)[3] { ("2", "2 km, najdokładniej"), ("5", "5 km"), ("10", "10 km, mniej dokładnie") }, "5");
		TextBlock st = U.T("Zrób to przed wyjazdem, gdy masz internet. Zapisany teren będzie widać na tym komputerze także bez sieci.", 15.0, "Mut");
		Okno.Ja.Dialog("Mapa na wyjazd", "mapa", U.Pion(st.M(0.0, 0.0, 0.0, 12.0), U.Wiersz("Środek", Geo.Mgrs(la, lo)), U.Pole("Podkład", w), U.Pole("Odległość od środka mapy", km), U.Zawin(U.Pa("Pobierz", "ok", async () =>
		{
			var (ok, razem) = await Mapa.ZapiszOkolice(w.Wyb(), la, lo, int.Parse(km.Wyb()), (int a, int b) => { st.Text = $"Pobrano {a} z {b}. Zamknięcie okna przerwie pobieranie."; return st.IsVisible; });
			st.Text = ok == razem ? "Gotowe. Cały teren jest na dysku." : $"Pobrano {ok} z {razem}. Sprawdź internet i wolne miejsce, potem kliknij „Pobierz” jeszcze raz."; st.Kol(ok == razem ? "Zielony" : "Bursztyn");
		}, Rodzaj.Glowny), U.P("Zamknij", null, Okno.Ja.ZamknijDialog)).M(0.0, 10.0)), 460.0);
	}
}
