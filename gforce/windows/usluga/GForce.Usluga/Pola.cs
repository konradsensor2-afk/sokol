using System;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GForce.Usluga;

public static class Pola
{
	public static string T(this JsonElement e, string n, int max, bool wymagane = false, string opis = null, bool wiele = false)
	{
		string input = ((e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var value) && value.ValueKind == JsonValueKind.String) ? value.GetString() : "");
		input = Regex.Replace(input, wiele ? "[\\p{Cf}]|[^\\P{Cc}\\n]" : "[\\p{Cc}\\p{Cf}\\p{Zl}\\p{Zp}]", " ");
		if (!wiele)
		{
			input = Regex.Replace(input, "\\s+", " ");
		}
		input = input.Trim();
		if (input.Length > max)
		{
			throw new Blad(400, $"{opis ?? n}: najwyżej {max} znaków.");
		}
		if (wymagane && input.Length == 0)
		{
			throw new Blad(400, "Uzupełnij pole: " + (opis ?? n) + ".");
		}
		return input;
	}

	public static string Tajne(this JsonElement e, string n)
	{
		if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(n, out var value) || value.ValueKind != JsonValueKind.String)
		{
			return null;
		}
		return value.GetString();
	}

	public static bool Jest(this JsonElement e, string n)
	{
		if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var value))
		{
			return value.ValueKind != JsonValueKind.Null;
		}
		return false;
	}

	public static double? L(this JsonElement e, string n)
	{
		if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(n, out var value) || value.ValueKind != JsonValueKind.Number)
		{
			return null;
		}
		return value.GetDouble();
	}

	public static bool Tak(this JsonElement e, string n)
	{
		if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var value))
		{
			return value.ValueKind == JsonValueKind.True;
		}
		return false;
	}

	public static string Z(this JsonElement e, string n, string opis, params string[] z)
	{
		string text = e.T(n, 60);
		if (!z.Contains(text))
		{
			throw new Blad(400, "Wybierz: " + opis + ".");
		}
		return text;
	}

	public static (double lat, double lon) Wsp(this JsonElement e)
	{
		double? num = e.L("lat");
		if (num.HasValue)
		{
			double valueOrDefault = num.GetValueOrDefault();
			num = e.L("lon");
			if (num.HasValue)
			{
				double valueOrDefault2 = num.GetValueOrDefault();
				if (double.IsFinite(valueOrDefault) && double.IsFinite(valueOrDefault2) && !(Math.Abs(valueOrDefault) > 84.0) && !(Math.Abs(valueOrDefault2) > 180.0))
				{
					return (lat: valueOrDefault, lon: valueOrDefault2);
				}
			}
		}
		throw new Blad(400, "Podaj poprawne współrzędne.");
	}
}
