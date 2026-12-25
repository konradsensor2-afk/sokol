using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace GForce;

public static class Geo
{
	private const double A = 6378137.0;

	private const double F = 0.0033528106647474805;

	private const double K0 = 0.9996;

	private const double R = Math.PI / 180.0;

	private static readonly double N = 0.0016792203863837047;

	private static readonly double A1 = 6378137.0 / (1.0 + N) * (1.0 + N * N / 4.0 + N * N * N * N / 64.0);

	private static readonly double E2 = Math.Sqrt(0.0066943799901413165);

	private static readonly double[] Al = new double[3]
	{
		N / 2.0 - 2.0 * N * N / 3.0 + 5.0 * N * N * N / 16.0,
		13.0 * N * N / 48.0 - 3.0 * N * N * N / 5.0,
		61.0 * N * N * N / 240.0
	};

	private static readonly double[] Be = new double[3]
	{
		N / 2.0 - 2.0 * N * N / 3.0 + 37.0 * N * N * N / 96.0,
		N * N / 48.0 + N * N * N / 15.0,
		17.0 * N * N * N / 480.0
	};

	private static readonly double[] De = new double[3]
	{
		2.0 * N - 2.0 * N * N / 3.0 - 2.0 * N * N * N,
		7.0 * N * N / 3.0 - 8.0 * N * N * N / 5.0,
		56.0 * N * N * N / 15.0
	};

	private const string Pasy = "CDEFGHJKLMNPQRSTUVWX";

	private const string Rz = "ABCDEFGHJKLMNPQRSTUV";

	public static int Strefa(double lat, double lon)
	{
		int value = (int)Math.Floor((lon + 180.0) / 6.0) + 1;
		if (lat >= 56.0 && lat < 64.0 && lon >= 3.0 && lon < 12.0)
		{
			value = 32;
		}
		return Math.Clamp(value, 1, 60);
	}

	public static (double e, double n) Utm(double lat, double lon, int z)
	{
		double a = lat * (Math.PI / 180.0);
		double num = (lon - (double)(z * 6 - 183)) * (Math.PI / 180.0);
		double num2 = Math.Sin(a);
		double num3 = Math.Sinh(Math.Atanh(num2) - E2 * Math.Atanh(E2 * num2));
		double num4 = Math.Atan2(num3, Math.Cos(num));
		double num5 = Math.Atanh(Math.Sin(num) / Math.Sqrt(1.0 + num3 * num3));
		double num6 = num5;
		double num7 = num4;
		for (int i = 1; i <= 3; i++)
		{
			num6 += Al[i - 1] * Math.Cos((double)(2 * i) * num4) * Math.Sinh((double)(2 * i) * num5);
			num7 += Al[i - 1] * Math.Sin((double)(2 * i) * num4) * Math.Cosh((double)(2 * i) * num5);
		}
		return (e: 500000.0 + 0.9996 * A1 * num6, n: 0.9996 * A1 * num7 + ((lat < 0.0) ? 10000000.0 : 0.0));
	}

	public static (double lat, double lon) ZUtm(double e, double n, int z, bool pld = false)
	{
		double num = (n - (pld ? 10000000.0 : 0.0)) / (0.9996 * A1);
		double num2 = (e - 500000.0) / (0.9996 * A1);
		double num3 = num;
		double num4 = num2;
		for (int i = 1; i <= 3; i++)
		{
			num3 -= Be[i - 1] * Math.Sin((double)(2 * i) * num) * Math.Cosh((double)(2 * i) * num2);
			num4 -= Be[i - 1] * Math.Cos((double)(2 * i) * num) * Math.Sinh((double)(2 * i) * num2);
		}
		double num5 = Math.Asin(Math.Sin(num3) / Math.Cosh(num4));
		double num6 = num5;
		for (int j = 1; j <= 3; j++)
		{
			num6 += De[j - 1] * Math.Sin((double)(2 * j) * num5);
		}
		return (lat: num6 / (Math.PI / 180.0), lon: (double)(z * 6 - 183) + Math.Atan2(Math.Sinh(num4), Math.Cos(num3)) / (Math.PI / 180.0));
	}

	public static string Mgrs(double lat, double lon, int cyfr = 5)
	{
		if (lat < -80.0 || lat > 84.0)
		{
			return "poza MGRS";
		}
		int num = Strefa(lat, lon);
		(double e, double n) tuple = Utm(lat, lon, num);
		double item = tuple.e;
		double item2 = tuple.n;
		char value = "CDEFGHJKLMNPQRSTUVWX"[Math.Min(19, (int)((lat + 80.0) / 8.0))];
		int num2 = (int)(item / 100000.0);
		int num3 = (int)(item2 / 100000.0) % 20;
		char value2 = "ABCDEFGHJKLMNPQRSTUVWXYZ"[(num - 1) % 3 * 8 + num2 - 1];
		char value3 = "ABCDEFGHJKLMNPQRSTUV"[(num3 + ((num % 2 == 0) ? 5 : 0)) % 20];
		double num4 = Math.Pow(10.0, 5 - cyfr);
		return $"{num}{value} {value2}{value3} {((int)(item % 100000.0 / num4)).ToString("D" + cyfr)} {((int)(item2 % 100000.0 / num4)).ToString("D" + cyfr)}";
	}

	private static (double, double)? ZMgrs(string s)
	{
		Match match = Regex.Match(s.ToUpperInvariant().Replace(" ", ""), "^(\\d{1,2})([C-HJ-NP-X])([A-HJ-NP-Z])([A-HJ-NP-V])(\\d{2,10})$");
		if (!match.Success || match.Groups[5].Length % 2 == 1)
		{
			return null;
		}
		int num = int.Parse(match.Groups[1].Value);
		if (num < 1 || num > 60)
		{
			return null;
		}
		char value = match.Groups[2].Value[0];
		int num2 = "ABCDEFGHJKLMNPQRSTUVWXYZ".IndexOf(match.Groups[3].Value[0]) - (num - 1) % 3 * 8 + 1;
		if (num2 < 1 || num2 > 8)
		{
			return null;
		}
		int num3 = ("ABCDEFGHJKLMNPQRSTUV".IndexOf(match.Groups[4].Value[0]) - ((num % 2 == 0) ? 5 : 0) + 20) % 20;
		int num4 = match.Groups[5].Length / 2;
		double num5 = Math.Pow(10.0, 5 - num4);
		double e = (double)(num2 * 100000) + (double)int.Parse(match.Groups[5].Value.Substring(0, num4)) * num5 + ((num4 < 5) ? (num5 / 2.0) : 0.5);
		double num6 = num3 * 100000;
		string value2 = match.Groups[5].Value;
		int num7 = num4;
		double num8 = num6 + (double)int.Parse(value2.Substring(num7, value2.Length - num7)) * num5 + ((num4 < 5) ? (num5 / 2.0) : 0.5);
		double num9 = "CDEFGHJKLMNPQRSTUVWX".IndexOf(value) * 8 - 80;
		bool pld = num9 < 0.0;
		for (double item = Utm(num9, num * 6 - 183, num).n; num8 < item - 1000.0; num8 += 2000000.0)
		{
		}
		var (num10, item2) = ZUtm(e, num8, num, pld);
		if (!(Math.Abs(num10 - num9 - 4.0) < 9.0))
		{
			return null;
		}
		return (num10, item2);
	}

	public static (double lat, double lon)? Czytaj(string s)
	{
		s = (s ?? "").Trim();
		if (s == "")
		{
			return null;
		}
		(double, double)? tuple = ZMgrs(s);
		if (tuple.HasValue)
		{
			return tuple.GetValueOrDefault();
		}
		string text = s.ToUpperInvariant().Replace('′', '\'').Replace('’', '\'')
			.Replace('″', '"')
			.Replace("''", "\"");
		Match d = Regex.Match(text, "^([NS])?\\s*(\\d{1,2})[°\\s]\\s*(\\d{1,2})['\\s]\\s*(?:(\\d{1,2}(?:[.,]\\d+)?)\"?)?\\s*([NS])?[\\s,;]+([EW])?\\s*(\\d{1,3})[°\\s]\\s*(\\d{1,2})['\\s]\\s*(?:(\\d{1,2}(?:[.,]\\d+)?)\"?)?\\s*([EW])?$");
		if (d.Success && text.IndexOfAny(new char[2] { '°', '\'' }) >= 0)
		{
			double num = L(2) + L(3) / 60.0 + L(4) / 3600.0;
			double num2 = L(7) + L(8) / 60.0 + L(9) / 3600.0;
			if ((d.Groups[1].Value + d.Groups[5].Value).Contains('S'))
			{
				num = 0.0 - num;
			}
			if ((d.Groups[6].Value + d.Groups[10].Value).Contains('W'))
			{
				num2 = 0.0 - num2;
			}
			return Ok(num, num2);
		}
		Match match = Regex.Match(text, "^([+-]?\\d{1,2}(?:[.,]\\d+)?)\\s*°?\\s*([NS])?\\s*[,;\\s]\\s*([+-]?\\d{1,3}(?:[.,]\\d+)?)\\s*°?\\s*([EW])?$");
		if (!match.Success)
		{
			return null;
		}
		double num3 = double.Parse(match.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
		double num4 = double.Parse(match.Groups[3].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
		return Ok((match.Groups[2].Value == "S") ? (0.0 - num3) : num3, (match.Groups[4].Value == "W") ? (0.0 - num4) : num4);
		double L(int i)
		{
			if (!d.Groups[i].Success)
			{
				return 0.0;
			}
			return double.Parse(d.Groups[i].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
		}
		static (double, double)? Ok(double a, double o)
		{
			if (!(Math.Abs(a) <= 84.0) || !(Math.Abs(o) <= 180.0))
			{
				return null;
			}
			return (a, o);
		}
	}

	public static string Dms(double lat, double lon)
	{
		return Q(lat, 2, 'N', 'S') + " " + Q(lon, 3, 'E', 'W');
		static string Q(double v, int s, char p, char m)
		{
			long num = (long)Math.Round(Math.Abs(v) * 3600.0);
			return $"{(num / 3600).ToString("D" + s)}°{num / 60 % 60:D2}′{num % 60:D2}″{((v < 0.0) ? m : p)}";
		}
	}

	public static string Dd(double lat, double lon)
	{
		IFormatProvider invariantCulture = CultureInfo.InvariantCulture;
		DefaultInterpolatedStringHandler handler = new DefaultInterpolatedStringHandler(2, 2, invariantCulture);
		handler.AppendFormatted(lat, "F5");
		handler.AppendLiteral(", ");
		handler.AppendFormatted(lon, "F5");
		return string.Create(invariantCulture, ref handler);
	}

	public static double Odl(double a, double o, double b, double p)
	{
		double d = Math.Pow(Math.Sin((b - a) * (Math.PI / 180.0) / 2.0), 2.0) + Math.Cos(a * (Math.PI / 180.0)) * Math.Cos(b * (Math.PI / 180.0)) * Math.Pow(Math.Sin((p - o) * (Math.PI / 180.0) / 2.0), 2.0);
		return 12742000.0 * Math.Asin(Math.Sqrt(d));
	}

	public static double Azymut(double a, double o, double b, double p)
	{
		return (Math.Atan2(Math.Sin((p - o) * (Math.PI / 180.0)) * Math.Cos(b * (Math.PI / 180.0)), Math.Cos(a * (Math.PI / 180.0)) * Math.Sin(b * (Math.PI / 180.0)) - Math.Sin(a * (Math.PI / 180.0)) * Math.Cos(b * (Math.PI / 180.0)) * Math.Cos((p - o) * (Math.PI / 180.0))) / (Math.PI / 180.0) + 360.0) % 360.0;
	}

	public static double Pole(IList<double[]> k)
	{
		if (k.Count < 3)
		{
			return 0.0;
		}
		double num = k[0][0];
		double num2 = 111320.0 * Math.Cos(num * (Math.PI / 180.0));
		double num3 = 0.0;
		for (int i = 0; i < k.Count; i++)
		{
			double[] array = k[i];
			double[] array2 = k[(i + 1) % k.Count];
			num3 += (array[1] - k[0][1]) * num2 * (array2[0] - num) * 110574.0 - (array2[1] - k[0][1]) * num2 * (array[0] - num) * 110574.0;
		}
		return Math.Abs(num3) / 2.0;
	}

	public static string M(double m)
	{
		if (!(m < 1000.0))
		{
			return $"{m / 1000.0:F2} km";
		}
		return $"{m:F0} m";
	}

	public static string Ha(double m2)
	{
		if (!(m2 < 1000000.0))
		{
			return $"{m2 / 1000000.0:F2} km²";
		}
		return $"{m2 / 10000.0:F1} ha";
	}

	public static DateTime Czas(long t)
	{
		return DateTimeOffset.FromUnixTimeMilliseconds(t).LocalDateTime;
	}

	public static string Dtg(long t)
	{
		DateTimeOffset dateTimeOffset = DateTimeOffset.FromUnixTimeMilliseconds(t).ToLocalTime();
		int num = (int)Math.Round(dateTimeOffset.Offset.TotalHours);
		char c;
		if (num != 0)
		{
			c = ((num > 0) ? "ABCDEFGHIKLM"[Math.Min(num, 12) - 1] : "NOPQRSTUVWXY"[Math.Min(-num, 12) - 1]);
		}
		else
		{
			c = 'Z';
		}
		return dateTimeOffset.ToString("ddHHmm") + c + (new string[12]
		{
			"STY", "LUT", "MAR", "KWI", "MAJ", "CZE", "LIP", "SIE", "WRZ", "PAŹ",
			"LIS", "GRU"
		})[dateTimeOffset.Month - 1] + dateTimeOffset.ToString("yy");
	}

	public static (double lat, double lon) Z1992(double e, double n)
	{
		var (item, num) = ZUtm((e - 500000.0) * 0.9996 / 0.9993 + 500000.0, (n + 5300000.0) * 0.9996 / 0.9993, 33);
		return (lat: item, lon: num + 4.0);
	}

	public static string Hm(long t)
	{
		return Czas(t).ToString("HH:mm");
	}

	public static string Dhm(long t)
	{
		return Czas(t).ToString("dd.MM.yyyy HH:mm");
	}
}
