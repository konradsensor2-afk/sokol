using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Sokol.Radio;

namespace Sokol;

/// <summary>Łącze zapasowe bez internetu i GSM: radio MeshCore przy komputerze sztabu.</summary>
public static class RadioSztabu
{
	private static IResult Err(int code, string error) => Results.Json(new { error }, (JsonSerializerOptions)null, null, code);

	public static string Miejsce(double? la, double? lo) => la is { } a && lo is { } b ? FormattableString.Invariant($"{a:0.00000}, {b:0.00000}") : "";

	public static MeshCore MapRadio(this RouteGroupBuilder admin, Store store)
	{
		var radio = new MeshCore(Path.Combine(store.Dir, "radio.json"), t => Console.WriteLine(t));
		radio.Odebrano += w =>
		{
			lock (store.Gate)
			{
				if (store.Closed) return; // po akcji zostaje na liście radia
				string m = Miejsce(w.Lat, w.Lon), wiek = w.PozT > 0 ? $", z {Raport.Hm(w.PozT)}" : "";
				store.Note("RADIO", (w.Sos ? "SOS! " : "") + w.Od + ": " + w.Tekst + (m == "" ? "" : $" [{m}{wiek}]"));
			}
		};
		admin.MapGet("/radio", () => Results.Json(radio.Stan(), Store.Json));
		admin.MapPost("/radio/ustaw", (JsonElement b) => radio.Ustaw(b.Str("sposob", 10), b.Str("adres", 210), b.Flag("rozkazy")) is { } zle ? Err(400, zle) : Results.Ok(new { ok = true }));
		admin.MapPost("/radio/wyslij", (JsonElement b) =>
		{
			string t = b.Str("text", 500); if (t.Length == 0) return Err(400, "Wpisz wiadomość.");
			if (radio.U.Sposob == "") return Err(409, "Najpierw podłącz radio.");
			var w = radio.Wyslij(t); lock (store.Gate) { if (!store.Closed) store.Note("RADIO", "Sztab: " + w.Tekst); }
			return Results.Ok(new { ok = true });
		});
		admin.MapPost("/radio/kod", () => radio.Link() is { } l ? Results.Ok(new { link = l, svg = QrSvg.Rysuj(l) }) : Err(409, "Kod powstanie po pierwszym połączeniu z radiem."));
		admin.MapPost("/radio/nowy-klucz", () => { radio.NowyKlucz(); return Results.Ok(new { ok = true }); });
		admin.MapPost("/radio/sos/{id}/ack", (string id) =>
		{
			var w = radio.NiepotwierdzoneSos().Find(x => x.Id == id); if (!radio.Potwierdz(id, "DOWÓDCA")) return Results.NotFound();
			if (w != null) lock (store.Gate) { if (!store.Closed) store.Note("DOWÓDCA", "Potwierdzono SOS z radia: " + w.Od); }
			return Results.Ok(new { ok = true });
		});
		return radio;
	}
}
