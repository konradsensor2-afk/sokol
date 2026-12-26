using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Sokol.Straz;

namespace Sokol;

/// <summary>Strażnik ratowników, kręgi poszukiwań i mapa zapisana na dysku.</summary>
public static class Czuwanie
{
	private static IResult Err(int code, string error) => Results.Json(new { error }, (JsonSerializerOptions)null, null, code);

	public class Krag
	{
		public string Akcja { get; set; }
		public double Lat { get; set; }
		public double Lon { get; set; }
		public long T { get; set; }
		public double Tempo { get; set; }
		public List<int> Promienie { get; set; } = new();
	}

	public static void MapCzuwanie(this RouteGroupBuilder admin, Store store)
	{
		var straz = new Straznik(Path.Combine(store.Dir, "straz.json"), Store.Now);
		straz.Nowe += s => { if (!store.Closed) store.Note("STRAŻNIK", Straznik.Opis(s, Store.Now)); };
		string plikK = Path.Combine(store.Dir, "kregi.json"); Krag krag = null;
		try { if (File.Exists(plikK)) krag = JsonSerializer.Deserialize<Krag>(File.ReadAllText(plikK)); } catch (Exception e) when (e is IOException or JsonException) { }
		var kafle = new Kafle(Path.Combine(store.Dir, "mapa"));
		long liczono = 0; List<StanCzlowieka> ost = new();

		List<StanCzlowieka> Ludzie()
		{
			lock (store.Gate)
			{
				if (store.Op == null || store.Closed || store.Op.Status == "planowana") return new();
				if (Store.Now - liczono < 2500) return ost;
				var l = store.Parts.Values.Where(p => p.Status == "aktywny" && p.Role != "obserwator").OrderBy(p => p.Call, StringComparer.Ordinal)
					.ToDictionary(p => p.Id, p => new Czlowiek { Id = p.Id, Nazwa = p.Call, Kontakt = p.LastSeen, Wejscie = p.Approved });
				long od = Store.Now - 6 * 3600000L;
				for (int i = store.Positions.Count - 1, stare = 0; i >= 0 && stare < 5000; i--)
				{
					var p = store.Positions[i]; if (p.T < od) { stare++; continue; } // spóźnione paczki mieszają kolejność
					if (l.TryGetValue(p.Pid, out var c)) c.Punkty.Add(new Punkt(p.T, p.Lat, p.Lon, p.Acc));
				}
				foreach (var c in l.Values) c.Punkty.Sort((a, b) => a.T.CompareTo(b.T));
				ost = straz.Ocen(store.Op.Id, l.Values.ToList(), Store.Now); liczono = Store.Now; return ost;
			}
		}

		admin.MapGet("/straz", () =>
		{
			var l = Ludzie(); var u = straz.Ustawienia; long t = Store.Now; Krag k; lock (store.Gate) k = krag != null && store.Op != null && krag.Akcja == store.Op.Id ? krag : null;
			return Results.Json(new { teraz = t, u.wl, u.cisza, u.bezruch, u.zmiana, ludzie = l.Select(s => new { s.Id, s.Nazwa, s.Kontakt, s.Stoi, s.WTerenie, s.Odpoczywa, s.Alarm, s.Od, s.Lat, s.Lon, s.PozT, opis = s.Alarm == "" ? "" : Straznik.Opis(s, t) }), krag = k, mapa = kafle.Stan() }, Store.Json);
		});
		admin.MapPost("/straz/ustaw", (JsonElement b) =>
		{
			if (straz.Ustaw(b.Flag("wl"), (int)(b.Num("cisza") ?? 0), (int)(b.Num("bezruch") ?? 0), (int)(b.Num("zmiana") ?? 0)) is { } zle) return Err(400, zle);
			lock (store.Gate) { liczono = 0; if (!store.Closed) store.Note("DOWÓDCA", b.Flag("wl") ? $"Strażnik: cisza {b.Num("cisza"):0} min, bezruch {b.Num("bezruch"):0} min, zmiana po {b.Num("zmiana"):0} h" : "Strażnik wyłączony"); }
			return Results.Ok(new { ok = true });
		});
		admin.MapPost("/straz/{id}/{co}", (string id, string co, JsonElement b) =>
		{
			lock (store.Gate)
			{
				if (store.Closed) return Err(409, "Brak otwartej akcji.");
				if (!store.Parts.TryGetValue(id, out var p)) return Results.NotFound();
				string r = b.Str("rodzaj", 10);
				if (co == "ok" && r is "cisza" or "bezruch" or "zmiana") { straz.Sprawdzony(id, r, Store.Now); store.Note("DOWÓDCA", $"Sprawdzono: {p.Call} ({(r == "cisza" ? "brak kontaktu" : r == "bezruch" ? "bezruch" : "czas na zmianę")})"); }
				else if (co is "odpoczynek" or "powrot") { straz.Odpoczynek(id, co == "odpoczynek", Store.Now); store.Note("DOWÓDCA", p.Call + (co == "odpoczynek" ? " odpoczywa" : " wraca do akcji")); }
				else return Err(400, "Nieznana czynność.");
				liczono = 0; return Results.Ok(new { ok = true });
			}
		});
		admin.MapPost("/kregi", (JsonElement b) =>
		{
			lock (store.Gate)
			{
				if (store.Closed) return Err(409, "Brak otwartej akcji.");
				if (b.Flag("usun")) { krag = null; File.Delete(plikK); return Results.Ok(new { ok = true }); }
				if (b.Num("lat") is not { } la || b.Num("lon") is not { } lo || Math.Abs(la) > 85 || Math.Abs(lo) > 180) return Err(400, "Wskaż miejsce.");
				long t = (long)(b.Num("t") ?? 0); double tempo = b.Num("tempo") ?? 0;
				if (t <= 0 || t > Store.Now + 60000 || t < Store.Now - 30 * 86400000L) return Err(400, "Podaj, kiedy osobę ostatnio widziano. Najwyżej 30 dni temu.");
				if (tempo is < 0 or > 10) return Err(400, "Tempo: od 0 do 10 km/h.");
				var pr = b.TryGetProperty("promienie", out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Number).Select(x => (int)Math.Clamp(x.GetDouble(), 0, 1e6)).Where(x => x > 0).Take(4).ToList() : new();
				if (pr.Any(x => x is < 20 or > 100000) || !pr.SequenceEqual(pr.OrderBy(x => x))) return Err(400, "Promienie podaj od najmniejszego, od 20 m do 100 km.");
				if (tempo == 0 && pr.Count == 0) return Err(400, "Wybierz tempo marszu albo wpisz promienie.");
				krag = new Krag { Akcja = store.Op.Id, Lat = la, Lon = lo, T = t, Tempo = tempo, Promienie = pr }; File.WriteAllText(plikK, JsonSerializer.Serialize(krag));
				store.Note("DOWÓDCA", $"Kręgi poszukiwań od {RadioSztabu.Miejsce(la, lo)}, ostatnio widziano {Raport.Hm(t)}" + (tempo > 0 ? $", marsz {tempo.ToString("0.#", Raport.Pl)} km/h" : "") + (pr.Count > 0 ? ", promienie " + string.Join(", ", pr) + " m" : ""));
				return Results.Ok(new { ok = true });
			}
		});
		admin.MapGet("/kafel", async (HttpContext c, string w, int z, int x, int y, bool? tylko) =>
		{
			var (b, typ) = await kafle.Daj(w, z, x, y, tylko == true, c.RequestAborted);
			return b == null ? Results.StatusCode(tylko == true ? 404 : 502) : Results.Bytes(b, typ);
		});
		admin.MapPost("/mapa/pobierz", (JsonElement b) =>
		{
			if (b.Num("lat") is not { } la || b.Num("lon") is not { } lo) return Err(400, "Wskaż miejsce.");
			return kafle.Pobierz(b.Str("w", 10), la, lo, (int)(b.Num("km") ?? 0)) is { } zle ? Err(400, zle) : Results.Ok(new { ok = true });
		});
		admin.MapPost("/mapa/{co}", (string co) => { if (co == "stop") kafle.Stop(); else if (co == "usun") kafle.Usun(); else return Results.NotFound(); return Results.Ok(new { ok = true }); });
	}
}
