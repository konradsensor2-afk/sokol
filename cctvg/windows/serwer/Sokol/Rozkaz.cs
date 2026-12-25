using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Sokol;

public class Rozkaz
{
	public string Id { get; set; }
	public string Text { get; set; }
	/// <summary>all, f:formacja albo id uczestnika (jak w wiadomościach).</summary>
	public string To { get; set; }
	public bool Prio { get; set; }
	public JsonElement? Ring { get; set; }
	public long T { get; set; }
	public bool Cancelled { get; set; }
	public long CancelT { get; set; }
}

public class Odpowiedz
{
	public string Id { get; set; }
	public string Order { get; set; }
	public string Pid { get; set; }
	public string State { get; set; }
	public string Note { get; set; }
	public long T { get; set; }
}

/// <summary>Rozkazy: telefon 1.5.0 już je zna, sztab dostał je w 1.6.0.</summary>
public static class Rozkazy
{
	private static IResult Err(int code, string error) => Results.Json(new { error }, (JsonSerializerOptions)null, null, code);

	public static bool Dla(this Store s, Rozkaz r, Participant p) =>
		p.Role != "obserwator" && r.T >= p.Approved - 86400000L && (r.To == "all" || r.To == "f:" + p.Formation || r.To == p.Id);

	/// <summary>Lista dla telefonu i jej skrót: telefon prosi o nią tylko, gdy skrót się zmienił.</summary>
	public static (List<object> lista, string tag) DlaTelefonu(this Store s, Participant p, string znany)
	{
		var lista = s.Rozkazy.Values.Where(r => s.Dla(r, p)).OrderByDescending(r => r.T).Take(30).Select(r => (object)new
		{
			r.Id, r.Text, r.Prio, r.Ring, r.T, r.Cancelled,
			forMe = r.To == p.Id,
			state = s.Odpowiedzi.GetValueOrDefault(Store.Same(r.Id, p.Id))?.State ?? ""
		}).ToList();
		string tag = Store.Hash(JsonSerializer.Serialize(lista, Store.Json)).Substring(0, 12);
		return (tag == znany ? null : lista, tag);
	}

	private static JsonElement? Obszar(JsonElement b)
	{
		if (!b.TryGetProperty("ring", out var ring) || ring.ValueKind != JsonValueKind.Array) return null;
		int n = ring.GetArrayLength();
		if (n < 3 || n > 200) return null;
		foreach (var p in ring.EnumerateArray())
		{
			if (!(Math.Abs(p.Num("lat") ?? 999) <= 90) || !(Math.Abs(p.Num("lon") ?? 999) <= 180)) return null;
		}
		return ring.Clone();
	}

	public static void MapRozkazy(this IEndpointRouteBuilder app, RouteGroupBuilder admin, Store store, Sokol.Radio.MeshCore radio)
	{
		// rozkazy dla jednej osoby zostają w telefonie, bo kanał radiowy czyta cały zespół
		bool PrzezRadio(Rozkaz r) => radio.WysylaRozkazy && (r.To == "all" || r.To.StartsWith("f:"));
		admin.MapPost("/rozkaz", (JsonElement b) =>
		{
			string text = b.Str("text", 500), to = b.Str("to", 40);
			if (text.Length == 0) return Err(400, "Wpisz treść rozkazu.");
			lock (store.Gate)
			{
				if (store.Closed) return Err(409, "Brak otwartej akcji.");
				if (to.Length == 0) to = "all";
				if (to != "all" && !store.Formations.Any(f => "f:" + f.Id == to) && !store.Parts.ContainsKey(to)) return Err(400, "Nieznany odbiorca.");
				var r = new Rozkaz { Id = Store.Id(), Text = text, To = to, Prio = b.Flag("prio"), Ring = Obszar(b), T = Store.Now };
				store.Rozkazy[r.Id] = r;
				store.Write("order", r);
				if (PrzezRadio(r)) radio.Wyslij((r.Prio ? "PILNY ROZKAZ" : "ROZKAZ") + $" dla {store.Komu(r.To)}: {r.Text}");
				store.Note("DOWÓDCA", "Rozkaz dla " + store.Komu(to) + ": " + text);
				return Odp.Json(new { r.Id });
			}
		});
		admin.MapPost("/rozkaz/{id}/odwolaj", (string id) =>
		{
			lock (store.Gate)
			{
				if (!store.Rozkazy.TryGetValue(id, out var r)) return Results.NotFound();
				if (!r.Cancelled)
				{
					r.Cancelled = true;
					r.CancelT = Store.Now;
					store.Write("order", r);
					store.Note("DOWÓDCA", "Odwołano rozkaz: " + r.Text);
					if (PrzezRadio(r)) radio.Wyslij("ODWOŁANO rozkaz: " + r.Text);
				}
				return Odp.Json(new { ok = true });
			}
		});
		app.MapPost("/api/odpowiedz", (HttpContext c, JsonElement b) =>
		{
			string state = b.Str("state", 20), id = b.Str("order", 40);
			if (state is not ("przyjety" or "wykonany" or "odmowa")) return Err(400, "Nieznana odpowiedź.");
			lock (store.Gate)
			{
				var (p, bad) = store.Auth(c, late: true);
				if (bad != null) return bad;
				if (!store.Rozkazy.TryGetValue(id, out var r) || !store.Dla(r, p)) return Err(400, "Tego rozkazu już nie ma.");
				var o = new Odpowiedz { Id = Store.Same(r.Id, p.Id), Order = r.Id, Pid = p.Id, State = state, Note = b.Str("note", 200), T = Math.Min(Store.Now, (long)(b.Num("t") ?? Store.Now) + store.Zegar(p, b)) };
				if (store.Odpowiedzi.TryGetValue(o.Id, out var old) && old.State == state && old.Note == o.Note) return Odp.Json(new { ok = true });
				store.Odpowiedzi[o.Id] = o;
				store.Write("answer", o);
				store.Note(p.Call, "Rozkaz „" + r.Text + "”: " + Slownie(state) + (o.Note.Length > 0 ? " (" + o.Note + ")" : ""));
				return Odp.Json(new { ok = true });
			}
		});
	}

	public static string Slownie(string state) => state switch { "przyjety" => "przyjęty", "wykonany" => "wykonany", "odmowa" => "nie mogę", _ => "bez odpowiedzi" };

	public static string Komu(this Store s, string to) =>
		to == "all" ? "wszystkich" : to == "dowodca" ? "dowódcy" : to.StartsWith("f:") ? s.Formations.FirstOrDefault(f => f.Id == to.Substring(2))?.Name ?? to.Substring(2) : s.Parts.TryGetValue(to, out var p) ? p.Call : to;
}
