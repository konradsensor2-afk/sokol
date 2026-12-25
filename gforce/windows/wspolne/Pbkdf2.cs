using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace GForce.Wspolne;

public static class Pbkdf2
{
	public static byte[] Licz(string haslo, byte[] sol, int ile, bool sha512, int dl)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(haslo);
		try
		{
			if (!OperatingSystem.IsWindows())
			{
				return Rfc2898DeriveBytes.Pbkdf2(bytes, sol, ile, sha512 ? HashAlgorithmName.SHA512 : HashAlgorithmName.SHA256, dl);
			}
			byte[] array = new byte[dl];
			int num = BCryptOpenAlgorithmProvider(out var a, sha512 ? "SHA512" : "SHA256", null, 8);
			if (num != 0)
			{
				throw new CryptographicException($"Błąd kryptografii Windows 0x{num:x8}.");
			}
			try
			{
				num = BCryptDeriveKeyPBKDF2(a, bytes, bytes.Length, sol, sol.Length, (ulong)ile, array, dl, 0);
				if (num != 0)
				{
					throw new CryptographicException($"Błąd kryptografii Windows 0x{num:x8}.");
				}
				return array;
			}
			finally
			{
				BCryptCloseAlgorithmProvider(a, 0);
			}
		}
		finally
		{
			CryptographicOperations.ZeroMemory(bytes);
		}
	}

	[DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
	private static extern int BCryptOpenAlgorithmProvider(out nint a, string id, string impl, int f);

	[DllImport("bcrypt.dll")]
	private static extern int BCryptCloseAlgorithmProvider(nint a, int f);

	[DllImport("bcrypt.dll")]
	private static extern int BCryptDeriveKeyPBKDF2(nint a, byte[] h, int hn, byte[] s, int sn, ulong ile, byte[] o, int on, int f);
}
