using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Sokol.Radio;

namespace GForce.Usluga;

/// <summary>Łącze zapasowe bez internetu i GSM: radio MeshCore przy komputerze z serwerem.</summary>
public sealed class RadioSztabu : IDisposable
{
	private readonly Rdzen r;
	private readonly Baza b;
	private readonly Dowodzenie d;
	private readonly MeshCore m;

	public RadioSztabu(Rdzen r, Dowodzenie d, string plik)
	{
		this.r = r; b = r.B; this.d = d;
		m = new MeshCore(plik, Log.Pisz); m.Odebrano += Odebrano;
	}

	public void Start() => m.Start();

	public void Dispose() => m.Dispose();

	private static string Autor(string od) => "Radio: " + od;

	private void Odebrano(MeshCore.Wiad w)
	{
		string sztab = m.U.Sztab; if (sztab == "") return;
		b.Tx<object>(() =>
		{
			Wiersz o = d.Biezaca(sztab); if (o == null) return null; // SOS bez operacji i tak pokaże Alarmy()
			string op = o.S("id");
			r.Dz(op, w.Sos ? "ALARM" : "radio", (w.Sos ? "SOS przez radio: " : "") + w.Tekst, Autor(w.Od), w.Lat, w.Lon);
			if (!w.Sos) return null;
			string konto = "radio:" + w.Od, tresc = w.Tekst + (w.PozT > 0 ? $" (pozycja radia z {DateTimeOffset.FromUnixTimeMilliseconds(w.PozT).ToLocalTime():HH:mm})" : "");
			Wiersz jest = b.Jeden("SELECT id FROM alarmy WHERE operacja=? AND konto=? AND potwierdzono IS NULL AND odwolano IS NULL", op, konto);
			if (jest != null) b.W("UPDATE alarmy SET tresc=?, lat=coalesce(?,lat), lon=coalesce(?,lon) WHERE id=?", tresc, w.Lat, w.Lon, jest.S("id"));
			else b.W("INSERT INTO alarmy(id,operacja,konto,nazwa,tresc,lat,lon,czas) VALUES(?,?,?,?,?,?,?,?)", w.Id, op, konto, Autor(w.Od), tresc, w.Lat, w.Lon, w.T);
			return null;
		});
		r.Zmiana(sztab);
	}

	/// <summary>Alarmy dla okna sztabu: z bazy i te z radia, których nie ma w bazie, bo nie było operacji.</summary>
	public object Alarmy(string sztab, List<Wiersz> zBazy)
	{
		var czekaja = zBazy.Where(a => a["potwierdzono"] == null && a["odwolano"] == null).Select(a => a.S("konto")).ToHashSet();
		var dod = m.U.Sztab == sztab ? m.NiepotwierdzoneSos().Where(w => !zBazy.Any(a => a.S("id") == w.Id) && !czekaja.Contains("radio:" + w.Od)).ToList() : new();
		if (dod.Count == 0) return zBazy;
		return zBazy.Cast<object>().Concat(dod.Select(w => (object)new { id = w.Id, konto = "radio:" + w.Od, nazwa = Autor(w.Od), tresc = w.Tekst, lat = w.Lat, lon = w.Lon, czas = w.T, potwierdzil = (string)null, potwierdzono = (long?)null, odwolano = (long?)null })).ToList();
	}

	public bool Czeka => m.NiepotwierdzoneSos().Count > 0;

	/// <summary>Potwierdzenie z okna alarmu. konto – z bazy, gdy alarm tam jest.</summary>
	public bool Potwierdz(string sztab, string id, string konto, string kto)
	{
		if (m.U.Sztab != sztab) return false;
		if (konto != null) id = konto.StartsWith("radio:") ? m.NiepotwierdzoneSos().Find(w => "radio:" + w.Od == konto)?.Id ?? id : "";
		return m.Potwierdz(id, kto);
	}

	/// <summary>Rozkaz dla jednej osoby zostaje w telefonie, bo kanał radiowy czyta cały zespół.</summary>
	public void Rozkaz(string sztab, string dokogo, string tekst)
	{
		if (m.WysylaRozkazy && m.U.Sztab == sztab && (dokogo == "wszyscy" || dokogo.StartsWith("j:"))) m.Wyslij(tekst);
	}

	private void Moje(Kto k)
	{
		if (!k.Dowodzi) throw new Blad(403, "Radio obsługuje dowództwo.");
		if (m.U.Sposob != "" && m.U.Sztab != k.Sztab) throw new Blad(409, "Z radia korzysta inny sztab na tym serwerze.");
	}

	public object Stan(Kto k) { Moje(k); return m.Stan(); }

	public object Rob(Kto k, string co, JsonElement e)
	{
		Moje(k);
		switch (co)
		{
			case "ustaw":
				Admin(k);
				if (m.Ustaw(e.T("sposob", 10), e.T("adres", 210), e.Tak("rozkazy"), k.Sztab) is { } zle) throw new Blad(400, zle);
				r.Hist(k.Sztab, k, "radio MeshCore", null, m.U.Adres, "wykonano", m.U.Sposob == "" ? "wyłączone" : m.U.Sposob); break;
			case "nowyklucz": Admin(k); m.NowyKlucz(); r.Hist(k.Sztab, k, "nowy klucz kanału radiowego", null, "SOKOL", "wykonano"); break;
			case "kod": return new { link = m.Link() ?? throw new Blad(409, "Kod powstanie po pierwszym połączeniu z radiem.") };
			case "wyslij":
				string t = e.T("tekst", 500, wymagane: true, "wiadomość", wiele: true); if (m.U.Sposob == "") throw new Blad(409, "Najpierw podłącz radio.");
				var w = m.Wyslij(t); Wiersz o = d.Biezaca(k.Sztab); if (o != null) { r.Dz(o.S("id"), "radio", "Do wszystkich przez radio: " + w.Tekst, k.Nazwa); r.Zmiana(k.Sztab); }
				break;
			default: throw new Blad(404, "Nieznana czynność.");
		}
		return new { ok = true };
	}

	private static void Admin(Kto k) { if (!k.Admin) throw new Blad(403, "To ustawienie zmienia administrator."); }
}
