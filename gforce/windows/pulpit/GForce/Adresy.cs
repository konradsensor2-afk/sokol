using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace GForce;

public static class Adresy
{
	private static readonly string Gugik = Environment.GetEnvironmentVariable("SOKOL_GF_ADRESY") ?? "https://services.gugik.gov.pl/uug/";

	private static readonly HttpClient H = Nowy();

	private static HttpClient Nowy()
	{
		HttpClient httpClient = new HttpClient();
		httpClient.Timeout = TimeSpan.FromSeconds(12L);
		httpClient.DefaultRequestHeaders.UserAgent.TryParseAdd("SokolGForce/" + App.Wersja + " (+https://konradszewcctvg.org)");
		return httpClient;
	}

	public static List<string> Zapytania(string t, string miasto)
	{
		t = Regex.Replace(t.Trim(), "\\s+", " ");
		t = Regex.Replace(t, "(^|[\\s,])(ul\\.?|ulica)\\s+", "$1", RegexOptions.IgnoreCase);
		if (t.Contains(','))
		{
			return new List<string> { t };
		}
		List<string> list = new List<string>();
		string[] array = t.Split(' ');
		bool flag = false;
		int num = Math.Min(3, array.Length);
		while (num >= 1 && !flag)
		{
			string text = string.Join(" ", array.Take(num));
			if (Miejsca.Jest(text))
			{
				flag = true;
				if (num < array.Length)
				{
					list.Add(text + ", " + string.Join(" ", array.Skip(num)));
				}
			}
			num--;
		}
		if (!string.IsNullOrWhiteSpace(miasto))
		{
			list.Insert(flag ? list.Count : 0, miasto.Trim() + ", " + t);
		}
		list.Add(t);
		return list.Distinct().ToList();
	}

	public static async Task<(List<(string n, double a, double o)> l, bool siec)> Szukaj(string t, string miasto, (double la, double lo) blisko, bool osm, CancellationToken k)
	{
		bool siec = false;
		foreach (string q in Zapytania(t, miasto))
		{
			try
			{
				string json = await H.GetStringAsync(Gugik + "?request=GetAddress&address=" + Uri.EscapeDataString(q), k);
				siec = true;
				List<(string, double, double)> list = Czytaj(json, q);
				if (list.Count > 0)
				{
					return (l: list, siec: true);
				}
			}
			catch (Exception ex) when (((ex is HttpRequestException || ex is JsonException) ? true : false) || (ex is TaskCanceledException && !k.IsCancellationRequested))
			{
			}
		}
		if (!osm)
		{
			return (l: new List<(string, double, double)>(), siec: siec);
		}
		try
		{
			string text = FormattableString.Invariant($"{blisko.lo - 0.4},{blisko.la + 0.25},{blisko.lo + 0.4},{blisko.la - 0.25}");
			using JsonDocument jsonDocument = JsonDocument.Parse(await H.GetStringAsync("https://nominatim.openstreetmap.org/search?format=jsonv2&limit=6&countrycodes=pl&accept-language=pl&viewbox=" + text + "&q=" + Uri.EscapeDataString(t), k));
			return (l: (from x in jsonDocument.RootElement.EnumerateArray()
				select (string.Join(", ", x.GetProperty("display_name").GetString().Split(", ")
					.Take(4)), L(x, "lat").Value, L(x, "lon").Value)).ToList(), siec: true);
		}
		catch (Exception ex2) when (((ex2 is HttpRequestException || ex2 is JsonException || ex2 is KeyNotFoundException || ex2 is InvalidOperationException) ? true : false) || (ex2 is TaskCanceledException && !k.IsCancellationRequested))
		{
			return (l: new List<(string, double, double)>(), siec: siec);
		}
	}

	private static double? L(JsonElement e, string p)
	{
		if (!e.TryGetProperty(p, out var value))
		{
			return null;
		}
		if (!double.TryParse((value.ValueKind == JsonValueKind.String) ? value.GetString() : value.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
		{
			return null;
		}
		return result;
	}

	public static List<(string n, double a, double o)> Czytaj(string json, string q)
	{
		List<(string, double, double)> list = new List<(string, double, double)>();
		using JsonDocument jsonDocument = JsonDocument.Parse(json);
		if (!jsonDocument.RootElement.TryGetProperty("results", out var value) || value.ValueKind != JsonValueKind.Object)
		{
			return list;
		}
		foreach (JsonProperty item3 in value.EnumerateObject().Take(8))
		{
			JsonElement x = item3.Value;
			List<(double, double)> list2 = ((x.TryGetProperty("geometry_wkt", out var value2) && value2.ValueKind == JsonValueKind.String) ? (from m in Regex.Matches(value2.GetString(), "([\\d.]+)\\s+([\\d.]+)")
				select (double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture))).ToList() : new List<(double, double)>());
			(double, double) tuple;
			if (list2.Count > 0)
			{
				tuple = list2[list2.Count / 2];
			}
			else
			{
				double? num = L(x, "x");
				if (!num.HasValue)
				{
					continue;
				}
				double valueOrDefault = num.GetValueOrDefault();
				num = L(x, "y");
				if (!num.HasValue)
				{
					continue;
				}
				double valueOrDefault2 = num.GetValueOrDefault();
				tuple = (valueOrDefault, valueOrDefault2);
			}
			(double lat, double lon) tuple2 = Geo.Z1992(tuple.Item1, tuple.Item2);
			double item = tuple2.lat;
			double item2 = tuple2.lon;
			bool flag = ((item < 48.0 || item > 55.5) ? true : false);
			bool flag2 = flag;
			if (!flag2)
			{
				bool flag3 = ((item2 < 13.0 || item2 > 25.0) ? true : false);
				flag2 = flag3;
			}
			if (!flag2)
			{
				string text = (T("street") + " " + T("number")).Trim();
				string text2 = string.Join(", ", new string[2]
				{
					T("city"),
					text
				}.Where((string z) => z != ""));
				list.Add(((text2 == "") ? q : text2, item, item2));
			}
			string T(string k)
			{
				if (!x.TryGetProperty(k, out var value3) || value3.ValueKind != JsonValueKind.String)
				{
					return "";
				}
				return value3.GetString().Trim();
			}
		}
		return list;
	}
}
