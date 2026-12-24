using System;
using System.Security.Cryptography;

internal sealed class CentreCode
{
	public string Url;

	public string Pin;

	public string Key;

	public bool Backup;

	public static CentreCode Parse(string text)
	{
		text = (text ?? "").Trim();
		int num = text.IndexOf('?');
		bool flag = text.StartsWith("sokol://zapas?", StringComparison.OrdinalIgnoreCase);
		if (!flag && !text.StartsWith("sokol://centrum?", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		CentreCode centreCode = new CentreCode
		{
			Backup = flag
		};
		string[] array = text.Substring(num + 1).Split(new char[1] { '&' });
		foreach (string text2 in array)
		{
			int num2 = text2.IndexOf('=');
			if (num2 >= 1)
			{
				string text3 = Uri.UnescapeDataString(text2.Substring(num2 + 1));
				if (text2[0] == 'u' && num2 == 1)
				{
					centreCode.Url = text3.TrimEnd(new char[1] { '/' });
				}
				else if (text2[0] == 'f' && num2 == 1)
				{
					centreCode.Pin = text3.ToLowerInvariant();
				}
				else if (text2[0] == 'k' && num2 == 1)
				{
					centreCode.Key = text3;
				}
			}
		}
		if (centreCode.Url == null || !Uri.TryCreate(centreCode.Url, UriKind.Absolute, out Uri result) || !(result.Scheme == "https") || !(result.AbsolutePath == "/") || centreCode.Key == null || centreCode.Key.Length < 20 || centreCode.Pin == null || centreCode.Pin.Length != 64 || centreCode.Pin.Trim("0123456789abcdef".ToCharArray()).Length != 0)
		{
			return null;
		}
		return centreCode;
	}

	public static string PinOf(string pem)
	{
		string text = pem.Substring(pem.IndexOf('\n') + 1);
		text = text.Substring(0, text.IndexOf("-----", StringComparison.Ordinal));
		using SHA256 sHA = SHA256.Create();
		return BitConverter.ToString(sHA.ComputeHash(Convert.FromBase64String(text))).Replace("-", "").ToLowerInvariant();
	}
}
