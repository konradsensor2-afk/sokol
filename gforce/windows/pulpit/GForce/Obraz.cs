using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace GForce;

public static class Obraz
{
	private static readonly List<Process> dzialaja = new List<Process>();

	private static readonly Dictionary<string, Process> usb = new Dictionary<string, Process>();

	private static readonly Dictionary<string, DateTime> proba = new Dictionary<string, DateTime>();

	public static string Program => Path.Combine(AppContext.BaseDirectory, "SokolGForce.Obraz.exe");

	public static Process Uruchom(params string[] a)
	{
		ProcessStartInfo processStartInfo = new ProcessStartInfo(Program)
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardInput = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			StandardErrorEncoding = Encoding.UTF8
		};
		foreach (string item in a)
		{
			processStartInfo.ArgumentList.Add(item);
		}
		Process process = Process.Start(processStartInfo);
		lock (dzialaja)
		{
			dzialaja.Add(process);
			return process;
		}
	}

	public static void Koniec(Process p)
	{
		lock (dzialaja)
		{
			dzialaja.Remove(p);
		}
		try
		{
			if (!p.HasExited)
			{
				p.Kill();
			}
		}
		catch (Exception ex) when ((ex is InvalidOperationException || ex is Win32Exception) ? true : false)
		{
		}
	}

	public static void Wszystko()
	{
		lock (dzialaja)
		{
			foreach (Process item in dzialaja.ToList())
			{
				Koniec(item);
			}
		}
		usb.Clear();
	}

	public static async Task<List<string>> Urzadzenia()
	{
		if (!File.Exists(Program))
		{
			return new List<string>();
		}
		Process p = Uruchom("-hide_banner", "-list_devices", "true", "-f", "dshow", "-i", "dummy");
		try
		{
			Task<string> t = p.StandardError.ReadToEndAsync();
			if (await Task.WhenAny(t, Task.Delay(8000)) != t)
			{
				return new List<string>();
			}
			return (from m in Regex.Matches(t.Result, "\"([^\"@]+)\" \\((?:video|none)\\)")
				select m.Groups[1].Value).Distinct().ToList();
		}
		finally
		{
			Koniec(p);
		}
	}

	public static void PilnujUsb(List<ZrodloD> z)
	{
		HashSet<string> moje = (from x in z
			where x.sposob == "usb" && Ustawienia.Czytaj("usb." + x.id) == "1"
			select x.id).ToHashSet();
		foreach (string item in usb.Keys.Where((string k) => !moje.Contains(k)).ToList())
		{
			Koniec(usb[item]);
			usb.Remove(item);
		}
		foreach (ZrodloD item2 in z.Where((ZrodloD x) => moje.Contains(x.id) && !usb.ContainsKey(x.id)))
		{
			if (!proba.TryGetValue(item2.id, out var value) || !(DateTime.Now - value < TimeSpan.FromSeconds(6L)))
			{
				proba[item2.id] = DateTime.Now;
				Usb(item2.id, item2.adres);
			}
		}
	}

	private static async Task Usb(string id, string urz)
	{
		Process p;
		try
		{
			p = Uruchom("-hide_banner", "-loglevel", "error", "-f", "dshow", "-rtbufsize", "64M", "-i", "video=" + urz, "-an", "-vf", "fps=10,scale=w='min(1280,iw)':h=-2", "-q:v", "6", "-f", "mjpeg", "pipe:1");
		}
		catch (Win32Exception)
		{
			return;
		}
		usb[id] = p;
		Task<string> bl = p.StandardError.ReadToEndAsync();
		byte[] ost = null;
		bool idzie = false;
		bool ogl = true;
		DateTime kiedy = DateTime.MinValue;
		try
		{
			await foreach (byte[] item in Klatki(p.StandardOutput.BaseStream))
			{
				ost = item;
				if (!idzie && (ogl || !(DateTime.Now - kiedy < TimeSpan.FromSeconds(2L))))
				{
					idzie = true;
					kiedy = DateTime.Now;
					Wyslij();
				}
			}
			if (ost == null)
			{
				string p2 = "zrodla/" + id + "/klatka";
				await Klient.Api(p2, new
				{
					blad = (((await bl).Contains("I/O error") || bl.Result.Contains("Could not run graph")) ? "Urządzenia używa inny program. Zamknij go." : ("Windows nie widzi urządzenia „" + urz + "”. Sprawdź sterownik, kabel lub połączenie Bluetooth."))
				});
			}
		}
		catch (Exception ex2) when ((ex2 is IOException || ex2 is BladApi || ex2 is InvalidOperationException) ? true : false)
		{
		}
		finally
		{
			Koniec(p);
			if (usb.TryGetValue(id, out var value) && value == p)
			{
				usb.Remove(id);
			}
		}
		async Task Wyslij()
		{
			_ = 1;
			try
			{
				int num = 0;
				try
				{
					ogl = (await Klient.Api("zrodla/" + id + "/klatka", new
					{
						foto = Convert.ToBase64String(ost)
					})).GetProperty("oglada").GetBoolean();
				}
				catch (BladApi)
				{
					num = 1;
				}
				if (num == 1)
				{
					await Task.Delay(1500);
				}
			}
			finally
			{
				idzie = false;
			}
		}
	}

	public static async IAsyncEnumerable<byte[]> Klatki(Stream s)
	{
		byte[] b = new byte[65536];
		MemoryStream m = new MemoryStream();
		int ost = 0;
		while (true)
		{
			int num;
			int n = (num = await s.ReadAsync(b));
			if (num <= 0)
			{
				break;
			}
			int od = 0;
			for (int i = 0; i < n; i++)
			{
				if (ost == 255 && b[i] == 217)
				{
					m.Write(b, od, i + 1 - od);
					od = i + 1;
					byte[] array = m.ToArray();
					m.SetLength(0L);
					if (array.Length > 200)
					{
						yield return array;
					}
				}
				ost = b[i];
			}
			m.Write(b, od, n - od);
			if (m.Length > 8000000)
			{
				m.SetLength(0L);
			}
		}
	}
}
