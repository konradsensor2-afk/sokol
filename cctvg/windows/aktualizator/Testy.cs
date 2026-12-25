// Testy logiki „CCTVG Programy” (uruchamiane w GitHub Actions na Windows i lokalnie).
using System;
using System.Collections.Generic;
using System.IO;
using Cctvg;
namespace Cctvg { public static class App { public const string Version = "1.0.0"; } }
static class Testy
{
    static int bad, n;
    static void Is(string name, object a, object b) { n++; if (!Equals(a, b)) { bad++; Console.WriteLine("BLAD  " + name + ": jest <" + a + ">, ma byc <" + b + ">"); } }
    static int Main()
    {
        Is("wersja z kropka", Ver.Compare("1.0.", "1.0.0"), 0); Is("nowsza", Ver.Compare("1.0.0", "1.4.0"), -1); Is("1.10>1.9", Ver.Compare("1.10", "1.9"), 1); Is("pusta", Ver.Compare("", "1.0"), null);
        string tz = System.IO.Path.GetTempFileName();
        Is("zespol brak pliku", Catalog.Team(tz + ".nie").Count, 0);
        System.IO.File.WriteAllText(tz, "[{zly"); Is("zespol uszkodzony plik", Catalog.Team(tz).Count, 0);
        System.IO.File.WriteAllText(tz, "[{\"slug\":\"cctvg\",\"nazwa\":\"a\",\"opis\":\"b\",\"znak\":\"c\",\"kolor\":\"#112233\",\"szukaj\":\"abcd\",\"serwer\":\"https://api.github.com/repos/a/b\"},{\"slug\":\"test-zespol\",\"nazwa\":\"Żaba\",\"opis\":\"b\",\"znak\":\"c\",\"kolor\":\"#112233\",\"szukaj\":\"Żaba PRO\",\"serwer\":\"https://api.github.com/repos/a/b\"},{\"slug\":\"bez-szyfrowania\",\"nazwa\":\"x\",\"opis\":\"b\",\"znak\":\"c\",\"kolor\":\"#112233\",\"szukaj\":\"inny program\",\"serwer\":\"http://a.pl/f\"}]");
        { System.Collections.Generic.List<Prog> t2 = Catalog.Team(tz); Is("zespol bez podmiany sklepu", t2.Count, 1); Is("zespol rozpoznanie", Logic.Matches(t2[0], "ŻABA PRO"), true); Is("zespol oznaczenie", t2[0].Team, true); }
                string api = "https://api.github.com/repos/a-b/sokol"; Is("zespol api", Logic.GoodTeamApi(api), true); Is("zespol obce api", Logic.GoodTeamApi("https://api.github.com.zly.pl/repos/a/b"), false); foreach (string u in new[] { "../x.exe", "a/b.exe", "x.zip", "a..exe", "", null }) Is("zespol zly plik " + u, Logic.GoodTeamFile(u), false);
        Is("zespol klucz", Logic.GoodTeamKey("github_pat_" + new string('a', 60)), true); Is("zespol klucz ze sklepu", Logic.GoodTeamKey("ABCD1234-ABCD1234"), false); Is("zespol klucz bez zmiany liter", Logic.CleanTeamKey(" github_pat_aB \n"), "github_pat_aB");
        Func<string, string, string, string> w = delegate(string pr, string we, string pl) { return "{\"program\":\"" + pr + "\",\"wersja\":\"" + we + "\",\"plik\":\"" + pl + "\",\"bajty\":2097152,\"sha256\":\"" + new string('a', 64) + "\",\"data\":\"2026-12-25T10:00:00Z\"}"; };
        Server g = Net.ParseTeam(api, "sokol-gforce", "[" + w("sokol-cctvg", "9.0.0", "c.exe") + "," + w("sokol-gforce", "1.9.0", "a.exe") + "," + w("sokol-gforce", "1.10.0", "G-1.10.0.exe") + "," + w("sokol-gforce", "2.0.0", "../zly.exe") + "," + w("sokol-gforce", "1.2.0", "b.exe") + "]");
        Is("zespol najnowsza", g.Version, "1.10.0"); Is("zespol plik", g.Url, api + "/contents/wydania/G-1.10.0.exe"); Is("zespol mb", g.SizeMb, 2.0); Is("zespol nic", Net.ParseTeam(api, "sokol-gforce", "[]").Ready, false);
        System.IO.File.Delete(tz);
        Server s = Net.ParseServer("{\"ready\":true,\"version\":\"1.0.\",\"size_mb\":2.15,\"uploaded_at\":\"2026-12-17T06:58:30.405Z\",\"file\":\"exe\"}");
        Is("json ready", s.Ready, true); Is("json wersja", s.Version, "1.0"); Is("json mb", s.SizeMb, 2.15); Is("json data", s.Uploaded, new DateTime(2026, 12, 17, 6, 58, 30, 405, DateTimeKind.Utc));
        Is("apk pomijany", Net.ParseServer("{\"ready\":true,\"file\":\"apk\"}").Ready, false); Is("brak", Net.ParseServer("{\"ready\":false}").Ready, false);
        Server s14 = new Server { Ready = true, Version = "1.4.0", Uploaded = new DateTime(2026, 12, 25, 9, 36, 32, DateTimeKind.Utc) };
        Is("nie zainstalowany", Logic.Status(null, null, s14), Stan.Brak);
        Is("stary recznie", Logic.Status(new Local { Version = "1.0.0" }, null, s14), Stan.Aktualizacja);
        Is("aktualny recznie", Logic.Status(new Local { Version = "1.4.0" }, null, s14), Stan.Aktualny);
        Is("bez wersji", Logic.Status(new Local { Version = "" }, null, s14), Stan.Nieznany);
        Is("offline", Logic.Status(new Local { Version = "1.0" }, null, new Server()), Stan.Nieznany);
        Is("ten sam plik mimo innej wersji", Logic.Status(new Local { Version = "1.0.0" }, new Entry { wgrano = "2026-12-25T09:36:32.0000000Z" }, s14), Stan.Aktualny);
        Is("nowy plik ta sama wersja", Logic.Status(new Local { Version = "1.4.0" }, new Entry { wgrano = "2026-12-20T00:00:00.0000000Z" }, s14), Stan.Aktualizacja);
        Is("masz nowsza", Logic.Status(new Local { Version = "1.5.0" }, new Entry { wgrano = "2026-12-20T00:00:00.0000000Z" }, s14), Stan.Aktualny);
        foreach (string[] t in new[] { new[] { "CCTVG Spawacz CAD", "cctvg-spawacz" }, new[] { "CCTVG Moduł Rekrutacja", "cctvg1" }, new[] { "CCTVG Hydraulik PRO 1.2", "cctvg-hydraulik-windows" }, new[] { "CCTVG I.G.I", "cctvg" }, new[] { "Moduł dla Firmy", "modul-dla-firmy" }, new[] { "CCTVG Spawacz CAD DEMO", "" }, new[] { "CCTVG Programy", "" }, new[] { "Google Chrome", "" } })
        { string hit = ""; foreach (Prog p in Catalog.All) if (Logic.Matches(p, t[0])) hit += p.Slug; Is("rozpoznanie " + t[0], hit, t[1]); }
        Is("klucz czyszczony", Logic.CleanKey(" abcd1234-ABCD1234 \r\n"), "ABCD1234-ABCD1234"); Is("klucz zly", Logic.GoodKey("AB"), false); Is("klucz zly znak", Logic.GoodKey("ABCD1234\"}"), false);
        Is("r2 ok", Logic.GoodDownloadUrl("https://d1ee3f461f.r2.cloudflarestorage.com/a/b.exe?x=1"), true);
        foreach (string u in new[] { "http://d1ee.r2.cloudflarestorage.com/a", "https://r2.cloudflarestorage.com.zly.pl/a", "https://zly.pl/a.exe", "https://a@d1.r2.cloudflarestorage.com.x/", "https://d1ee.r2.cloudflarestorage.com:8443/a", "file:///c:/a.exe", "" }) Is("adres odrzucony " + u, Logic.GoodDownloadUrl(u), false);
        string f = Path.GetTempFileName(); File.WriteAllText(f, new string('x', 5000)); Is("nie exe", Logic.IsExe(f), false); File.WriteAllText(f, "MZ" + new string('x', 5000)); Is("udawane exe", Logic.IsExe(f), false); File.Delete(f);
        Is("to jest exe", Logic.IsExe(System.Reflection.Assembly.GetExecutingAssembly().Location), true);
        string k = "ABCD1234-ABCD1234"; string enc = Store.Protect(k); Is("dpapi", Store.Unprotect(enc), k); Is("dpapi ukrywa", enc.Contains("ABCD"), false); Is("dpapi zepsute", Store.Unprotect("bzdura"), "");
        Store.Dir = Path.Combine(Path.GetTempPath(), "cctvg-test-" + Guid.NewGuid().ToString("N"));
        Is("pusty stan", Store.Load().Count, 0); Dictionary<string, Entry> d = new Dictionary<string, Entry>(); d["cctvg1"] = new Entry { klucz = enc, wersja = "1.02" }; Store.Save(d); Store.Save(d); Is("zapis stanu", Store.Load()["cctvg1"].wersja, "1.02"); Is("klucz niejawny w pliku", File.ReadAllText(Path.Combine(Store.Dir, "stan.json")).Contains(k), false); Directory.Delete(Store.Dir, true);
        Console.WriteLine((n - bad) + "/" + n + " testow OK"); return bad == 0 ? 0 : 1;
    }
}
