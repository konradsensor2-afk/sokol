using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using GForce.Wspolne;
using Microsoft.Win32;

namespace GForce;

/// <summary>Zakładka „Gogle VR”: moduł, telefon, stan i jeden główny przycisk. Niczego nie zmienia w akcji.</summary>
public sealed class VrW : Widok
{
	private readonly StackPanel glowny = new StackPanel(), telefony = new StackPanel(), ustaw = new StackPanel();

	private readonly DispatcherTimer zegar = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };

	private JsonElement s;

	private bool zna = true, pyta;

	private string wybrany = Ustawienia.Czytaj("vr-telefon"), slad;

	private long kodDo;

	public VrW()
	{
		Margin = new Thickness(8.0);
		Children.Add(U.Siatka("1.15*,8,1*", null, U.Panel("Gogle VR", "gogle", glowny, null, przewijaj: true, 22.0), null, U.Siatka("*", "*,8,auto", U.Panel("Telefony z goglami", "telefon", telefony, null, przewijaj: true, 12.0), null, U.Panel("Moduł i ustawienia", "tarcza", ustaw, null, przewijaj: false, 16.0))));
		zegar.Tick += async delegate { await Pobierz(); };
	}

	public override void Odswiez() => _ = Pobierz();

	public override void Pokazano() => zegar.Start();

	public override void Ukryto() => zegar.Stop();

	private static bool B(JsonElement e, string n) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out JsonElement v) && v.ValueKind == JsonValueKind.True;

	private static string Tx(JsonElement e, string n) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

	private static long N(JsonElement e, string n) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? (long)v.GetDouble() : 0;

	private static JsonElement E(JsonElement e, string n) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out JsonElement v) ? v : default;

	private async Task Pobierz()
	{
		if (pyta || Okno.Ja.Sztab == null) return;
		pyta = true;
		try { s = await Klient.Api("vr"); zna = true; }
		catch (BladApi x) when (x.Kod == 404) { zna = false; s = default; }
		catch (BladApi) { return; } // brak łączności pokazuje już górna belka
		finally { pyta = false; }
		if (E(s, "czeka").ValueKind == JsonValueKind.Object && kodDo > 0) { kodDo = 0; Potwierdz(E(s, "czeka")); }
		string t = s.ValueKind == JsonValueKind.Object ? string.Join("|", s.EnumerateObject().Where(p => p.Name != "czas").Select(p => p.Value.GetRawText())) + Sztab.Czas / 1000 : "?";
		if (t == slad) return;
		slad = t;
		Rysuj();
	}

	private JsonElement[] Moje() => E(s, "telefony").ValueKind != JsonValueKind.Array ? Array.Empty<JsonElement>() : E(s, "telefony").EnumerateArray().Where(x => B(x, "tu")).ToArray();

	private JsonElement Tel() { JsonElement[] m = Moje(); return m.FirstOrDefault(x => Tx(x, "id") == wybrany) is { ValueKind: JsonValueKind.Object } x ? x : m.FirstOrDefault(); }

	private VrKrok Krok()
	{
		JsonElement m = E(s, "modul"), t = Tel(), sp = E(t, "sprzet"), ses = E(s, "sesja"), a = E(s, "akcja");
		return VrKrok.Dla(new VrKrok.We
		{
			SerwerZna = zna, Modul = B(m, "jest"), Wylaczony = B(m, "wylaczony"), AdminTu = B(s, "admin"), Live = B(s, "live"),
			Sparowany = t.ValueKind == JsonValueKind.Object, Wazny = B(t, "wazny"), Online = B(t, "online"), Sprzet = sp.ValueKind == JsonValueKind.Object, Mono = Tx(sp, "tryb") == "mono", Profil = Tx(sp, "profil") != null,
			AkcjaTrwa = B(a, "trwa"), Akcja = Tx(a, "nazwa"), Telefon = Tx(t, "znak") ?? "telefon", Sesja = Tx(ses, "stan"), Powod = Tx(ses, "powod"), Utracona = B(ses, "utracona"), ZaIle = (int)Math.Max(0, (N(ses, "wygasa") - N(s, "czas")) / 1000)
		});
	}

	private void Rysuj()
	{
		VrKrok k = Krok();
		JsonElement ses = E(s, "sesja"), a = E(s, "akcja"), t = Tel(), d = E(ses, "diag");
		bool cw = B(a, "cwiczenie"), akt = Tx(ses, "stan") == "aktywna";
		glowny.Children.Clear();
		glowny.Children.Add(U.Poziom(U.Lampka(k.Kolor, 16.0), U.N(k.Status, 24.0).M(12.0)));
		glowny.Children.Add(U.T(k.Opis, 17.0, "Mut").M(0.0, 10.0, 0.0, 16.0));
		Przycisk p = U.Pa(k.Przycisk, k.Klucz == "zakoncz" ? "x" : k.Klucz == "anuluj" ? "x" : "gogle", () => Klik(k), k.Klucz == "zakoncz" ? Rodzaj.Grozny : k.Klucz == "anuluj" ? Rodzaj.Zwykly : Rodzaj.Glowny);
		p.IsEnabled = k.Czynny; p.MinHeight = 62.0; p.FontSize = 20.0; p.Poz(HorizontalAlignment.Stretch);
		glowny.Children.Add(p);
		glowny.Children.Add(U.Kreska(16.0));
		glowny.Children.Add(U.Wiersz("Tryb", a.ValueKind != JsonValueKind.Object ? "brak akcji" : cw ? "ĆWICZENIA (akcja ćwiczebna sztabu)" : "AKCJA NA ŻYWO", cw ? "Bursztyn" : "Tekst"));
		glowny.Children.Add(U.Wiersz("Akcja", Tx(a, "nazwa") ?? "żadna akcja nie jest otwarta"));
		glowny.Children.Add(U.Wiersz("Telefon", t.ValueKind == JsonValueKind.Object ? Tx(t, "znak") + ", " + Tx(t, "model") : "nie wybrano"));
		glowny.Children.Add(U.Wiersz("Dane w goglach", akt ? (B(ses, "utracona") ? "brak łączności od " + Geo.Hm(N(ses, "ostatnio")) : "na żywo, ostatnio " + Geo.Hm(N(ses, "ostatnio"))) : "gogle nie pokazują akcji", akt ? (B(ses, "utracona") ? "Czerwony" : "Zielony") : "Mut"));
		if (akt && d.ValueKind == JsonValueKind.Object) glowny.Children.Add(U.Wiersz("Obraz", $"{N(d, "fps")} klatek/s, opóźnienie danych {N(ses, "opoznienie")} ms{(N(d, "temp") > 0 ? $", bateria {N(d, "temp")}°C" : "")}"));
		if (N(s, "inne") > 0) glowny.Children.Add(U.Wiersz("Inne stanowiska", "VR otwarte: " + N(s, "inne")));
		glowny.Children.Add(U.T("W goglach tylko się patrzy. Otwarcie meldunku nie potwierdza jego odbioru. Zgłoszenia z terenu widać po przyjęciu w zakładce Meldunki albo Służby.", 14.0, "Mut").M(0.0, 14.0));
		RysujTelefony();
		RysujModul();
	}

	private void RysujTelefony()
	{
		telefony.Children.Clear();
		bool mozna = zna && B(E(s, "modul"), "jest") && !B(E(s, "modul"), "wylaczony");
		foreach (JsonElement t in E(s, "telefony").ValueKind == JsonValueKind.Array ? E(s, "telefony").EnumerateArray().ToArray() : Array.Empty<JsonElement>())
		{
			string id = Tx(t, "id"), znak = Tx(t, "znak"); bool tu = B(t, "tu"); JsonElement sp = E(t, "sprzet");
			string opis = !B(t, "wazny") ? "odłączony od sztabu" : (B(t, "online") ? "połączony" : "nieobecny") + (tu ? "" : ", stanowisko: " + Tx(t, "komputer"));
			string sprz = sp.ValueKind != JsonValueKind.Object ? "sprzęt niesprawdzony" : (Tx(sp, "tryb") == "mono" ? "zwykły ekran" : Tx(sp, "profil") is { } pr ? "Telefon zgodny • profil: " + pr : "bez profilu gogli") + (Tx(sp, "pad") is { } pad ? ", pad: " + pad : ", bez pada");
			Przycisk w = new Przycisk(Rodzaj.Wiersz) { Aktywny = tu && id == Tx(Tel(), "id"), Pasek = !B(t, "wazny") ? "Czerwony" : B(t, "online") ? "Zielony" : "Czarny", HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(12.0, 6.0, 10.0, 7.0), IsEnabled = tu };
			w.Content = U.Pion(U.T(znak + "  " + Tx(t, "model"), 16.0, "Tekst", gruby: true, zawin: false), U.T(opis, 14.0, "Mut", zawin: false), U.T(sprz, 14.0, "Mut"), B(t, "dowodzi") ? null : U.T("Konto w tym telefonie to uczestnik: w goglach zobaczy tylko to, co uczestnik.", 14.0, "Bursztyn"));
			w.Click += delegate { wybrany = id; Ustawienia.Zapisz("vr-telefon", id); slad = null; Odswiez(); };
			telefony.Children.Add(w);
			telefony.Children.Add(U.Zawin(
				tu && mozna ? U.Pa("Sprawdź sprzęt", "ok", () => Prosba(id, "sprzet"), Rodzaj.Duch) : null,
				tu && mozna ? U.Pa("Gogle", "gogle", () => Prosba(id, "gogle"), Rodzaj.Duch) : null,
				U.P("Rozłącz", "odlacz", () => Okno.Ja.Zapytaj("Rozłączyć gogle?", $"Telefon {znak} przestanie otwierać VR z tego stanowiska. Konto i reszta aplikacji działają dalej.", "Rozłącz", (string _) => Klient.Api("vr/cofnij/" + id, new { }), grozne: true), Rodzaj.Duch)).M(8.0, 0.0, 0.0, 8.0));
		}
		if (telefony.Children.Count == 0) telefony.Children.Add(U.T("Żaden telefon nie jest jeszcze połączony z goglami.", 16.0, "Mut").M(4.0, 4.0, 4.0, 12.0));
		if (mozna) telefony.Children.Add(U.Pa("Połącz telefon", "plus", Paruj).Poz(HorizontalAlignment.Left).M(4.0, 6.0));
	}

	private void RysujModul()
	{
		ustaw.Children.Clear();
		JsonElement m = E(s, "modul"); bool jest = B(m, "jest"), admin = B(s, "admin");
		if (!jest) { ustaw.Children.Add(U.T("Moduł VR nie jest zainstalowany.", 16.0, "Mut")); return; }
		ustaw.Children.Add(U.Wiersz("Wersja modułu", Tx(m, "wersja") + (Tx(m, "kanal") == "proba" ? ", PRÓBNA" : ""), Tx(m, "kanal") == "proba" ? "Bursztyn" : "Tekst"));
		if (admin)
		{
			CheckBox live = U.Ptak("Pozwalaj oglądać trwające akcje w VR (LIVE)", B(s, "live"));
			live.Click += async delegate { await Widok.Rob(() => Klient.Api("vr/live", new { tak = live.IsChecked == true })); slad = null; };
			ustaw.Children.Add(live.M(0.0, 8.0, 0.0, 8.0));
		}
		ustaw.Children.Add(U.Zawin(
			U.Pa("Zapisz aplikację APK", "plik", ZapiszApk),
			admin ? U.Pa("Zmień wersję", "ponow", Instaluj) : null,
			admin ? U.Pa(B(m, "wylaczony") ? "Włącz moduł" : "Wyłącz moduł", B(m, "wylaczony") ? "ok" : "stop", () => Modul(B(m, "wylaczony") ? "wlacz" : "wylacz")) : null,
			admin && Tx(m, "poprzednia") != null ? U.Pa("Wróć do " + Tx(m, "poprzednia"), "lewo", () => Modul("cofnij")) : null,
			admin ? U.P("Usuń", "kosz", () => Okno.Ja.Zapytaj("Usunąć moduł VR?", "Otwarte gogle się zamkną. Akcja, konta i historia zostają bez zmian.", "Usuń moduł", (string _) => Modul("usun"), grozne: true), Rodzaj.Duch) : null));
	}

	private async Task Klik(VrKrok k)
	{
		string t = Tx(Tel(), "id"), ses = Tx(E(s, "sesja"), "id");
		switch (k.Klucz)
		{
		case "wymagania": Okno.Ja.Dialog("Wymagania VR", "gogle", U.Pion(U.T(k.Opis, 17.0), U.Wiersz("Ten program", App.Wersja), U.Wiersz("Na serwerze potrzeba", "12.1.0 lub nowszy"), U.Wiersz("Telefon", "Android 8 lub nowszy, aplikacja 12.1.0"), U.P("Wróć", null, Okno.Ja.ZamknijDialog).M(0.0, 14.0)), 560.0); return;
		case "instaluj": await Instaluj(); break;
		case "wlacz": await Modul("wlacz"); break;
		case "paruj": await Paruj(); break;
		case "sprzet": await Prosba(t, "sprzet"); break;
		case "gogle": await Prosba(t, "gogle"); break;
		case "akcja": Widok.S.Idz("operacja"); return;
		case "otworz": await Klient.Api("vr/otworz/" + t, new { }); break;
		case "anuluj": case "zakoncz": await Klient.Api("vr/zakoncz/" + ses, new { }); break;
		case "ponow": await Klient.Api("vr/zakoncz/" + ses, new { }); await Klient.Api("vr/otworz/" + t, new { }); break;
		}
		slad = null;
		await Pobierz();
	}

	private async Task Modul(string co) { await Klient.Api("vr/modul/" + co, new { }); slad = null; await Pobierz(); }

	private async Task Prosba(string id, string co)
	{
		await Klient.Api("vr/prosba/" + id, new { co });
		Okno.Ja.Komunikat(co == "sprzet" ? "Na telefonie otworzy się test sprzętu." : "Na telefonie otworzy się wybór gogli.");
	}

	private async Task Paruj()
	{
		JsonElement k = await Klient.Api("vr/kod", new { });
		kodDo = N(k, "wygasa");
		TextBlock ile = U.T("", 16.0, "Bursztyn", gruby: true);
		DispatcherTimer z = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
		long moj = kodDo;
		z.Tick += delegate
		{
			long zo = (moj - Sztab.Czas) / 1000;
			ile.Text = zo > 0 ? $"Kod ważny jeszcze {zo} s, tylko na jeden telefon." : "Kod wygasł. Zamknij to okno i pokaż nowy.";
			if (kodDo != moj || !ile.IsVisible) z.Stop();
		};
		Okno.Ja.Dialog("PAROWANIE GOGLI: zeskanuj w Profil, Gogle VR", "qr", U.Pion(new Qr(Tx(k, "qr"), 360.0).Poz(HorizontalAlignment.Center), U.T("Albo wpisz na telefonie:", 15.0, "Mut").Poz(HorizontalAlignment.Center).M(0.0, 12.0), U.Mono(Tx(k, "kod"), 34.0, "Bursztyn").Poz(HorizontalAlignment.Center), ile.Poz(HorizontalAlignment.Center).M(0.0, 8.0), U.T("To nie jest kod do zakładania konta ani kod z gogli. Potem potwierdzisz telefon na tym ekranie.", 15.0, "Mut").M(0.0, 10.0)), 540.0);
		z.Start();
	}

	private void Potwierdz(JsonElement c)
	{
		string id = Tx(c, "telefon");
		Okno.Ja.ZamknijDialog();
		Okno.Ja.Dialog("Połączyć ten telefon z goglami?", "telefon", U.Pion(U.T(Tx(c, "znak"), 26.0, "Tekst", gruby: true), U.T(Tx(c, "model"), 16.0, "Mut").M(0.0, 2.0, 0.0, 12.0), U.T("Sprawdź, czy to telefon, który masz w ręku. Telefon nie dostaje uprawnień z tego komputera, tylko swoje własne.", 16.0).M(0.0, 0.0, 0.0, 14.0),
			U.Zawin(U.Pa("Tak, połącz", "ok", () => Odp(true), Rodzaj.Glowny), U.Pa("Nie", "x", () => Odp(false)))), 520.0);
		async Task Odp(bool tak)
		{
			await Klient.Api("vr/telefon/" + id, new { tak });
			Okno.Ja.ZamknijDialog();
			if (tak) { wybrany = id; Ustawienia.Zapisz("vr-telefon", id); }
			slad = null;
			await Pobierz();
		}
	}

	private async Task Instaluj()
	{
		OpenFileDialog o = new OpenFileDialog { Filter = "Moduł Sokół G-Force|*.sgm", Title = "Wybierz plik modułu VR" };
		string obok = Path.Combine(AppContext.BaseDirectory, "moduly");
		if (Directory.Exists(obok)) o.InitialDirectory = obok;
		if (o.ShowDialog() != true) return;
		byte[] b;
		try { if (new FileInfo(o.FileName).Length > 60_000_000) throw new IOException(); b = await File.ReadAllBytesAsync(o.FileName); }
		catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Okno.Ja.Komunikat("Nie mogę odczytać tego pliku.", blad: true); return; }
		string plik = Convert.ToBase64String(b);
		JsonElement op = await Klient.Api("vr/modul/sprawdz", new { plik });
		TextBlock st = U.T("", 16.0, "Bursztyn", gruby: true);
		ProgressBar pasek = new ProgressBar { IsIndeterminate = true, Height = 6.0, Visibility = Visibility.Collapsed };
		Przycisk tak = null;
		tak = U.Pa("Zainstaluj", "ok", async () =>
		{
			pasek.Wid(true); st.Text = "Sprawdzam podpis i zapisuję moduł. Otwarte gogle się zamkną.";
			try { await Klient.Api("vr/modul/instaluj", new { plik }); Okno.Ja.ZamknijDialog(); Okno.Ja.Komunikat("Moduł VR zainstalowany."); }
			finally { pasek.Wid(false); st.Text = ""; }
			slad = null;
			await Pobierz();
		}, Rodzaj.Glowny);
		Okno.Ja.Dialog("Zainstalować moduł VR?", "gogle", U.Pion(
			Tx(op, "kanal") == "proba" ? U.T("WERSJA PRÓBNA, tylko do testów", 17.0, "Bursztyn", gruby: true).M(0.0, 0.0, 0.0, 8.0) : null,
			U.Wiersz("Wersja", Tx(op, "wersja")), U.Wiersz("Rozmiar", $"{N(op, "bajty") / 1e6:0.0} MB (wolne {N(op, "wolne") / 1_000_000_000} GB)"), U.T("Wymagania: " + Tx(op, "wymagania"), 15.0, "Mut").M(0.0, 8.0), U.T(Tx(op, "zmiany"), 15.0, "Mut").M(0.0, 0.0, 0.0, 12.0), pasek, st, U.Zawin(tak, U.P("Wróć", null, Okno.Ja.ZamknijDialog)).M(0.0, 10.0)), 560.0);
	}

	private async Task ZapiszApk()
	{
		byte[] b = Convert.FromBase64String(Tx(await Klient.Api("vr/apk"), "apk") ?? "");
		SaveFileDialog f = new SaveFileDialog { FileName = "SOKOL-G-FORCE-VR.apk", Filter = "Aplikacja Android|*.apk" };
		if (f.ShowDialog() != true) return;
		try { await File.WriteAllBytesAsync(f.FileName, b); Okno.Ja.Komunikat("Zapisano. Prześlij plik na telefon i otwórz go tam."); }
		catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Okno.Ja.Komunikat("Nie udało się zapisać pliku.", blad: true); }
	}
}
