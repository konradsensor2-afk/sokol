using System.Collections.Generic;
using System;
using System.Linq;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Sokol;

public static class Helpers
{
	public static string Str(this JsonElement e, string name, int max)
	{
		if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
		{
			string text = value.GetString();
			if (text != null)
			{
				return text.Trim().Substring(0, Math.Min(max, text.Trim().Length));
			}
		}
		return "";
	}

	public static double? Num(this JsonElement e, string name)
	{
		if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number || !double.IsFinite(value.GetDouble()))
		{
			return null;
		}
		return value.GetDouble();
	}

	public static bool Flag(this JsonElement e, string name)
	{
		if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var value))
		{
			return value.ValueKind == JsonValueKind.True;
		}
		return false;
	}

	private static IResult Err(int code, string text)
	{
		return Results.Json(new
		{
			error = text
		}, (JsonSerializerOptions?)null, (string?)null, (int?)code);
	}

	public static (Invite, IResult) Find(this Store s, string token)
	{
		if (s.Closed)
		{
			return (null, Err(410, "Akcja jest zakończona. Zaproszenie nie działa."));
		}
		string hash = Store.Hash(token);
		Invite invite = s.Invites.Values.FirstOrDefault((Invite x) => x.Hash == hash);
		if (invite == null || invite.Revoked || invite.Expires < Store.Now || invite.Uses >= invite.MaxUses)
		{
			return (null, Err(403, "Zaproszenie jest nieważne, wykorzystane lub odwołane."));
		}
		return (invite, null);
	}

	public static (Participant, IResult) Auth(this Store s, HttpContext c, bool allowPending = false, bool late = false, bool sos = false)
	{
		string text = c.Request.Headers.Authorization.ToString();
		object obj;
		if (!text.StartsWith("Bearer "))
		{
			obj = null;
		}
		else
		{
			string text2 = text;
			obj = Store.Hash(text2.Substring(7, text2.Length - 7));
		}
		string hash = (string)obj;
		Participant participant = ((hash == null) ? null : s.Parts.Values.FirstOrDefault((Participant x) => x.SecretHash == hash));
		if (participant == null)
		{
			return (null, Err(401, "Brak dostępu. Dołącz ponownie z nowym zaproszeniem."));
		}
		if (s.Closed)
		{
			bool przyjmuje = s.PrzyjmujePo(participant);
			if (przyjmuje)
			{
				s.Oddali[participant.Id] = (late ? Store.Now : s.Oddali.GetValueOrDefault(participant.Id, Store.Now - 20000L));
				if (late)
				{
					return (participant, null);
				}
			}
			return (null, Results.Json(new
			{
				error = "Akcja została zakończona. Dostęp wygasł.",
				late = przyjmuje
			}, (JsonSerializerOptions?)null, (string?)null, (int?)410));
		}
		bool flag;
		switch (participant.Status)
		{
		case "usunięty":
		case "odrzucony":
		case "wyszedł":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return (null, Err(403, "Dostęp do akcji został odebrany."));
		}
		if (participant.Status != "aktywny")
		{
			if (!allowPending)
			{
				return (null, Err(403, "Czekasz na akceptację dowódcy."));
			}
			return (participant, null);
		}
		if (!sos && participant.LeaseUntil <= Store.Now && s.Seats(participant.Id) >= 90)
		{
			return (null, Err(409, "Brak miejsc: limit 90 telefonów."));
		}
		participant.LeaseUntil = Store.Now + 300000;
		return (participant, null);
	}

	public static bool Archive(this Store s)
	{
		lock (s.Gate)
		{
			if (s.Op == null || s.Op.Status != "zakończona")
			{
				return false;
			}
			s.Rotate();
			return true;
		}
	}
}
