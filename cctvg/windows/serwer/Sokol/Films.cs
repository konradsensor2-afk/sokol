using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Sokol;

public static class Films
{
	public const long Max = 40000000L;

	public const int PerPerson = 40;

	public static bool Good(byte[] b)
	{
		if (b.Length >= 8)
		{
			if (b[0] != 26 || b[1] != 69 || b[2] != 223 || b[3] != 163)
			{
				if (b[4] == 102 && b[5] == 116 && b[6] == 121)
				{
					return b[7] == 112;
				}
				return false;
			}
			return true;
		}
		return false;
	}

	public static string Type(string name)
	{
		if (!name.EndsWith(".mp4"))
		{
			if (!name.EndsWith(".webm"))
			{
				return "image/jpeg";
			}
			return "video/webm";
		}
		return "video/mp4";
	}

	private static string Part(Store s, Report r)
	{
		return Path.Combine(s.Dir, "zdjecia", r.Film + ".part");
	}

	private static long Got(Store s, Report r)
	{
		FileInfo fileInfo = new FileInfo(Part(s, r));
		if (!fileInfo.Exists)
		{
			return 0L;
		}
		return fileInfo.Length;
	}

	public static Dictionary<string, long> Pending(this Store s)
	{
		return s.Reports.Values.Where((Report r) => r.Film != null && s.Photo(r.Film) == null).ToDictionary((Report r) => r.Id, (Report r) => Got(s, r));
	}

	public static (long at, bool done) Append(this Store s, Report r, long at, byte[] data)
	{
		if (s.Photo(r.Film) != null)
		{
			return (at: r.FilmSize, done: true);
		}
		long num = Got(s, r);
		if (at != num || data.Length == 0)
		{
			return (at: num, done: false);
		}
		if ((num == 0L && !Good(data)) || num + data.Length > r.FilmSize)
		{
			File.Delete(Part(s, r));
			return (at: -1L, done: false);
		}
		using (FileStream fileStream = new FileStream(Part(s, r), FileMode.Append))
		{
			fileStream.Write(data);
		}
		num += data.Length;
		if (num < r.FilmSize)
		{
			return (at: num, done: false);
		}
		File.Move(Part(s, r), Path.Combine(s.Dir, "zdjecia", r.Film), overwrite: true);
		return (at: num, done: true);
	}
}
