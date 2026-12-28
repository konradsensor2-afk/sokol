using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace GForce.Usluga;

/// <summary>Raport do wysłania osobie, która naprawia program. Same liczby i rodzaje błędów.
/// Treści komunikatów z dziennika celowo NIE wchodzą, bo mogą zawierać nazwiska, adresy i pozycje.</summary>
public sealed class Diagnostyka(Rdzen r, Siec siec, Zapisy zap, string dane, string wersja)
{
	private readonly Baza b = r.B;

	public object Raport(Kto k)
	{
		if (!k.Admin) throw new Blad(403, "Raport diagnostyczny robi administrator.");
		r.Hamuj("diag", 6, 60);
		StringBuilder s = new StringBuilder();
		void P(string n, object v) => s.Append(n).Append(": ").Append(v).Append('\n');
		using Process p = Process.GetCurrentProcess();
		TimeSpan cpu = p.TotalProcessorTime;
		long t = Stopwatch.GetTimestamp();
		Thread.Sleep(500);
		p.Refresh();
		double procent = (p.TotalProcessorTime - cpu).TotalMilliseconds / Stopwatch.GetElapsedTime(t).TotalMilliseconds / Environment.ProcessorCount * 100;
		GCMemoryInfo m = GC.GetGCMemoryInfo(GCKind.Any);
		static string MB(long x) => x / 1048576 + " MB";
		s.Append("SOKÓŁ G-Force – raport diagnostyczny\nBez nazwisk, loginów, adresów, haseł, treści i pozycji.\n\n[Program]\n");
		P("Wersja serwera", wersja);
		P("System", RuntimeInformation.OSDescription + ", " + RuntimeInformation.OSArchitecture + ", proces " + RuntimeInformation.ProcessArchitecture);
		P("Czas raportu", DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
		P("Serwer działa", $"{(Rdzen.Teraz - Zapisy.Od) / 60000} min");
		s.Append("\n[Komputer]\n");
		P("Procesor, serwer G-Force", $"{procent:F1}% z {Environment.ProcessorCount} rdzeni");
		P("Pamięć serwera", MB(p.WorkingSet64));
		P("Pamięć dostępna dla serwera", MB(m.TotalAvailableMemoryBytes));
		DriveInfo d = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(dane)));
		P("Dysk z danymi, wolne", $"{MB(d.AvailableFreeSpace)} z {MB(d.TotalSize)}" + (d.AvailableFreeSpace < 2147483648L ? "  UWAGA: mało miejsca" : ""));
		s.Append("\n[Baza]\n");
		P("Sprawdzenie", b.Jeden("PRAGMA quick_check(1)")?.Values.First() as string == "ok" ? "dobra" : "USZKODZONA");
		P("Schemat", $"{Schemat.Wersja(b)} z {Schemat.Docelowa}, SQLite {Baza.Wersja}");
		P("Rozmiar", MB(new FileInfo(b.Plik).Length));
		foreach (string x in new[] { "sztaby", "konta", "telefony", "operacje", "zdarzenia", "slady", "pliki" }) P("Wpisów, " + x, b.Jeden("SELECT count(*) n FROM " + x).N("n"));
		P("Ostatnia kopia", zap.Ostatni is long o ? $"{(Rdzen.Teraz - o) / 60000} min temu" : "nie ma");
		s.Append("\n[Łączność]\n");
		P("Prowadzi", siec.Czynny ? "tak" : "nie");
		P("Sieć dla telefonów", siec.U.Siec ? "włączona" : "wyłączona");
		P("Adresów serwera", siec.Wszystkie().Count());
		P("Serwer zapasowy", siec.U.ZapasAdresy.Count > 0 ? "podłączony" : "nie ma");
		P("Telefony widziane w ostatnich 2 min", b.Jeden("SELECT count(*) n FROM urzadzenia WHERE rodzaj='telefon' AND odlaczono IS NULL AND ostatnio>?", Rdzen.Teraz - 120000).N("n"));
		P("Komputery widziane w ostatnich 2 min", b.Jeden("SELECT count(*) n FROM sesje WHERE ostatnio>?", Rdzen.Teraz - 120000).N("n"));
		s.Append("\n[Błędy z dziennika]\n");
		List<string> bl = Bledy();
		if (bl.Count == 0) s.Append("Brak.\n");
		foreach (string x in bl) s.Append(x).Append('\n');
		return new { tekst = s.ToString(), nazwa = $"diagnostyka-{DateTime.Now:yyyyMMdd-HHmm}.txt" };
	}

	/// <summary>Z wpisu bierze tylko: datę, rodzaj czynności, typ wyjątku i miejsce w kodzie programu. Reszta zostaje w dzienniku.</summary>
	private static List<string> Bledy()
	{
		List<string> w = new List<string>();
		if (Log.Plik == null || !File.Exists(Log.Plik)) return w;
		string[] l;
		try
		{
			using FileStream f = new FileStream(Log.Plik, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			if (f.Length > 1000000) f.Seek(-1000000, SeekOrigin.End);
			l = new StreamReader(f).ReadToEnd().Split('\n');
		}
		catch (IOException)
		{
			return new List<string> { "Nie da się odczytać dziennika." };
		}
		for (int i = 0; i < l.Length; i++)
		{
			Match a = Regex.Match(l[i], @"^(\d{4}-\d\d-\d\d \d\d:\d\d):\d\d BŁĄD(?: (GET|POST) /(?:api/)?([a-z]{1,20})(?=[/:?]))?");
			if (!a.Success) continue;
			Match typ = Regex.Match(l[i], @"\b[A-Z][A-Za-z]{2,40}Exception\b");
			string gdzie = "";
			for (int j = i + 1; j < l.Length && j < i + 25 && !Regex.IsMatch(l[j], @"^\d{4}-\d\d-\d\d "); j++)
			{
				Match g = Regex.Match(l[j], @"^\s+at (GForce\.[A-Za-z0-9_.<>|`]+|Serwer\.[A-Za-z0-9_.<>|`]+)\(");
				if (!g.Success) continue;
				gdzie = g.Groups[1].Value;
				break;
			}
			w.Add(string.Join(" ", new[] { a.Groups[1].Value, a.Groups[2].Value, a.Groups[3].Value, typ.Success ? typ.Value : "błąd bez typu", gdzie }.Where(x => x.Length > 0)));
		}
		return w.TakeLast(40).ToList();
	}
}
