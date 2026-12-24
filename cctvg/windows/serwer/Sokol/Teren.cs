using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Sokol;

/// <summary>To, co psuje się w terenie: zegary, brak zasięgu, telefony oddające dane po zakończeniu akcji.</summary>
public static class Teren
{
	/// <summary>Tyle po zakończeniu akcji telefon może jeszcze dosłać ślad, zdjęcia i zgłoszenia.</summary>
	private static readonly System.Globalization.CultureInfo Pl = Raport.Pl;
	public const long PoAkcji = 86400000L;

	private static IResult Err(int code, string error) => Results.Json(new { error }, (JsonSerializerOptions)null, null, code);

	/// <summary>Różnica zegarów telefon–centrum. Poniżej minuty to zwykłe opóźnienie sieci, więc zero.</summary>
	public static long Zegar(this Store s, Participant p, JsonElement b, long najpozniej = 0)
	{
		long now = Store.Now, off = 0;
		double? tel = b.Num("now");
		if (tel is { } t && t > 0) off = now - (long)t;
		else if (najpozniej > now + 60000) off = now - najpozniej; // starsza aplikacja: próbka „z przyszłości” zdradza zły zegar
		if (Math.Abs(off) < 60000) off = 0;
		if (off != 0 && Math.Abs(off - p.ClockOff) > 60000)
		{
			p.ClockOff = off;
			s.Write("part", p);
			s.Note(p.Call, $"Zegar telefonu {(off < 0 ? "spieszy się" : "spóźnia się")} o {Math.Abs(off) / 60000} min względem centrum. Godziny są poprawiane.");
		}
		return off;
	}

	public static bool PrzyjmujePo(this Store s, Participant p) =>
		s.Op != null && s.Closed && p.Status == "aktywny" && s.Op.End > 0 && Store.Now - s.Op.End < PoAkcji;

	/// <summary>Telefony, które od zakończenia akcji nie odezwały się albo wciąż coś dosyłają.</summary>
	public static List<string> Zalegli(this Store s)
	{
		if (s.Op == null || !s.Closed || s.Op.End == 0 || Store.Now - s.Op.End > PoAkcji) return new();
		return s.Parts.Values.Where(p => p.Status == "aktywny" && (!s.Oddali.TryGetValue(p.Id, out long kiedy) || Store.Now - kiedy < 20000)).Select(p => p.Call).OrderBy(x => x).ToList();
	}

	public static void MapTeren(this RouteGroupBuilder admin, Store store)
	{
		admin.MapPost("/warunki", (JsonElement b) => Wpis("WARUNKI", new[]
		{
			(b.Num("temp") is { } t ? t.ToString("0.#", Pl) + " °C" : ""), (b.Num("wiatr") is { } w ? $"wiatr {w:0} km/h" : ""),
			b.Str("opady", 60), (b.Num("widocznosc") is { } v ? $"widoczność {v:0} m" : ""), b.Str("uwagi", 300)
		}));
		admin.MapPost("/sluzby", (JsonElement b) => Wpis("SŁUŻBY", new[]
		{
			b.Str("sluzba", 60), b.Str("czynnosc", 120), b.Str("osoba", 100), b.Str("uwagi", 300)
		}));

		IResult Wpis(string kto, string[] czesci)
		{
			string text = string.Join(", ", czesci.Where(x => x.Length > 0));
			if (text.Length == 0) return Err(400, "Wpis jest pusty.");
			lock (store.Gate)
			{
				if (store.Closed) return Err(409, "Brak otwartej akcji.");
				store.Note(kto, text);
				return Results.Ok(new { ok = true });
			}
		}
	}
}
