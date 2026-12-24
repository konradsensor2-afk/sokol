using System;
using System.Text.Json;

namespace Sokol;

public static class Photos
{
	public static byte[] Read(JsonElement b, out bool bad)
	{
		bad = false;
		string text = b.Str("photo", 8500000);
		if (text == null || text.Length <= 0)
		{
			return null;
		}
		byte[] array = new byte[text.Length];
		if (!Convert.TryFromBase64String(text, array, out var bytesWritten) || bytesWritten > 6000000 || bytesWritten < 4 || array[0] != byte.MaxValue || array[1] != 216)
		{
			bad = true;
			return null;
		}
		return array[..bytesWritten];
	}
}
