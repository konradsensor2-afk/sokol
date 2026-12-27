using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace GForce.Usluga;

/// <summary>Aplikacja na telefony dołączona do sztabu. Obok SOKOL-G-FORCE.apk leży opis .json, który robi skrypt budujący.</summary>
public static class Aplikacja
{
	public sealed record Dane(int kod, string nazwa, string sha256, long bajty);

	private static readonly object brama = new object();

	private static (DateTime czas, Dane d) pamiec;

	private static string Plik => Path.Combine(AppContext.BaseDirectory, "SOKOL-G-FORCE.apk");

	/// <summary>Certyfikat, którym podpisano wydaną aplikację (klucz ma Konrad). Z innym podpisem Android odrzuci aktualizację.</summary>
	public const string PodpisWydania = "bed9b0cbcf3ddf2150f2680f792f4e80f21567fd222cbf21b47357f44b5aa9cf";

	/// <summary>Aplikacja z modułu VR, gdy jest zainstalowany, włączony i ma ten sam podpis.</summary>
	public static Func<(string plik, Dane opis)?> ZModulu;

	/// <summary>null, gdy pliku nie ma albo nie zgadza się z opisem. Wtedy telefony nic nie proponują.</summary>
	public static Dane Opis()
	{
		Dane p = ZProgramu(), m = ZModulu?.Invoke()?.opis;
		return m != null && (p == null || m.kod > p.kod) ? m : p;
	}

	private static Dane ZProgramu()
	{
		lock (brama)
		{
			try
			{
				string o = Path.ChangeExtension(Plik, ".json");
				if (!File.Exists(o) || !File.Exists(Plik)) return null;
				DateTime t = File.GetLastWriteTimeUtc(o) > File.GetLastWriteTimeUtc(Plik) ? File.GetLastWriteTimeUtc(o) : File.GetLastWriteTimeUtc(Plik);
				if (pamiec.czas == t) return pamiec.d;
				Dane d = JsonSerializer.Deserialize<Dane>(File.ReadAllText(o));
				using FileStream f = File.OpenRead(Plik);
				if (d == null || d.kod <= 0 || f.Length != d.bajty || Convert.ToHexStringLower(SHA256.HashData(f)) != d.sha256) d = null;
				pamiec = (t, d);
				return d;
			}
			catch (Exception x) when (x is IOException or UnauthorizedAccessException or JsonException)
			{
				return null;
			}
		}
	}

	public static byte[] Bajty()
	{
		Dane o = Opis() ?? throw new Blad(404, "Sztab nie ma aplikacji do wydania.");
		return File.ReadAllBytes(o == ZProgramu() ? Plik : ZModulu().Value.plik);
	}
}
