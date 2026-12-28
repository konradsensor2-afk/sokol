using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace GForce.Usluga;

/// <summary>Sprzęt, pojazdy, apteczki i ich zawartość: ile jest, kto wziął, co się przeterminuje i kiedy przegląd.
/// Daty to dni kalendarzowe (rrrr-MM-dd). Termin ważności obejmuje cały wpisany dzień.</summary>
public sealed class Magazyn(Rdzen r)
{
	private const int Zapowiedz = 30;

	private static readonly string[] Rodzaje = new string[4] { "sprzet", "pojazd", "apteczka", "medyczne" };

	private readonly Baza b = r.B;

	private static string Dzis => DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

	private static void Dow(Kto k)
	{
		if (!k.Dowodzi) throw new Blad(403, "Magazyn prowadzi sztab.");
	}

	private static string Data(JsonElement e, string pole, string opis)
	{
		string t = e.T(pole, 10);
		if (t == "") return null;
		if (!DateTime.TryParseExact(t, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime d) || d.Year < 2000 || d.Year > 2100)
		{
			throw new Blad(400, "Popraw datę: " + opis + ".");
		}
		return t;
	}

	private static long Liczba(JsonElement e, string pole, string opis, long min, long max)
	{
		double v = e.L(pole) ?? double.NaN;
		if (!(v >= min && v <= max) || v != Math.Floor(v)) throw new Blad(400, $"{opis}: wpisz liczbę całkowitą od {min} do {max}.");
		return (long)v;
	}

	private Wiersz Moj(Kto k, string id)
	{
		return b.Jeden("SELECT * FROM sprzet WHERE id=? AND sztab=?", id, k.Sztab) ?? throw new Blad(404, "Nie ma takiej pozycji w magazynie.");
	}

	private long Wydane(string id)
	{
		return b.Jeden("SELECT coalesce(sum(ilosc),0) n FROM wydania WHERE sprzet=? AND zwrocono IS NULL", id).N("n");
	}

	private sealed record Uwaga(string t, bool pilne);

	private static void Termin(List<Uwaga> u, string data, string dzis, string minal, string bliski)
	{
		if (data == null) return;
		int dni = (DateTime.ParseExact(data, "yyyy-MM-dd", CultureInfo.InvariantCulture) - DateTime.ParseExact(dzis, "yyyy-MM-dd", CultureInfo.InvariantCulture)).Days;
		if (dni < 0) u.Add(new Uwaga($"{minal} {data}", true));
		else if (dni <= Zapowiedz) u.Add(new Uwaga(dni == 0 ? bliski + " dzisiaj" : $"{bliski} za {dni} dni", false));
	}

	private static List<Uwaga> Uwagi(Wiersz x, IEnumerable<Wiersz> wydania, string dzis)
	{
		List<Uwaga> u = new List<Uwaga>();
		if (x.N("sprawny") == 0) u.Add(new Uwaga("Niesprawne" + (x.S("usterka") is { Length: > 0 } o ? ": " + o : ""), true));
		Termin(u, x.S("waznosc"), dzis, "Przeterminowane od", "Traci ważność");
		Termin(u, x.S("przeglad"), dzis, "Przegląd minął", "Przegląd");
		if (x.N("ilosc") < x.N("minimum")) u.Add(new Uwaga($"Brakuje {x.N("minimum") - x.N("ilosc")} szt.", x.N("ilosc") == 0));
		foreach (Wiersz w in wydania)
		{
			if (w.S("termin") is string t && string.CompareOrdinal(t, dzis) < 0) u.Add(new Uwaga($"Nie oddał: {w.S("komu")}, termin {t}", true));
		}
		return u;
	}

	private (List<Wiersz> rzeczy, ILookup<string, Wiersz> wydania) Wczytaj(string sztab)
	{
		return (b.Q("SELECT * FROM sprzet WHERE sztab=? AND wycofano IS NULL ORDER BY nazwa, numer, id", sztab),
			b.Q("SELECT w.* FROM wydania w JOIN sprzet s ON s.id=w.sprzet WHERE s.sztab=? AND w.zwrocono IS NULL ORDER BY w.wydano", sztab).ToLookup(w => w.S("sprzet")));
	}

	/// <summary>Same liczby na główny ekran.</summary>
	public object Skrot(Kto k)
	{
		if (!k.Dowodzi) return null;
		var (rz, wy) = Wczytaj(k.Sztab);
		string dzis = Dzis;
		List<Uwaga> u = rz.SelectMany(x => Uwagi(x, wy[x.S("id")], dzis)).ToList();
		return new { pilne = u.Count(x => x.pilne), uwagi = u.Count(x => !x.pilne) };
	}

	public object Lista(Kto k)
	{
		Dow(k);
		return b.Tx(() =>
		{
			var (rz, wy) = Wczytaj(k.Sztab);
			string dzis = Dzis;
			return new
			{
				dzis,
				rzeczy = rz.Select(x =>
				{
					Wiersz[] w = wy[x.S("id")].ToArray();
					return new
					{
						id = x.S("id"), rodzaj = x.S("rodzaj"), nazwa = x.S("nazwa"), numer = x.S("numer"), ilosc = x.N("ilosc"), minimum = x.N("minimum"), wolne = x.N("ilosc") - w.Sum(y => y.N("ilosc")),
						miejsce = x.S("miejsce"), opis = x.S("opis"), sprawny = x.N("sprawny") == 1, usterka = x.S("usterka"), waznosc = x.S("waznosc"), przeglad = x.S("przeglad"), nad = x.S("nad"), wersja = x.N("wersja"),
						uwagi = Uwagi(x, w, dzis).ToArray(),
						wydane = w.Select(y => new { id = y.S("id"), ilosc = y.N("ilosc"), komu = y.S("komu"), termin = y.S("termin"), wydano = y.N("wydano"), wydal = y.S("wydal") }).ToArray()
					};
				}).ToArray()
			};
		});
	}

	public object Historia(Kto k, string id)
	{
		Dow(k);
		Moj(k, id);
		return new { wpisy = b.Q("SELECT czas,co,kto,opis FROM sprzethist WHERE sprzet=? ORDER BY n DESC LIMIT 200", id).Select(x => new { czas = x.N("czas"), co = x.S("co"), kto = x.S("kto"), opis = x.S("opis") }).ToArray() };
	}

	private void Wpis(Kto k, string id, string co, string opis)
	{
		b.W("INSERT INTO sprzethist(sprzet,czas,co,kto,opis) VALUES(?,?,?,?,?)", id, Rdzen.Teraz, co, k.Nazwa, opis);
	}

	public object Rob(Kto k, string id, string co, JsonElement e)
	{
		Dow(k);
		string nowe = b.Tx(() =>
		{
			if (co == null) return Zapisz(k, id, e);
			Wiersz x = Moj(k, id);
			if (x["wycofano"] != null) throw new Blad(409, "Ta pozycja jest wycofana.");
			switch (co)
			{
			case "wydaj": Wydaj(k, x, e); break;
			case "zwrot": Zwrot(k, x, e); break;
			case "przeglad": Przeglad(k, x, e); break;
			case "zuzyj": Zuzyj(k, x, e); break;
			case "wycofaj": Wycofaj(k, x, e); break;
			default: throw new Blad(404, "Nieznana czynność.");
			}
			return id;
		});
		r.Zmiana(k.Sztab);
		return new { id = nowe };
	}

	private string Zapisz(Kto k, string id, JsonElement e)
	{
		Wiersz stary = id == null ? null : Moj(k, id);
		if (stary != null && stary["wycofano"] != null) throw new Blad(409, "Ta pozycja jest wycofana.");
		string rodzaj = e.Z("rodzaj", "rodzaj", Rodzaje), nazwa = e.T("nazwa", 80, wymagane: true, "nazwa"), numer = e.T("numer", 40), miejsce = e.T("miejsce", 80), opis = e.T("opis", 300, wymagane: false, null, wiele: true);
		string waznosc = Data(e, "waznosc", "termin ważności"), przeglad = Data(e, "przeglad", "następny przegląd"), nad = e.T("nad", 40);
		bool jeden = rodzaj == "pojazd" || rodzaj == "apteczka";
		long ilosc = jeden ? 1 : Liczba(e, "ilosc", "Ilość", 0, 100000), minimum = jeden ? 0 : Liczba(e, "minimum", "Najmniejszy zapas", 0, 100000);
		if (nad == "") nad = null;
		if (nad != null)
		{
			if (jeden) throw new Blad(400, "Do apteczki można włożyć sprzęt albo środki medyczne.");
			Wiersz a = Moj(k, nad);
			if (a.S("rodzaj") != "apteczka" || a["wycofano"] != null) throw new Blad(400, "Wybierz apteczkę, w której to leży.");
		}
		if (numer != "" && b.Jeden("SELECT 1 x FROM sprzet WHERE sztab=? AND norma=? AND wycofano IS NULL AND id<>?", k.Sztab, Rdzen.Norma(numer), id ?? "") != null) throw new Blad(409, "Ten numer ewidencyjny ma już inna rzecz.");
		if (stary == null)
		{
			if (b.Jeden("SELECT count(*) n FROM sprzet WHERE sztab=? AND wycofano IS NULL", k.Sztab).N("n") >= 5000) throw new Blad(409, "Magazyn ma już 5000 pozycji.");
			id = Rdzen.Id();
			b.W("INSERT INTO sprzet(id,sztab,rodzaj,nazwa,numer,norma,ilosc,minimum,miejsce,opis,waznosc,przeglad,nad,czas) VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,?)", id, k.Sztab, rodzaj, nazwa, numer, Rdzen.Norma(numer), ilosc, minimum, miejsce, opis, waznosc, przeglad, nad, Rdzen.Teraz);
			Wpis(k, id, "dodano", $"{nazwa}, {ilosc} szt.");
			return id;
		}
		if ((e.L("wersja") ?? -1) != stary.N("wersja")) throw new Blad(409, "Ktoś zmienił tę pozycję przed chwilą. Otwórz ją jeszcze raz.");
		if (ilosc < Wydane(id)) throw new Blad(409, $"Wydano {Wydane(id)} szt., więc ilość nie może być mniejsza.");
		if (rodzaj != "apteczka" && b.Jeden("SELECT 1 x FROM sprzet WHERE nad=? AND wycofano IS NULL", id) != null) throw new Blad(409, "W tej apteczce są rzeczy. Najpierw je przenieś.");
		b.W("UPDATE sprzet SET rodzaj=?,nazwa=?,numer=?,norma=?,ilosc=?,minimum=?,miejsce=?,opis=?,waznosc=?,przeglad=?,nad=?,wersja=wersja+1 WHERE id=?", rodzaj, nazwa, numer, Rdzen.Norma(numer), ilosc, minimum, miejsce, opis, waznosc, przeglad, nad, id);
		List<string> zm = new List<string>();
		void Z(string n, object a, object c)
		{
			string s = a?.ToString() ?? "", t = c?.ToString() ?? "";
			if (s != t) zm.Add($"{n}: {(s == "" ? "–" : s)} → {(t == "" ? "–" : t)}");
		}
		Z("nazwa", stary.S("nazwa"), nazwa);
		Z("numer", stary.S("numer"), numer);
		Z("ilość", stary.N("ilosc"), ilosc);
		Z("zapas", stary.N("minimum"), minimum);
		Z("miejsce", stary.S("miejsce"), miejsce);
		Z("ważność", stary.S("waznosc"), waznosc);
		Z("przegląd", stary.S("przeglad"), przeglad);
		if (zm.Count > 0) Wpis(k, id, "zmieniono", string.Join(", ", zm));
		return id;
	}

	private void Wydaj(Kto k, Wiersz x, JsonElement e)
	{
		string id = x.S("id"), komu = e.T("komu", 80, wymagane: true, "komu"), termin = Data(e, "termin", "termin zwrotu"), dzis = Dzis;
		long ile = Liczba(e, "ilosc", "Ilość", 1, 100000), wolne = x.N("ilosc") - Wydane(id);
		if (x.N("sprawny") == 0) throw new Blad(409, "To jest oznaczone jako niesprawne. Najpierw wpisz przegląd z wynikiem „sprawne”.");
		if (ile > wolne) throw new Blad(409, wolne == 0 ? "Wszystko jest już wydane." : $"W magazynie jest tylko {wolne} szt.");
		List<string> u = new List<string>();
		if (x.S("waznosc") is string w && string.CompareOrdinal(w, dzis) < 0) u.Add("termin ważności minął " + w);
		if (x.S("przeglad") is string p && string.CompareOrdinal(p, dzis) < 0) u.Add("przegląd minął " + p);
		if (x.S("rodzaj") == "apteczka")
		{
			long zle = b.Jeden("SELECT count(*) n FROM sprzet WHERE nad=? AND wycofano IS NULL AND (waznosc<? OR ilosc<minimum OR sprawny=0)", id, dzis).N("n");
			if (zle > 0) u.Add($"w środku do sprawdzenia: {zle}");
		}
		// w akcji człowiek może zdecydować inaczej, ale musi to zrobić świadomie i zostaje ślad
		if (u.Count > 0 && !e.Tak("mimo")) throw new Blad(409, "Uwaga: " + string.Join(", ", u) + ".", new { stan = "ostrzezenie" });
		b.W("INSERT INTO wydania(id,sprzet,ilosc,komu,termin,wydano,wydal) VALUES(?,?,?,?,?,?,?)", Rdzen.Id(), id, ile, komu, termin, Rdzen.Teraz, k.Nazwa);
		Wpis(k, id, "wydano", $"{ile} szt., {komu}" + (termin == null ? "" : ", do " + termin) + (u.Count > 0 ? ". Mimo ostrzeżenia: " + string.Join(", ", u) : ""));
	}

	private void Zwrot(Kto k, Wiersz x, JsonElement e)
	{
		string id = x.S("id");
		Wiersz w = b.Jeden("SELECT * FROM wydania WHERE id=? AND sprzet=?", e.T("wydanie", 40), id) ?? throw new Blad(404, "Nie ma takiego wydania.");
		if (w["zwrocono"] != null) throw new Blad(409, "To zostało już oddane.");
		long bylo = w.N("ilosc"), oddano = Liczba(e, "ilosc", "Oddano", 0, bylo);
		string uwagi = e.T("uwagi", 200);
		b.W("UPDATE wydania SET zwrocono=?, przyjal=?, oddano=?, uwagi=? WHERE id=?", Rdzen.Teraz, k.Nazwa, oddano, uwagi, w.S("id"));
		if (oddano < bylo) b.W("UPDATE sprzet SET ilosc=ilosc-?, wersja=wersja+1 WHERE id=?", bylo - oddano, id);
		if (e.Tak("niesprawne")) b.W("UPDATE sprzet SET sprawny=0, usterka=?, wersja=wersja+1 WHERE id=?", uwagi, id);
		Wpis(k, id, "zwrot", $"{w.S("komu")} oddał {oddano} z {bylo} szt." + (oddano < bylo ? $" Brakujące {bylo - oddano} odjęto ze stanu." : "") + (e.Tak("niesprawne") ? " Niesprawne." : "") + (uwagi == "" ? "" : " " + uwagi));
	}

	private void Przeglad(Kto k, Wiersz x, JsonElement e)
	{
		bool ok = e.Tak("sprawne");
		string opis = e.T("opis", 300, wymagane: !ok, "co jest niesprawne", wiele: true), nast = Data(e, "nastepny", "następny przegląd");
		if (nast != null && string.CompareOrdinal(nast, Dzis) <= 0) throw new Blad(400, "Następny przegląd musi być w przyszłości.");
		b.W("UPDATE sprzet SET sprawny=?, usterka=?, przeglad=?, wersja=wersja+1 WHERE id=?", ok, ok ? "" : opis, nast, x.S("id"));
		Wpis(k, x.S("id"), "przegląd", (ok ? "sprawne" : "NIESPRAWNE") + (opis == "" ? "" : ", " + opis) + (nast == null ? "" : ", następny " + nast));
	}

	private void Zuzyj(Kto k, Wiersz x, JsonElement e)
	{
		string id = x.S("id"), opis = e.T("opis", 200);
		if (x.S("rodzaj") == "pojazd" || x.S("rodzaj") == "apteczka") throw new Blad(400, "Zużycie wpisuje się dla rzeczy w środku.");
		long ile = Liczba(e, "ilosc", "Zużyto", 1, 100000);
		if (ile > x.N("ilosc") - Wydane(id)) throw new Blad(409, $"W magazynie jest tylko {x.N("ilosc") - Wydane(id)} szt.");
		b.W("UPDATE sprzet SET ilosc=ilosc-?, wersja=wersja+1 WHERE id=?", ile, id);
		Wpis(k, id, "zużyto", $"{ile} szt." + (opis == "" ? "" : " " + opis));
	}

	private void Wycofaj(Kto k, Wiersz x, JsonElement e)
	{
		string id = x.S("id"), powod = e.T("powod", 200, wymagane: true, "powód");
		if (Wydane(id) > 0) throw new Blad(409, "Najpierw przyjmij zwrot. Część jest wydana.");
		if (b.Jeden("SELECT 1 x FROM sprzet WHERE nad=? AND wycofano IS NULL", id) != null) throw new Blad(409, "W tej apteczce są rzeczy. Najpierw je przenieś albo wycofaj.");
		b.W("UPDATE sprzet SET wycofano=?, wersja=wersja+1 WHERE id=?", Rdzen.Teraz, id);
		Wpis(k, id, "wycofano", powod);
		r.Hist(k.Sztab, k, "wycofanie z magazynu", null, x.S("nazwa"), "wykonano", powod);
	}
}
