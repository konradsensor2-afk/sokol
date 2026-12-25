using System.Collections.Generic;

namespace GForce.Usluga;

public sealed class Wiersz : Dictionary<string, object>
{
	public string S(string k)
	{
		if (!TryGetValue(k, out var value))
		{
			return null;
		}
		return value as string;
	}

	public long N(string k)
	{
		if (TryGetValue(k, out var value) && value is long)
		{
			return (long)value;
		}
		return 0L;
	}

	public double? D(string k)
	{
		if (TryGetValue(k, out var value))
		{
			if (!(value is double))
			{
				if (value is long num)
				{
					return num;
				}
				return null;
			}
			return (double)value;
		}
		return null;
	}

	public byte[] B(string k)
	{
		if (!TryGetValue(k, out var value))
		{
			return null;
		}
		return value as byte[];
	}
}
