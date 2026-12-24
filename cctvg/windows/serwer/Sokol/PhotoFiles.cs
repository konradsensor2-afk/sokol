using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Sokol;

public static class PhotoFiles
{
	private static readonly Regex Good = new Regex("^[0-9a-f]{12}\\.(jpg|webm|mp4)$");

	public static string Photo(this Store s, string name)
	{
		string text = Path.Combine(s.Dir, "zdjecia", name ?? "");
		if (!Good.IsMatch(name ?? "") || !File.Exists(text))
		{
			return null;
		}
		return text;
	}

	public static List<string> MissingPhotos(this Store s)
	{
		return (from p in s.Reports.Values.Select((Report r) => r.Photo).Concat(s.Reports.Values.Select((Report r) => r.Film))
			where p != null && Good.IsMatch(p) && s.Photo(p) == null
			select p).ToList();
	}

	public static bool SavePhoto(this Store s, string name, byte[] jpg)
	{
		bool num;
		if (Good.IsMatch(name ?? "") && jpg.Length >= 4)
		{
			if (name.EndsWith(".jpg"))
			{
				if (jpg.Length <= 6000000 && jpg[0] == byte.MaxValue)
				{
					num = jpg[1] == 216;
					goto IL_0061;
				}
			}
			else if ((long)jpg.Length <= 40000000L)
			{
				num = Films.Good(jpg);
				goto IL_0061;
			}
		}
		goto IL_0063;
		IL_0063:
		return false;
		IL_0061:
		if (num)
		{
			string text = Path.Combine(s.Dir, "zdjecia", name);
			File.WriteAllBytes(text + ".tmp", jpg);
			File.Move(text + ".tmp", text, overwrite: true);
			return true;
		}
		goto IL_0063;
	}
}
