#:property PublishAot=false
#:property Nullable=disable
// Składa 32-bitowy instalator sztabu G-Force na Windows. Uruchamia go ZROB-INSTALATOR.bat. Ten sam przepis co buduj-gforce.sh, bez Linuksa.
// Test bez kompilacji: dotnet run narzedzia/zrob-instalator.cs -- --gotowe KATALOG (podfoldery usluga, pulpit, aktualizator)
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

Console.OutputEncoding = Encoding.UTF8;
string R = Directory.GetCurrentDirectory(), W = Path.Combine(R, "gforce", "windows"), B = Path.Combine(R, "wynik", "instalator"), P = Path.Combine(B, "pliki"), log = Path.Combine(R, "wynik", "instalator.txt");
string gotowe = args.Length == 2 && args[0] == "--gotowe" ? args[1] : null;
try
{
	if (!Directory.Exists(W)) throw new Exception("Uruchom ZROB-INSTALATOR.bat z rozpakowanego folderu, nie z wnętrza pliku ZIP.");
	if (Directory.Exists(B)) Directory.Delete(B, true);
	Directory.CreateDirectory(P); File.WriteAllText(log, "");
	string Wer(string d) => Regex.Match(File.ReadAllText(Path.Combine(W, d, "Properties", "AssemblyInfo.cs")), "AssemblyInformationalVersion\\(\"([0-9.]+)\"\\)").Groups[1].Value;
	string wersja = Wer("pulpit"); if (wersja == "" || wersja != Wer("usluga")) throw new Exception("Różne wersje okien i serwera.");
	string nsis = new[] { Environment.GetEnvironmentVariable("MAKENSIS"), @"C:\Program Files (x86)\NSIS\makensis.exe", @"C:\Program Files\NSIS\makensis.exe", "/usr/bin/makensis" }.FirstOrDefault(x => x != null && File.Exists(x)) ?? throw new Exception("Brakuje programu NSIS. Zainstaluj go ze strony https://nsis.sourceforge.io i uruchom ten plik jeszcze raz.");
	string G(string n) => gotowe != null ? Path.Combine(Path.GetFullPath(gotowe), n) : Path.Combine(B, n);
	if (gotowe == null)
	{
		Krok("1 z 5  Kompiluję serwer", "dotnet", "publish", Path.Combine(W, "usluga"), "-c", "Release", "-o", G("usluga"));
		Krok("2 z 5  Kompiluję okna sztabu", "dotnet", "publish", Path.Combine(W, "pulpit"), "-c", "Release", "-o", G("pulpit"));
		Krok("3 z 5  Kompiluję aktualizator", "dotnet", "build", Path.Combine(R, "cctvg", "windows", "aktualizator"), "-c", "Release", "-o", G("aktualizator"));
	}
	Console.WriteLine("4 z 5  Składam pliki");
	Kopiuj(G("usluga"), P); Kopiuj(G("pulpit"), P); // wspólne pliki biorą się z okien: tam WindowsBase.dll jest pełny
	foreach (string f in Directory.GetFiles(P, "*.pdb").Append(Path.Combine(P, "web.config"))) File.Delete(f);
	Kopiuj(Path.Combine(W, "lib"), P); File.Copy(Path.Combine(W, "LICENCJE.txt"), Path.Combine(P, "LICENCJE.txt"), true);
	string apk = Directory.GetFiles(Path.Combine(R, "gforce", "wydane"), "*.apk").MaxBy(f => Version.Parse(Regex.Match(f, @"(\d+\.\d+\.\d+)\.apk$").Groups[1].Value));
	byte[] ab = File.ReadAllBytes(apk); using (JsonDocument o = JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(apk, ".json")))) if (o.RootElement.GetProperty("sha256").GetString() != Convert.ToHexStringLower(SHA256.HashData(ab))) throw new Exception("Aplikacja Android nie zgadza się z opisem.");
	File.Copy(apk, Path.Combine(P, "SOKOL-G-FORCE.apk"), true); File.Copy(Path.ChangeExtension(apk, ".json"), Path.Combine(P, "SOKOL-G-FORCE.json"), true);
	Kopiuj(Path.Combine(W, "materialy"), Path.Combine(P, "materialy")); // film, zdjęcia, certyfikat
	if (File.ReadAllText(Path.Combine(W, "materialy", "wersja.txt")).Trim() != wersja) Console.WriteLine("       UWAGA: certyfikat jest z innej wersji programu. Odśwież go: node narzedzia/materialy.js");
	string ak = Directory.CreateDirectory(Path.Combine(P, "aktualizator")).FullName;
	File.Copy(Path.Combine(G("aktualizator"), "CCTVG Programy.exe"), Path.Combine(ak, "CCTVG Programy.exe"), true); File.Copy(Path.Combine(R, "cctvg", "windows", "aktualizator", "zespol.json"), Path.Combine(ak, "zespol.json"), true);
	foreach (string f in new[] { "SokolGForce.exe", "SokolGForce.dll", "SokolGForce.Usluga.exe", "SokolGForce.Usluga.dll", "sqlite3.dll", "SokolGForce.Obraz.exe", "PresentationFramework.dll", "Microsoft.AspNetCore.dll", "coreclr.dll", "materialy/film.mp4", "materialy/film.html", "materialy/index.html", "materialy/Certyfikat.pdf" }) if (!File.Exists(Path.Combine(P, f))) throw new Exception("Brakuje pliku " + f);
	int n = Bity32(P, "SokolGForce.exe", "SokolGForce.Usluga.exe"); Console.WriteLine($"       programów i bibliotek: {n}, wszystkie 32-bitowe");
	bool podpis = OperatingSystem.IsWindows() && gotowe == null && Pytanie("Podpisać programy cyfrowo jako „CCTVG Konrad Szewc”? Klucz powstanie i zostanie tylko w Twoim koncie Windows.");
	if (podpis) podpis = Podpisz(new[] { "SokolGForce.exe", "SokolGForce.dll", "SokolGForce.Usluga.exe", "SokolGForce.Usluga.dll" }.Select(f => Path.Combine(P, f)).ToArray());
	string wy = Path.Combine(R, "wynik", $"Sokol-G-Force-V12-Instalator-32bit-{wersja}.exe"); File.Delete(wy);
	Krok("5 z 5  Pakuję instalator (kilka minut)", nsis, "-V2", "-DWERSJA=" + wersja, "-DPLIKI=" + P, "-DWYNIK=" + wy, Path.Combine(W, "instalator", "gforce.nsi"));
	if (!File.Exists(wy) || new FileInfo(wy).Length < 1000000) throw new Exception("Instalator nie powstał.");
	if (podpis) Podpisz(wy);
	Console.WriteLine($"\nGOTOWE: {wy}\nRozmiar: {new FileInfo(wy).Length / 1048576} MB\nSHA-256: {Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(wy)))}");
	return 0;
}
catch (Exception e)
{
	Console.WriteLine("\nNIE UDAŁO SIĘ: " + e.Message + "\nWyślij Claude plik: " + log);
	try { File.AppendAllText(log, "\n" + e); } catch (IOException) { }
	return 1;
}

void Krok(string opis, string prog, params string[] a)
{
	Console.WriteLine(opis);
	ProcessStartInfo i = new ProcessStartInfo(prog, a) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = prog.Contains("nsis") ? Path.Combine(W, "instalator") : R };
	using Process p = Process.Start(i); Task<string> o = p.StandardOutput.ReadToEndAsync(), b = p.StandardError.ReadToEndAsync(); p.WaitForExit(); string t = o.Result + b.Result;
	File.AppendAllText(log, "\n== " + opis + "\n" + t);
	if (p.ExitCode != 0) throw new Exception(opis + "\n" + string.Join("\n", t.Split('\n').Where(x => x.Contains("error", StringComparison.OrdinalIgnoreCase)).Distinct().Take(8)));
}

static bool Pytanie(string t)
{
	Console.Write(t + "\n       T - tak, N - nie: ");
	return (Console.ReadLine() ?? "").Trim().StartsWith("t", StringComparison.OrdinalIgnoreCase);
}

// Podpis własnym certyfikatem, bez urzędu: Windows pokaże wydawcę we właściwościach pliku, ale sam z siebie mu nie zaufa. Niczego nie dodaje do zaufanych.
// Nieudany podpis nie zatrzymuje budowania: pliki zostają wtedy bez podpisu, a okno mówi o tym wprost.
bool Podpisz(params string[] pliki)
{
	string skrypt = "$ErrorActionPreference='Stop';$n='CN=CCTVG Konrad Szewc';$c=Get-ChildItem Cert:\\CurrentUser\\My -CodeSigningCert|Where-Object{$_.Subject -eq $n -and $_.NotAfter -gt (Get-Date).AddDays(30)}|Sort-Object NotAfter -Descending|Select-Object -First 1;"
		+ "if(-not $c){$c=New-SelfSignedCertificate -Type CodeSigningCert -Subject $n -KeyLength 3072 -HashAlgorithm SHA256 -NotAfter (Get-Date).AddYears(10) -CertStoreLocation Cert:\\CurrentUser\\My};"
		+ "foreach($f in $env:SOKOL_PLIKI -split '\\|'){$null=Set-AuthenticodeSignature -LiteralPath $f -Certificate $c -HashAlgorithm SHA256;$s=Get-AuthenticodeSignature -LiteralPath $f;if(-not $s.SignerCertificate -or $s.SignerCertificate.Thumbprint -ne $c.Thumbprint -or $s.Status -eq 'HashMismatch'){throw ('Brak podpisu: '+$f)}};'Odcisk: '+$c.Thumbprint";
	ProcessStartInfo i = new ProcessStartInfo("powershell.exe", new[] { "-NoProfile", "-NonInteractive", "-Command", skrypt }) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
	i.Environment["SOKOL_PLIKI"] = string.Join("|", pliki); i.Environment.Remove("PSModulePath");
	try
	{
		using Process p = Process.Start(i); Task<string> o = p.StandardOutput.ReadToEndAsync(), b = p.StandardError.ReadToEndAsync(); p.WaitForExit();
		File.AppendAllText(log, "\n== Podpis\n" + o.Result + b.Result);
		if (p.ExitCode == 0) { Console.WriteLine("       podpisane: " + pliki.Length + ". " + o.Result.Trim()); return true; }
	}
	catch (System.ComponentModel.Win32Exception e) { File.AppendAllText(log, "\n== Podpis\n" + e.Message); }
	Console.WriteLine("       UWAGA: podpis się nie udał. Instalator powstanie bez niego.");
	return false;
}

static void Kopiuj(string z, string cel)
{
	foreach (string f in Directory.GetFiles(z, "*", SearchOption.AllDirectories)) { string c = Path.Combine(cel, Path.GetRelativePath(z, f)); Directory.CreateDirectory(Path.GetDirectoryName(c)); File.Copy(f, c, true); }
}

// Żadnego pliku 64-bitowego; głównym programom pozwala użyć do 4 GB pamięci zamiast 2 GB (jak narzedzia/pe32.py).
static int Bity32(string kat, params string[] duze)
{
	int n = 0;
	foreach (string f in Directory.GetFiles(kat, "*", SearchOption.AllDirectories))
	{
		byte[] b = File.ReadAllBytes(f); if (b.Length < 256 || b[0] != 'M' || b[1] != 'Z') continue;
		int o = BitConverter.ToInt32(b, 60); n++;
		if (BitConverter.ToUInt16(b, o + 4) != 0x14c || BitConverter.ToUInt16(b, o + 24) != 0x10b) throw new Exception("To nie jest plik 32-bitowy: " + Path.GetFileName(f));
		if (duze.Contains(Path.GetFileName(f))) { b[o + 22] |= 0x20; File.WriteAllBytes(f, b); }
	}
	return n;
}
