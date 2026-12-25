using System;
using System.Formats.Asn1;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace GForce.Wspolne;

public sealed class Podpis : IDisposable
{
	private const string Krzywa = "1.2.840.10045.3.1.7";

	private const string KluczEc = "1.2.840.10045.2.1";

	private readonly byte[] xy;

	private readonly byte[] d;

	private readonly nint alg;

	private readonly nint uchwyt;

	private readonly ECDsa net;

	private Podpis(byte[] xy, byte[] d)
	{
		this.xy = xy;
		this.d = d;
		if (!OperatingSystem.IsWindows())
		{
			net = ECDsa.Create(new ECParameters
			{
				Curve = ECCurve.NamedCurves.nistP256,
				Q = new ECPoint
				{
					X = xy[..32],
					Y = xy[32..]
				},
				D = d
			});
			return;
		}
		Ok(BCryptOpenAlgorithmProvider(out alg, "ECDSA_P256", null, 0));
		byte[] array = new byte[72 + (d?.Length ?? 0)];
		BitConverter.TryWriteBytes(array, (d == null) ? 827540293 : 844317509);
		BitConverter.TryWriteBytes(array.AsSpan(4), 32);
		xy.CopyTo(array, 8);
		d?.CopyTo(array, 72);
		try
		{
			Ok(BCryptImportKeyPair(alg, IntPtr.Zero, (d == null) ? "ECCPUBLICBLOB" : "ECCPRIVATEBLOB", out uchwyt, array, array.Length, 0));
		}
		catch
		{
			BCryptCloseAlgorithmProvider(alg, 0);
			throw;
		}
		finally
		{
			CryptographicOperations.ZeroMemory(array);
		}
	}

	private static void Ok(int s)
	{
		if (s != 0)
		{
			throw new CryptographicException($"Biblioteka kryptograficzna Windows zwróciła błąd 0x{s:x8}.");
		}
	}

	private static byte[] Pem(string p, string etykieta)
	{
		ReadOnlySpan<char> pemData = p ?? "";
		if (PemEncoding.TryFind(pemData, out var fields))
		{
			Range label = fields.Label;
			Index start = label.Start;
			Index end = label.End;
			int length = pemData.Length;
			int offset = start.GetOffset(length);
			if (pemData.Slice(offset, end.GetOffset(length) - offset).SequenceEqual(etykieta))
			{
				label = fields.Base64Data;
				end = label.Start;
				start = label.End;
				offset = pemData.Length;
				length = end.GetOffset(offset);
				return Convert.FromBase64String(pemData.Slice(length, start.GetOffset(offset) - length).ToString());
			}
		}
		throw new CryptographicException("To nie jest plik klucza.");
	}

	private static T Czytaj<T>(Func<T> f)
	{
		try
		{
			return f();
		}
		catch (AsnContentException inner)
		{
			throw new CryptographicException("Uszkodzony plik klucza.", inner);
		}
	}

	public static Podpis Publiczny(string pem)
	{
		return Czytaj(() =>
		{
			AsnReader asnReader = new AsnReader(Pem(pem, "PUBLIC KEY"), AsnEncodingRules.DER).ReadSequence();
			AsnReader asnReader2 = asnReader.ReadSequence();
			if (asnReader2.ReadObjectIdentifier() != "1.2.840.10045.2.1" || asnReader2.ReadObjectIdentifier() != "1.2.840.10045.3.1.7")
			{
				throw new CryptographicException("Nieobsługiwany rodzaj klucza.");
			}
			int unusedBitCount;
			return new Podpis(Punkt(asnReader.ReadBitString(out unusedBitCount)), null);
		});
	}

	private static byte[] Punkt(byte[] p)
	{
		if (p.Length != 65 || p[0] != 4)
		{
			throw new CryptographicException("Nieobsługiwany zapis klucza.");
		}
		return p[1..];
	}

	public static Podpis Prywatny(string pem)
	{
		return ZPkcs8(Pem(pem, "PRIVATE KEY"));
	}

	private static Podpis ZPkcs8(byte[] b)
	{
		return Czytaj(() =>
		{
			AsnReader asnReader = new AsnReader(b, AsnEncodingRules.BER).ReadSequence();
			asnReader.ReadInteger();
			AsnReader asnReader2 = asnReader.ReadSequence();
			if (asnReader2.ReadObjectIdentifier() != "1.2.840.10045.2.1" || asnReader2.ReadObjectIdentifier() != "1.2.840.10045.3.1.7")
			{
				throw new CryptographicException("Nieobsługiwany rodzaj klucza.");
			}
			return ZEc(asnReader.ReadOctetString());
		});
	}

	private static Podpis ZEc(byte[] b)
	{
		AsnReader asnReader = new AsnReader(b, AsnEncodingRules.BER).ReadSequence();
		asnReader.ReadInteger();
		byte[] array = asnReader.ReadOctetString();
		if (array.Length != 32)
		{
			throw new CryptographicException("Uszkodzony klucz.");
		}
		byte[] array2 = null;
		while (asnReader.HasData)
		{
			Asn1Tag value = asnReader.PeekTag();
			if (value.TagClass == TagClass.ContextSpecific && value.TagValue == 1)
			{
				array2 = Punkt(asnReader.ReadSequence(value).ReadBitString(out var _));
			}
			else
			{
				asnReader.ReadEncodedValue();
			}
		}
		return new Podpis(array2 ?? throw new CryptographicException("Klucz nie zawiera części publicznej."), array);
	}

	public static Podpis Zaszyfrowany(string pem, string haslo)
	{
		byte[] bajty = Pem(pem, "ENCRYPTED PRIVATE KEY");
		(byte[] so, int n, byte[], byte[]) tuple = Czytaj(() =>
		{
			AsnReader asnReader = new AsnReader(bajty, AsnEncodingRules.BER).ReadSequence();
			AsnReader asnReader2 = asnReader.ReadSequence();
			Oid(asnReader2, "1.2.840.113549.1.5.13");
			AsnReader asnReader3 = asnReader2.ReadSequence();
			AsnReader asnReader4 = asnReader3.ReadSequence();
			Oid(asnReader4, "1.2.840.113549.1.5.12");
			AsnReader asnReader5 = asnReader4.ReadSequence();
			byte[] item5 = asnReader5.ReadOctetString();
			bool flag = !asnReader5.TryReadInt32(out var value);
			if (!flag)
			{
				flag = ((value < 1000 || value > 5000000) ? true : false);
			}
			if (flag)
			{
				throw new CryptographicException("Nieobsługiwany plik klucza.");
			}
			if (asnReader5.PeekTag().HasSameClassAndValue(Asn1Tag.Integer))
			{
				asnReader5.ReadInteger();
			}
			Oid(asnReader5.ReadSequence(), "1.2.840.113549.2.9");
			AsnReader asnReader6 = asnReader3.ReadSequence();
			Oid(asnReader6, "2.16.840.1.101.3.4.1.42");
			return (so: item5, n: value, asnReader6.ReadOctetString(), asnReader.ReadOctetString());
		});
		byte[] item = tuple.so;
		int item2 = tuple.n;
		byte[] item3 = tuple.Item3;
		byte[] item4 = tuple.Item4;
		byte[] array = Pbkdf2.Licz(haslo, item, item2, sha512: false, 32);
		byte[] array2 = null;
		try
		{
			using Aes aes = Aes.Create();
			aes.Key = array;
			array2 = aes.DecryptCbc(item4, item3);
			return ZPkcs8(array2);
		}
		finally
		{
			CryptographicOperations.ZeroMemory(array);
			if (array2 != null)
			{
				CryptographicOperations.ZeroMemory(array2);
			}
		}
		static void Oid(AsnReader r, string o)
		{
			if (r.ReadObjectIdentifier() != o)
			{
				throw new CryptographicException("Nieobsługiwany plik klucza.");
			}
		}
	}

	public static Podpis Nowy()
	{
		if (!OperatingSystem.IsWindows())
		{
			using (ECDsa eCDsa = ECDsa.Create(ECCurve.NamedCurves.nistP256))
			{
				ECParameters eCParameters = eCDsa.ExportParameters(includePrivateParameters: true);
				byte[] x = eCParameters.Q.X;
				byte[] y = eCParameters.Q.Y;
				int num = 0;
				byte[] array = new byte[x.Length + y.Length];
				ReadOnlySpan<byte> readOnlySpan = new ReadOnlySpan<byte>(x);
				readOnlySpan.CopyTo(new Span<byte>(array).Slice(num, readOnlySpan.Length));
				num += readOnlySpan.Length;
				ReadOnlySpan<byte> readOnlySpan2 = new ReadOnlySpan<byte>(y);
				readOnlySpan2.CopyTo(new Span<byte>(array).Slice(num, readOnlySpan2.Length));
				num += readOnlySpan2.Length;
				return new Podpis(array, eCParameters.D);
			}
		}
		Ok(BCryptOpenAlgorithmProvider(out var a, "ECDSA_P256", null, 0));
		nint k = 0;
		try
		{
			Ok(BCryptGenerateKeyPair(a, out k, 256, 0));
			Ok(BCryptFinalizeKeyPair(k, 0));
			byte[] array2 = new byte[104];
			Ok(BCryptExportKey(k, IntPtr.Zero, "ECCPRIVATEBLOB", array2, array2.Length, out var _, 0));
			return new Podpis(array2[8..72], array2[72..104]);
		}
		finally
		{
			if (k != 0)
			{
				BCryptDestroyKey(k);
			}
			BCryptCloseAlgorithmProvider(a, 0);
		}
	}

	public byte[] Podpisz(byte[] dane)
	{
		if (d == null)
		{
			throw new CryptographicException("Brak klucza prywatnego.");
		}
		if (net != null)
		{
			return net.SignData(dane, HashAlgorithmName.SHA256);
		}
		byte[] h = SHA256.HashData(dane);
		byte[] array = new byte[64];
		Ok(BCryptSignHash(uchwyt, IntPtr.Zero, h, 32, array, 64, out var _, 0));
		return array;
	}

	public bool Sprawdz(byte[] dane, byte[] podpis)
	{
		if (podpis.Length != 64)
		{
			return false;
		}
		if (net != null)
		{
			return net.VerifyData(dane, podpis, HashAlgorithmName.SHA256);
		}
		return BCryptVerifySignature(uchwyt, IntPtr.Zero, SHA256.HashData(dane), 32, podpis, 64, 0) == 0;
	}

	public byte[] PublicznyBajty()
	{
		AsnWriter asnWriter = new AsnWriter(AsnEncodingRules.DER);
		using (asnWriter.PushSequence())
		{
			using (asnWriter.PushSequence())
			{
				asnWriter.WriteObjectIdentifier("1.2.840.10045.2.1");
				asnWriter.WriteObjectIdentifier("1.2.840.10045.3.1.7");
			}
			byte b = 4;
			byte[] array = xy;
			int num = 0;
			byte[] array2 = new byte[1 + array.Length];
			array2[num] = b;
			num++;
			ReadOnlySpan<byte> readOnlySpan = new ReadOnlySpan<byte>(array);
			readOnlySpan.CopyTo(new Span<byte>(array2).Slice(num, readOnlySpan.Length));
			num += readOnlySpan.Length;
			asnWriter.WriteBitString(new ReadOnlySpan<byte>(array2));
		}
		return asnWriter.Encode();
	}

	public string PublicznyPem()
	{
		return PemEncoding.WriteString("PUBLIC KEY", PublicznyBajty());
	}

	public string PrywatnyPem()
	{
		AsnWriter asnWriter = new AsnWriter(AsnEncodingRules.DER);
		using (asnWriter.PushSequence())
		{
			asnWriter.WriteInteger(1L);
			asnWriter.WriteOctetString(d);
			using (asnWriter.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 1)))
			{
				byte b = 4;
				byte[] array = xy;
				int num = 0;
				byte[] array2 = new byte[1 + array.Length];
				array2[num] = b;
				num++;
				ReadOnlySpan<byte> readOnlySpan = new ReadOnlySpan<byte>(array);
				readOnlySpan.CopyTo(new Span<byte>(array2).Slice(num, readOnlySpan.Length));
				num += readOnlySpan.Length;
				asnWriter.WriteBitString(new ReadOnlySpan<byte>(array2));
			}
		}
		AsnWriter asnWriter2 = new AsnWriter(AsnEncodingRules.DER);
		using (asnWriter2.PushSequence())
		{
			asnWriter2.WriteInteger(0L);
			using (asnWriter2.PushSequence())
			{
				asnWriter2.WriteObjectIdentifier("1.2.840.10045.2.1");
				asnWriter2.WriteObjectIdentifier("1.2.840.10045.3.1.7");
			}
			asnWriter2.WriteOctetString(asnWriter.Encode());
		}
		return PemEncoding.WriteString("PRIVATE KEY", asnWriter2.Encode());
	}

	public void Dispose()
	{
		net?.Dispose();
		if (uchwyt != 0)
		{
			BCryptDestroyKey(uchwyt);
		}
		if (alg != 0)
		{
			BCryptCloseAlgorithmProvider(alg, 0);
		}
		if (d != null)
		{
			CryptographicOperations.ZeroMemory(d);
		}
	}

	[DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
	private static extern int BCryptOpenAlgorithmProvider(out nint a, string id, string impl, int f);

	[DllImport("bcrypt.dll")]
	private static extern int BCryptCloseAlgorithmProvider(nint a, int f);

	[DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
	private static extern int BCryptImportKeyPair(nint a, nint i, string typ, out nint k, byte[] b, int n, int f);

	[DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
	private static extern int BCryptExportKey(nint k, nint e, string typ, byte[] b, int n, out int r, int f);

	[DllImport("bcrypt.dll")]
	private static extern int BCryptGenerateKeyPair(nint a, out nint k, int bity, int f);

	[DllImport("bcrypt.dll")]
	private static extern int BCryptFinalizeKeyPair(nint k, int f);

	[DllImport("bcrypt.dll")]
	private static extern int BCryptDestroyKey(nint k);

	[DllImport("bcrypt.dll")]
	private static extern int BCryptSignHash(nint k, nint pad, byte[] h, int hn, byte[] s, int sn, out int r, int f);

	[DllImport("bcrypt.dll")]
	private static extern int BCryptVerifySignature(nint k, nint pad, byte[] h, int hn, byte[] s, int sn, int f);
}
