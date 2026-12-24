using System; using System.Diagnostics; using System.IO; using System.Net; using System.Reflection; using System.Threading;
/// Uruchamia serwer PRAWDZIWYM kodem z Sokol.exe (Mono na Linuksie, nie Windows) i sprawdza strażnika: awaria, wyłączenie, szybkie przełączenie trybu.
static class Straznik {
    static Type P; static int zle; static string baza;
    static object Wolaj(string m) { return P.GetMethod(m, BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null); }
    static bool Odp() { return (bool)Wolaj("Answers"); }
    static bool Czekaj(int s, Func<bool> f) { var k = DateTime.UtcNow.AddSeconds(s); while (DateTime.UtcNow < k) { if (f()) return true; Thread.Sleep(100); } return false; }
    static string Sh(string c) { var p = Process.Start(new ProcessStartInfo("/bin/sh", "-c \"" + c + "\"") { UseShellExecute = false, RedirectStandardOutput = true }); var t = p.StandardOutput.ReadToEnd(); p.WaitForExit(); return t.Trim(); }
    static string[] Serwery() { return Sh("pgrep -f '[S]okol.Server.dll.*" + baza + "' || true").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries); }
    static void Spr(bool ok, string t) { Console.WriteLine((ok ? "OK    " : "BŁĄD  ") + t); if (!ok) zle++; }
    static int Main(string[] a) {
        baza = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SokolCCTVG"); P = Assembly.LoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Sokol.exe")).GetType("Program");
        Directory.CreateDirectory(baza);
        try {
            Spr((bool)Wolaj("StartCenter") && Odp() && Serwery().Length == 1, "okno uruchamia serwer");
            string klucz = File.ReadAllText(Path.Combine(baza, "serwer", "klucz-dowodcy.txt")); var t = DateTime.UtcNow; Sh("kill -9 " + Serwery()[0]);
            Spr(Czekaj(3, () => !Odp()) , "serwer ubity w trakcie akcji"); bool w = Czekaj(20, Odp); Spr(w && Serwery().Length == 1, "serwer wstał sam po " + (DateTime.UtcNow - t).TotalSeconds.ToString("0.0") + " s");
            Spr(klucz == File.ReadAllText(Path.Combine(baza, "serwer", "klucz-dowodcy.txt")), "te same dane i klucz po awarii");
            t = DateTime.UtcNow; Sh("kill -9 " + Serwery()[0]); Thread.Sleep(300); w = Czekaj(20, () => Serwery().Length == 1 && Odp()); Spr(w, "druga awaria pod rząd też obsłużona");
            Wolaj("StopServer"); Thread.Sleep(5000); Spr(Serwery().Length == 0 && !Odp(), "po zamknięciu programu serwer nie wraca");
            for (int i = 1; i <= 3; i++) { Wolaj("StartCenter"); Wolaj("StopServer"); Spr((bool)Wolaj("StartCenter"), "szybkie przełączenie nr " + i); int max = 0; Czekaj(5, () => { max = Math.Max(max, Serwery().Length); return false; }); Spr(max == 1, "po przełączeniu działa jeden serwer (najwięcej naraz: " + max + ")"); Wolaj("StopServer"); }
            string d = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "server", "Sokol.Server.dll"); var x = Process.Start(new ProcessStartInfo(Path.Combine(baza, "dotnet", "dotnet.exe"), "\"" + d + "\" --data \"" + baza + "/sierota\" --parent 999999") { UseShellExecute = false });
            Spr(x.WaitForExit(15000), "serwer bez okna sam się wyłącza i nie blokuje portu"); if (!x.HasExited) x.Kill();
            string log = File.ReadAllText(Path.Combine(baza, "serwer", "serwer.log")); Spr(log.IndexOf("in use") < 0, "żaden serwer nie bił się o port");
        } catch (Exception e) { Spr(false, "wyjątek " + (e.InnerException ?? e)); } finally { try { Wolaj("StopServer"); } catch { } }
        Console.WriteLine((zle == 0 ? "ZALICZONY" : "NIEZALICZONY") + " okno, błędów: " + zle); Environment.Exit(zle == 0 ? 0 : 1); return 0;
    }
}
