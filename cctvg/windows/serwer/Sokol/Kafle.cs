using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Sokol;

/// <summary>Mapa Geoportalu zapisywana na dysku. Raz pobrany kawałek działa potem bez internetu.</summary>
public sealed class Kafle
{
	private static readonly string Baza = Environment.GetEnvironmentVariable("SOKOL_MAPA") ?? "https://mapy.geoportal.gov.pl/wss/service/";
	private static readonly Dictionary<string, (string p, string f)> Warstwy = new()
	{
		["orto"] = ("PZGIK/ORTO/WMS/StandardResolution", "image/jpeg"), ["topo"] = ("img/guest/TOPO/MapServer/WMSServer", "image/png"), ["relief"] = ("PZGIK/NMT/GRID1/WMS/ShadedRelief", "image/png")
	};
	private static readonly HttpClient H = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(25), MaxResponseContentBufferSize = 6_000_000 };
	private const double Pol = Math.PI * 6378137.0;

	private readonly string kat;
	private readonly SemaphoreSlim naraz = new(6);
	private readonly object gate = new();
	private CancellationTokenSource praca;
	private int razem, gotowe, bledy;

	public Kafle(string kat) => this.kat = kat;

	public object Stan() { lock (gate) return new { trwa = praca != null, razem, gotowe, bledy }; }

	/// <summary>Kafel 512 px: z to poziom siatki, czyli powiększenie mapy minus 1.</summary>
	public async Task<(byte[] b, string typ)> Daj(string w, int z, int x, int y, bool tylkoDysk, CancellationToken ct)
	{
		if (w == null || !Warstwy.TryGetValue(w, out var war) || z is < 3 or > 21 || x < 0 || y < 0 || x >= 1 << z || y >= 1 << z) return (null, null);
		string plik = Path.Combine(kat, w, z.ToString(CultureInfo.InvariantCulture), $"{x}_{y}.img");
		try
		{
			if (File.Exists(plik)) return (await File.ReadAllBytesAsync(plik, ct), war.f);
			if (tylkoDysk) return (null, null);
			await naraz.WaitAsync(ct);
			try
			{
				double a = 2 * Pol / (1 << z), x0 = -Pol + x * a, y1 = Pol - y * a;
				using var q = await H.GetAsync(Baza + war.p + "?SERVICE=WMS&REQUEST=GetMap&VERSION=1.1.1&LAYERS=Raster&STYLES=&FORMAT=" + Uri.EscapeDataString(war.f) + "&TRANSPARENT=false&SRS=EPSG:3857&WIDTH=512&HEIGHT=512&BBOX="
					+ string.Create(CultureInfo.InvariantCulture, $"{x0:F3},{y1 - a:F3},{x0 + a:F3},{y1:F3}"), ct);
				if (!q.IsSuccessStatusCode || q.Content.Headers.ContentType?.MediaType?.StartsWith("image/") != true) return (null, null);
				byte[] b = await q.Content.ReadAsByteArrayAsync(ct);
				try { Directory.CreateDirectory(Path.GetDirectoryName(plik)); string t = plik + "." + Guid.NewGuid().ToString("N") + ".tmp"; await File.WriteAllBytesAsync(t, b, CancellationToken.None); File.Move(t, plik, true); }
				catch (Exception e) when (e is IOException or UnauthorizedAccessException) { lock (gate) if (praca != null) { bledy++; } }
				return (b, war.f);
			}
			finally { naraz.Release(); }
		}
		catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException) { return (null, null); }
	}

	/// <summary>Kwadrat o boku 2·km. Im większy, tym mniejsza dokładność, żeby nie obciążać Geoportalu.</summary>
	public string Pobierz(string w, double la, double lo, int km)
	{
		if (!Warstwy.ContainsKey(w ?? "")) return "Tego podkładu nie da się zapisać. Wybierz ortofotomapę albo topograficzną.";
		if (km is not (2 or 5 or 10) || Math.Abs(la) > 80 || Math.Abs(lo) > 179) return "Wybierz 2, 5 albo 10 km.";
		try { Directory.CreateDirectory(kat); if (new DriveInfo(Path.GetFullPath(kat)).AvailableFreeSpace < 2_000_000_000) return "Za mało miejsca na dysku. Potrzeba 2 GB wolnego."; }
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return "Nie mogę zapisać mapy na dysku."; }
		int naj = km == 2 ? 17 : km == 5 ? 16 : 15; var l = new List<(int z, int x, int y)>();
		double mx = lo / 180 * Pol, my = Math.Log(Math.Tan((90 + la) * Math.PI / 360)) * 6378137.0, r = km * 1000 / Math.Cos(la * Math.PI / 180);
		for (int z = 9; z <= naj; z++)
		{
			double a = 2 * Pol / (1 << z);
			for (int x = (int)((mx - r + Pol) / a); x <= (int)((mx + r + Pol) / a); x++) for (int y = (int)((Pol - my - r) / a); y <= (int)((Pol - my + r) / a); y++) l.Add((z, x, y));
		}
		CancellationTokenSource c;
		lock (gate) { if (praca != null) return "Pobieranie już trwa."; praca = c = new(); razem = l.Count; gotowe = bledy = 0; }
		_ = Task.Run(async () =>
		{
			try
			{
				await Parallel.ForEachAsync(l, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = c.Token }, async (k, ct) =>
				{
					var (b, _) = await Daj(w, k.z, k.x, k.y, false, ct); if (b == null && !ct.IsCancellationRequested) { await Task.Delay(1500, ct); (b, _) = await Daj(w, k.z, k.x, k.y, false, ct); }
					lock (gate) { if (b == null) bledy++; else gotowe++; if (bledy >= 40 && gotowe == 0) c.Cancel(); }
				});
			}
			catch (OperationCanceledException) { }
			finally { lock (gate) praca = null; }
		});
		return null;
	}

	public void Stop() { lock (gate) praca?.Cancel(); }

	public void Usun() { Stop(); try { if (Directory.Exists(kat)) Directory.Delete(kat, true); lock (gate) razem = gotowe = bledy = 0; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
}
