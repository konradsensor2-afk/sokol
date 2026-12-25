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
    static void Adm(string k, string p, string b) { var r = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:5090/api/admin" + p); r.Method = "POST"; r.Proxy = null; r.ContentType = "application/json"; r.Headers["X-Sokol-Admin"] = k.Trim(); var d = System.Text.Encoding.UTF8.GetBytes(b); using (var s = r.GetRequestStream()) s.Write(d, 0, d.Length); r.GetResponse().Close(); }
    static int Main(string[] a) {
        baza = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SokolCCTVG"); P = Assembly.LoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Sokol.exe")).GetType("Program");
        Directory.CreateDirectory(baza);
        try {
            Spr((bool)Wolaj("StartCenter") && Odp() && Serwery().Length == 1, "okno uruchamia serwer");
            string klucz = File.ReadAllText(Path.Combine(baza, "serwer", "klucz-dowodcy.txt")); var t = DateTime.UtcNow; Sh("kill -9 " + Serwery()[0]);
            Spr(Czekaj(3, () => !Odp()) , "serwer ubity w trakcie akcji"); bool w = Czekaj(20, Odp); Spr(w && Serwery().Length == 1, "serwer wstał sam po " + (DateTime.UtcNow - t).TotalSeconds.ToString("0.0") + " s");
            Spr(klucz == File.ReadAllText(Path.Combine(baza, "serwer", "klucz-dowodcy.txt")), "te same dane i klucz po awarii");
            t = DateTime.UtcNow; Sh("kill -9 " + Serwery()[0]); Thread.Sleep(300); w = Czekaj(20, () => Serwery().Length == 1 && Odp()); Spr(w, "druga awaria pod rząd też obsłużona");
            // współpraca z CCTVG Upgraderem
            var U = P.Assembly.GetType("Upgrader"); Func<string, object[], object> u = (m, arg) => U.GetMethod(m, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, arg); string pusto = ((string)u("Recznie", null)) ?? ""; Spr(pusto.Contains("nie ma programu CCTVG Programy"), "bez Upgradera: jasny komunikat, program działa dalej");
            Spr(false.Equals(u("Trwa", null)), "bez akcji wolno aktualizować"); Adm(klucz, "/op", "{\"code\":\"PROBA\",\"goal\":\"x\",\"lat\":50.5,\"lon\":22.0}"); Spr(false.Equals(u("Trwa", null)), "akcja planowana: wolno"); Adm(klucz, "/op/status", "{\"status\":\"aktywna\"}"); Spr(true.Equals(u("Trwa", null)), "trwa akcja: aktualizacja wstrzymana"); Adm(klucz, "/op/status", "{\"status\":\"wstrzymana\"}"); Spr(true.Equals(u("Trwa", null)), "akcja wstrzymana na chwilę: aktualizacja dalej zablokowana");
            string znak = Path.Combine(baza, "wolany.txt"), sk = Path.Combine(baza, "CCTVG_Upgrader.exe"); File.WriteAllText(sk, "#!/bin/sh\necho \"$@\" > '" + znak + "'\n"); Sh("chmod +x '" + sk + "'"); u("Uruchom", new object[] { sk, false }); Spr(Czekaj(5, () => File.Exists(znak)) && File.ReadAllText(znak).Trim() == "--program sokol-cctvg", "Upgrader dostaje: --program sokol-cctvg"); string sp = Path.Combine(baza, "CCTVG Programy.exe"); File.Copy(sk, sp); Sh("chmod +x '" + sp + "'"); File.Delete(znak); u("Uruchom", new object[] { sp, false }); Spr(Czekaj(5, () => File.Exists(znak) && File.ReadAllText(znak).Trim() == "--sprawdz"), "CCTVG Programy w tle: --sprawdz"); File.Delete(znak); u("Uruchom", new object[] { sp, true }); Spr(Czekaj(5, () => File.Exists(znak) && File.ReadAllText(znak).Trim() == ""), "przycisk: otwiera okno CCTVG Programy");
            string plik = (string)U.GetProperty("PlikProgramu").GetValue(null); bool byl = Directory.Exists(Path.GetDirectoryName(plik)); int kod = (int)u("Zarejestruj", new object[] { "C:\\Użytkownicy\\Łucja Żak\\SokolCCTVG\\" }); string js = File.ReadAllText(plik); Spr(kod == 0 && js.Contains("\"kod\":\"sokol-cctvg\"") && js.Contains("\"wersja\":\"1.6.1\"") && js.Contains("ucja") && !js.Contains("CCTVG\\\\\""), "wpis dla Upgradera: " + js); Spr((int)u("Wyrejestruj", null) == 0 && !File.Exists(plik), "odinstalowanie usuwa wpis"); if (!byl) Directory.Delete(Path.GetDirectoryName(plik));
            Sh("kill -STOP " + Serwery()[0]); Spr(u("Trwa", null) == null, "serwer nie odpowiada: nie wiadomo, więc bez aktualizacji"); Sh("kill -CONT " + Serwery()[0]);
            Wolaj("StopServer"); Thread.Sleep(5000); Spr(Serwery().Length == 0 && !Odp(), "po zamknięciu programu serwer nie wraca");
            for (int i = 1; i <= 3; i++) { Wolaj("StartCenter"); Wolaj("StopServer"); Spr((bool)Wolaj("StartCenter"), "szybkie przełączenie nr " + i); int max = 0; Czekaj(5, () => { max = Math.Max(max, Serwery().Length); return false; }); Spr(max == 1, "po przełączeniu działa jeden serwer (najwięcej naraz: " + max + ")"); Wolaj("StopServer"); }
            string d = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "server", "Sokol.Server.dll"); var x = Process.Start(new ProcessStartInfo(Path.Combine(baza, "dotnet", "dotnet.exe"), "\"" + d + "\" --data \"" + baza + "/sierota\" --parent 999999") { UseShellExecute = false });
            Spr(x.WaitForExit(15000), "serwer bez okna sam się wyłącza i nie blokuje portu"); if (!x.HasExited) x.Kill();
            string log = File.ReadAllText(Path.Combine(baza, "serwer", "serwer.log")); Spr(log.IndexOf("in use") < 0, "żaden serwer nie bił się o port");
        } catch (Exception e) { Spr(false, "wyjątek " + (e.InnerException ?? e)); } finally { try { Wolaj("StopServer"); } catch { } }
        Console.WriteLine((zle == 0 ? "ZALICZONY" : "NIEZALICZONY") + " okno, błędów: " + zle); Environment.Exit(zle == 0 ? 0 : 1); return 0;
    }
}
