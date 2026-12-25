using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace GForce;

public class RadioD
{
	public string sposob { get; set; }
	public string adres { get; set; }
	public bool rozkazy { get; set; }
	public bool polaczone { get; set; }
	public string blad { get; set; }
	public string nazwa { get; set; }
	public double freq { get; set; }
	public int sf { get; set; }
	public int bateria { get; set; }
	public bool pasmo { get; set; }
	public bool kanal { get; set; }
	public List<string> porty { get; set; } = new();
	public List<RadioOsD> ludzie { get; set; } = new();
	public List<RadioWiD> wiadomosci { get; set; } = new();
}

public class RadioOsD
{
	public string nazwa { get; set; }
	public long ostatnio { get; set; }
	public double? lat { get; set; }
	public double? lon { get; set; }
	public long pozt { get; set; }
}

public class RadioWiD
{
	public string id { get; set; }
	public string od { get; set; }
	public string tekst { get; set; }
	public long t { get; set; }
	public bool moja { get; set; }
	public string stan { get; set; }
	public double? lat { get; set; }
	public double? lon { get; set; }
	public long pozT { get; set; }
	public bool sos { get; set; }
	public long potw { get; set; }
}

/// <summary>Okno „Radio bez internetu”: podłączenie, kod QR kanału i wiadomości. SOS z radia pokazuje zwykłe okno alarmu.</summary>
public abstract class RadioW : Widok
{
	public static void Pokaz()
	{
		Widok.Rob(async () => Buduj(await Pobierz()));
	}

	private static async Task<RadioD> Pobierz() => (await Klient.Api("radio")).Deserialize<RadioD>(Klient.J);

	private static void Buduj(RadioD r)
	{
		TextBlock stan = U.T("", 16.0, "Tekst", gruby: true);
		StackPanel lista = new StackPanel();
		TextBox tekst = U.Tx("", "Wiadomość do wszystkich z radiem", 500);
		string znak = null;
		StackPanel tresc = U.Pion(stan.M(0.0, 0.0, 0.0, 12.0), U.Zawin(
			Widok.D.Admin ? U.P("Podłącz radio", "edycja", () => { Ustawienia(r); }, r.sposob == "" ? Rodzaj.Glowny : Rodzaj.Zwykly) : null,
			U.Pa("Kod QR dla zespołu", "qr", Kod)).M(0.0, 0.0, 0.0, 12.0),
			U.Pole("Napisz przez radio", tekst),
			U.Pa("Wyślij", "wyslij", async () =>
			{
				if (tekst.Text.Trim() == "") return;
				await Klient.Api("radio/wyslij", new { tekst = tekst.Text.Trim() });
				tekst.Text = ""; await Odswiez();
			}, Rodzaj.Glowny).Poz(HorizontalAlignment.Left).M(0.0, 6.0, 0.0, 14.0), lista);
		Okno.Ja.Dialog("Radio bez internetu (MeshCore)", "lacznosc", tresc, 640.0);
		Rysuj();
		DispatcherTimer z = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.0) };
		z.Tick += async delegate
		{
			if (!tresc.IsVisible) { z.Stop(); return; }
			try { await Odswiez(); } catch (BladApi e) { stan.Text = e.Message; }
		};
		z.Start();

		async Task Odswiez() { r = await Pobierz(); Rysuj(); }

		void Rysuj()
		{
			string s = JsonSerializer.Serialize(r); if (s == znak) return; znak = s;
			stan.Text = r.sposob == "" ? "Radio MeshCore przenosi krótkie wiadomości i SOS bez internetu i bez zasięgu telefonów. Podłącz je do komputera z serwerem."
				: !r.polaczone ? (string.IsNullOrEmpty(r.blad) ? "Łączę z radiem…" : r.blad)
				: $"Połączone: {r.nazwa}, {r.freq.ToString("0.000", CultureInfo.InvariantCulture)} MHz, SF{r.sf}" + (r.bateria > 0 ? $", bateria {(r.bateria / 1000.0).ToString("0.0", new CultureInfo("pl-PL"))} V" : "") + (r.pasmo ? "" : ". To nie jest pasmo dozwolone w Polsce. Ustaw w aplikacji MeshCore region europejski.");
			stan.Kol(r.sposob == "" ? "Mut" : r.polaczone && r.pasmo ? "Zielony" : "Bursztyn");
			lista.Children.Clear();
			lista.Children.Add(U.T("Kto się odezwał", 16.0, "Tekst", gruby: true).M(0.0, 0.0, 0.0, 6.0));
			if (r.ludzie.Count == 0) lista.Children.Add(U.T("Jeszcze nikt.", 15.0, "Mut"));
			foreach (RadioOsD o in r.ludzie) lista.Children.Add(U.Wiersz(o.nazwa, Geo.Hm(o.ostatnio) + (o.lat.HasValue && o.lon.HasValue ? ", " + Geo.Mgrs(o.lat.Value, o.lon.Value) + (o.pozt > 0 ? " z " + Geo.Hm(o.pozt) : "") : "")));
			lista.Children.Add(U.T("Wiadomości", 16.0, "Tekst", gruby: true).M(0.0, 14.0, 0.0, 6.0));
			if (r.wiadomosci.Count == 0) lista.Children.Add(U.T("Nie ma jeszcze wiadomości.", 15.0, "Mut"));
			foreach (RadioWiD w in Enumerable.Reverse(r.wiadomosci).Take(40))
			{
				string op = Geo.Hm(w.t) + ", " + w.od + (w.moja ? w.stan switch { "czeka" => ", czeka na radio", "wyslano" => ", nadano", _ => ", NIE WYSŁANO, radio było niedostępne" } : "") + (w.sos ? w.potw > 0 ? ", SOS potwierdzone " + Geo.Hm(w.potw) : ", SOS NIEPOTWIERDZONE" : "");
				lista.Children.Add(U.Ramka(U.Pion(U.T(op, 14.0, "Mut"), U.T(w.tekst), w.lat.HasValue && w.lon.HasValue ? U.T(Geo.Mgrs(w.lat.Value, w.lon.Value) + (w.pozT > 0 ? ", pozycja z " + Geo.Hm(w.pozT) : ""), 14.0, "Mut") : null), "Panel2", "Linia", 8.0, w.sos ? "Czerwony" : null).M(0.0, 0.0, 0.0, 6.0));
			}
		}
	}

	private static async Task Kod()
	{
		string link = (await Klient.Api("radio/kod", new { })).GetProperty("link").GetString();
		Okno.Ja.Dialog("Kanał SOKOL dla zespołu", "qr", U.Pion(new Qr(link, 300.0).Poz(HorizontalAlignment.Center), U.T("W telefonie zainstaluj aplikację MeshCore, połącz ją z radiem i zeskanuj ten kod. Kto go ma, czyta wiadomości zespołu, więc go nie publikuj.", 15.0, "Mut").M(0.0, 12.0), U.Zawin(U.P("Wróć", null, Pokaz), Widok.D.Admin ? U.P("Zmień klucz", "klucz", () =>
		{
			Okno.Ja.Zapytaj("Zmienić klucz kanału?", "Zrób to, gdy ktoś zgubi radio. Cały zespół zeskanuje kod od nowa.", "Zmień", async delegate
			{
				await Klient.Api("radio/nowyklucz", new { });
				Okno.Ja.Komunikat("Klucz zmieni się za chwilę. Pokaż zespołowi nowy kod QR.");
			});
		}, Rodzaj.Duch) : null)), 480.0);
	}

	private static void Ustawienia(RadioD r)
	{
		List<string> porty = r.porty.ToList();
		if (r.sposob == "usb" && !porty.Contains(r.adres)) porty.Add(r.adres);
		ComboBox sp = U.Lista(new (string, string)[3] { ("usb", "Kabel USB"), ("wifi", "Wi-Fi"), ("", "Wyłączone") }, r.sposob == "" ? "usb" : r.sposob);
		ComboBox port = U.Lista(porty.Count == 0 ? new List<(string, string)> { ("", "Podłącz radio kablem i otwórz to okno ponownie") } : porty.Select(x => (x, x)).ToList(), r.sposob == "usb" ? r.adres : porty.LastOrDefault() ?? "");
		TextBox adr = U.Tx(r.sposob == "wifi" ? r.adres : "", "192.168.1.60", 200);
		CheckBox roz = U.Ptak("Wysyłaj przez radio rozkazy dla wszystkich i dla formacji", r.rozkazy);
		StackPanel pp = U.Pole("Port", port), pa = U.Pole("Adres radia", adr);
		sp.SelectionChanged += delegate { Widac(); };
		Widac();
		Okno.Ja.Dialog("Podłącz radio MeshCore", "lacznosc", U.Pion(U.Pole("Połączenie", sp), pp, pa, roz.M(0.0, 6.0, 0.0, 14.0), U.Zawin(U.Pa("Zapisz", "ok", async () =>
		{
			string s = sp.Wyb();
			await Klient.Api("radio/ustaw", new { sposob = s, adres = s == "usb" ? port.Wyb() : s == "wifi" ? adr.Text.Trim() : "", rozkazy = roz.IsChecked == true });
			Pokaz();
		}, Rodzaj.Glowny), U.P("Wróć", null, Pokaz))));

		void Widac() { string s = sp.Wyb(); pp.Wid(s == "usb"); pa.Wid(s == "wifi"); roz.Wid(s != ""); }
	}
}
