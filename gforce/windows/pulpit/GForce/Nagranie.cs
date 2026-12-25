using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace GForce;

public sealed class Nagranie
{
	private readonly Process p;

	private Task ost = Task.CompletedTask;

	private bool koniec;

	public string Plik { get; }

	public DateTime Od { get; } = DateTime.Now;

	public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "SOKOL G-Force");

	public bool Dziala
	{
		get
		{
			if (!koniec)
			{
				return !p.HasExited;
			}
			return false;
		}
	}

	public static string Nazwa(string n, string roz)
	{
		return Path.Combine(Folder, Regex.Replace(n, "[^\\p{L}\\p{N} _-]", "").Trim() + DateTime.Now.ToString(" yyyy-MM-dd HH.mm.ss") + roz);
	}

	public Nagranie(string nazwa, int obrot)
	{
		Directory.CreateDirectory(Folder);
		Plik = Nazwa(nazwa, ".mp4");
		string text = ((obrot % 360 + 360) % 360) switch
		{
			90 => "transpose=1,", 
			180 => "transpose=1,transpose=1,", 
			270 => "transpose=2,", 
			_ => "", 
		};
		p = Obraz.Uruchom("-hide_banner", "-loglevel", "error", "-y", "-use_wallclock_as_timestamps", "1", "-f", "mjpeg", "-i", "pipe:0", "-vf", text + "fps=12,scale=w=trunc(iw/2)*2:h=trunc(ih/2)*2,format=yuv420p", "-c:v", "mpeg4", "-q:v", "4", "-movflags", "+frag_keyframe+empty_moov", Plik);
		p.StandardError.ReadToEndAsync();
	}

	public void Klatka(byte[] j)
	{
		if (koniec || !ost.IsCompleted)
		{
			return;
		}
		ost = Task.Run(async () =>
		{
			_ = 1;
			try
			{
				await p.StandardInput.BaseStream.WriteAsync(j);
				await p.StandardInput.BaseStream.FlushAsync();
			}
			catch (Exception ex) when ((ex is IOException || ex is ObjectDisposedException || ex is InvalidOperationException) ? true : false)
			{
			}
		});
	}

	public async Task Zakoncz()
	{
		if (!koniec)
		{
			koniec = true;
			await ost;
			try
			{
				p.StandardInput.Close();
			}
			catch (IOException)
			{
			}
			await Task.WhenAny(p.WaitForExitAsync(), Task.Delay(8000));
			Obraz.Koniec(p);
		}
	}
}
