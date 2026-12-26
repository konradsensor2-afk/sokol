using System;
using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using GForce.Wspolne;

namespace GForce.Usluga;

/// <summary>Plik kopii zaszyfrowany hasłem: AES-256-GCM w porcjach po 1 MB, klucz z PBKDF2-SHA512.
/// Każda porcja jest podpisana razem z nagłówkiem, numerem i znakiem końca, więc nie da się pliku uciąć ani poprzestawiać.</summary>
public static class Szyfr
{
	private const int Porcja = 1048576, Powtorzen = 210000, Nagl = 5 + 16 + 8;

	private static readonly byte[] Znak = "SGFK1"u8.ToArray();

	private static byte[] Klucz(string haslo, byte[] sol) => Pbkdf2.Licz(haslo, sol, Powtorzen, sha512: true, 32);

	private static (byte[] nonce, byte[] aad) Porcje(byte[] nag, uint nr, bool ostatnia)
	{
		byte[] n = new byte[12], a = new byte[Nagl + 5];
		nag.AsSpan(21, 8).CopyTo(n);
		BinaryPrimitives.WriteUInt32BigEndian(n.AsSpan(8), nr);
		nag.CopyTo(a, 0);
		BinaryPrimitives.WriteUInt32BigEndian(a.AsSpan(Nagl), nr);
		a[Nagl + 4] = (byte)(ostatnia ? 1 : 0);
		return (n, a);
	}

	public static void Zaszyfruj(string z, string cel, string haslo)
	{
		byte[] nag = new byte[Nagl];
		Znak.CopyTo(nag, 0);
		RandomNumberGenerator.Fill(nag.AsSpan(5));
		using AesGcm g = new AesGcm(Klucz(haslo, nag.AsSpan(5, 16).ToArray()), 16);
		using FileStream we = File.OpenRead(z), wy = File.Create(cel);
		wy.Write(nag);
		byte[] jawne = new byte[Porcja], tajne = new byte[Porcja], tag = new byte[16];
		uint nr = 0;
		bool ostatnia;
		do
		{
			int n = we.ReadAtLeast(jawne, Porcja, throwOnEndOfStream: false);
			ostatnia = we.Position == we.Length;
			var (nonce, aad) = Porcje(nag, nr++, ostatnia);
			g.Encrypt(nonce, jawne.AsSpan(0, n), tajne.AsSpan(0, n), tag, aad);
			wy.Write(tajne, 0, n);
			wy.Write(tag);
		}
		while (!ostatnia);
		wy.Flush(flushToDisk: true);
	}

	/// <summary>Zwraca false, gdy hasło jest złe albo plik uszkodzony. Wtedy nie zostawia pliku wynikowego.</summary>
	public static bool Odszyfruj(string z, string cel, string haslo)
	{
		try
		{
			using FileStream we = File.OpenRead(z);
			byte[] nag = new byte[Nagl];
			if (we.ReadAtLeast(nag, Nagl, throwOnEndOfStream: false) != Nagl || !nag.AsSpan(0, 5).SequenceEqual(Znak)) return false;
			using AesGcm g = new AesGcm(Klucz(haslo ?? "", nag.AsSpan(5, 16).ToArray()), 16);
			using FileStream wy = File.Create(cel);
			byte[] buf = new byte[Porcja + 16], jawne = new byte[Porcja];
			uint nr = 0;
			bool ostatnia;
			do
			{
				int n = we.ReadAtLeast(buf, buf.Length, throwOnEndOfStream: false) - 16;
				if (n < 0) throw new CryptographicException("Ucięty plik.");
				ostatnia = we.Position == we.Length;
				var (nonce, aad) = Porcje(nag, nr++, ostatnia);
				g.Decrypt(nonce, buf.AsSpan(0, n), buf.AsSpan(n, 16), jawne.AsSpan(0, n), aad);
				wy.Write(jawne, 0, n);
			}
			while (!ostatnia);
			return true;
		}
		catch (CryptographicException)
		{
			File.Delete(cel);
			return false;
		}
	}
}
