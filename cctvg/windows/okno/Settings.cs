using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

internal static class Settings
{
	private static string FilePath(string dir)
	{
		return Path.Combine(dir, "serwer-zdalny.dat");
	}

	public static string Text(string dir)
	{
		return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(FilePath(dir)), (byte[])null, (DataProtectionScope)0));
	}

	public static CentreCode Load(string dir)
	{
		try
		{
			return CentreCode.Parse(Text(dir));
		}
		catch (Exception)
		{
			return null;
		}
	}

	public static void Save(string dir, string code)
	{
		if (code == null)
		{
			File.Delete(FilePath(dir));
		}
		else
		{
			File.WriteAllBytes(FilePath(dir), ProtectedData.Protect(Encoding.UTF8.GetBytes(code), (byte[])null, (DataProtectionScope)0));
		}
	}
}
