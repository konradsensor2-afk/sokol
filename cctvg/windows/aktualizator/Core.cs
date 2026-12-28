// CCTVG Programy – logika: katalog, wykrywanie zainstalowanych programów, klucze, pobieranie, aktualizacje.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Cctvg
{
    public class Prog
    {
        public string Slug, Name, Desc, Mark, Color, On, Demo;
        public string[] Words;
        public string Api; public byte[] Klucz; // programy zespołu: folder z zaszyfrowanymi instalatorami i klucz do ich odczytania
        public bool Team; // program zespołu: nie ma go w sklepie, widać go tylko na komputerach z plikiem zespol.json
        public string Page { get { return Slug == "cctvg" ? Net.Site + "/igi.html" : Net.Site + "/program.html?p=" + Slug; } }
    }

    public static class Catalog
    {
        static Prog P(string slug, string name, string desc, string mark, string color, string on, string demo, params string[] words)
        { return new Prog { Slug = slug, Name = name, Desc = desc, Mark = mark, Color = color, On = on, Demo = demo, Words = words }; }
        static readonly Prog[] Shop = {
            P("cctvg-spawacz", "Spawacz CAD", "Bramy, balustrady, lista cięcia i wycena", "Sp", "#cf420d", "#ffffff", "/spawacz/demo.html", "spawacz"),
            P("cctvg-stolarz", "Stolarz 3D CAD", "Meble na wymiar, formatki i rozkrój płyt", "St", "#e8b160", "#0f2a1e", "/stolarz/demo.html", "stolarz"),
            P("cctvg-elektryk", "Elektryk PRO", "Instalacje na rzucie, zlecenia i wyceny", "El", "#ffd52e", "#0f2a1e", "/demos/elektryk-demo.html", "elektryk"),
            P("cctvg-hydraulik-windows", "Hydraulik PRO", "Wyceny, materiały i dokumentacja zleceń", "Hy", "#1d69c6", "#ffffff", "", "hydraulik"),
            P("cctvg-budowlanka", "Budowlanka PRO", "Kosztorysy, materiały i rozliczenia", "Bu", "#c9e23f", "#0f2a1e", "/demos/CCTVG_Budowlanka_DEMO.html", "budowlanka"),
            P("cctvg", "CCTVG I.G.I.", "Grafika, CAD, edycja zdjęć i podgląd 3D", "IGI", "#cb2a72", "#ffffff", "", "i.g.i", "cctvg igi"),
            P("cctvg1", "Moduł Rekrutacja", "Kandydaci, ogłoszenia i rozmowy", "Re", "#77399a", "#ffffff", "/rekrutacja/demo.html", "rekrutacja"),
            P("modul-dla-firmy", "Moduł dla Firmy", "Awizacje, przepustki i ruch na terenie firmy", "Fi", "#077374", "#ffffff", "/demos/Modul_dla_Firmy_DEMO.html", "moduł dla firmy", "modul dla firmy", "modul firmowy", "moduł firmowy")
        };
        // Sklep + programy zespołu z %LOCALAPPDATA%\CCTVG\Programy\zespol.json (wgrywa go instalator danego programu).
        public static readonly Prog[] All = Join(Team(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CCTVG", "Programy", "zespol.json")));
        static Prog[] Join(List<Prog> team) { team.AddRange(Shop); return team.ToArray(); }
        public static List<Prog> Team(string file)
        {
            List<Prog> r = new List<Prog>();
            try
            {
                if (!File.Exists(file)) return r;
                foreach (Dictionary<string, string> d in new JavaScriptSerializer().Deserialize<List<Dictionary<string, string>>>(File.ReadAllText(file, Encoding.UTF8)))
                {
                    if (!Regex.IsMatch(d["slug"], "^[a-z0-9][a-z0-9-]{0,63}$") || !Regex.IsMatch(d["kolor"], "^#[0-9a-fA-F]{6}$") || d["szukaj"].Trim().Length < 4) continue;
                    bool known = false; foreach (Prog s in Shop) known |= s.Slug == d["slug"]; foreach (Prog s in r) known |= s.Slug == d["slug"];
                    if (known) continue;
                    Prog p = P(d["slug"], d["nazwa"], d["opis"], d["znak"], d["kolor"], "#ffffff", "", d["szukaj"].Trim().ToLowerInvariant()); p.Team = true; p.Api = d["serwer"]; p.Klucz = Convert.FromBase64String(d["klucz"]);
                    if (!Logic.GoodTeamApi(p.Api) || p.Klucz.Length != 64) continue;
                    r.Add(p);
                }
            }
            catch (Exception) { r.Clear(); } // uszkodzony plik nie może zatrzymać programu
            return r;
        }
        public static Prog Find(string slug) { foreach (Prog p in All) if (p.Slug == slug) return p; return null; }
    }

    public class Local { public string Key, Name, Version, Exe; public DateTime? Date; }
    public class Server { public bool Ready; public string Url, Sha; public long Bytes; public string Version, Error; public double SizeMb; public DateTime Uploaded; }
    public class Entry { public string klucz, wgrano, wersja, rejestr; }
    public enum Stan { Brak, Aktualny, Aktualizacja, Nieznany }

    public static class Ver
    {
        // "1.0." -> 1.0 ; "1.4.0" -> 1.4.0 ; "v2.1-beta" -> 2.1
        public static int[] Parse(string s)
        {
            Match m = Regex.Match(s ?? "", @"\d+(\.\d+)*");
            if (!m.Success) return null;
            string[] a = m.Value.Split('.');
            int[] r = new int[4];
            for (int i = 0; i < 4 && i < a.Length; i++) { int v; if (!int.TryParse(a[i], out v)) return null; r[i] = v; }
            return r;
        }
        public static int? Compare(string a, string b)
        {
            int[] x = Parse(a), y = Parse(b);
            if (x == null || y == null) return null;
            for (int i = 0; i < 4; i++) if (x[i] != y[i]) return x[i] < y[i] ? -1 : 1;
            return 0;
        }
        public static string Nice(string s) { return (s ?? "").Trim().TrimEnd('.'); }
    }

    public static class Logic
    {
        public static Stan Status(Local l, Entry e, Server s)
        {
            if (l == null) return Stan.Brak;
            if (s == null || !s.Ready) return Stan.Nieznany;
            int? c = Ver.Compare(l.Version, s.Version);
            DateTime mine;
            if (e != null && !string.IsNullOrEmpty(e.wgrano) && DateTime.TryParse(e.wgrano, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out mine))
            {
                // Ten program instalował lub aktualizował „CCTVG Programy”: liczy się data wgrania pliku w sklepie.
                if (s.Uploaded <= mine.AddSeconds(1)) return Stan.Aktualny;
                return c == 1 ? Stan.Aktualny : Stan.Aktualizacja;
            }
            if (c == null) return Stan.Nieznany;
            return c < 0 ? Stan.Aktualizacja : Stan.Aktualny;
        }

        public static bool Matches(Prog p, string displayName)
        {
            string n = (displayName ?? "").ToLowerInvariant();
            if (n.Length == 0 || n.Contains("demo") || n.Contains("cctvg programy")) return false;
            foreach (string w in p.Words) if (n.Contains(w)) return true;
            return false;
        }

        public static string CleanKey(string s) { return Regex.Replace(s ?? "", @"\s", "").ToUpperInvariant(); }
        public static bool GoodKey(string s) { return Regex.IsMatch(s ?? "", @"^[A-Z0-9-]{8,160}$"); }

        // Dozwolone są tylko adresy prywatnego magazynu instalatorów CCTVG.
        public static bool GoodDownloadUrl(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return false;
#if TEST
            if (u.IsLoopback) return true;
#endif
            return u.Scheme == "https" && u.IsDefaultPort && string.IsNullOrEmpty(u.UserInfo) &&
                (Regex.IsMatch(u.Host, @"^[a-z0-9]+\.(eu\.)?r2\.cloudflarestorage\.com$", RegexOptions.IgnoreCase) ||
                 Regex.IsMatch(u.Host, @"^[a-z0-9-]+\.private\.blob\.vercel-storage\.com$", RegexOptions.IgnoreCase));
        }

        // Programy zespołu: publiczne repozytorium z zaszyfrowanymi plikami. Klucz jest w zespol.json, czyli ma go tylko ten, kto dostał instalator Sokoła. Nigdzie go nie wysyłamy.
        public static bool GoodTeamApi(string api) { return Regex.IsMatch(api ?? "", @"^https://raw\.githubusercontent\.com/[A-Za-z0-9-]+/[A-Za-z0-9_-][A-Za-z0-9._-]*/main$"); }
        public static bool GoodTeamFile(string f) { return Regex.IsMatch(f ?? "", "^[0-9a-f]{16,64}\\.bin$"); }

        public static bool IsExe(string path)
        {
            using (FileStream f = File.OpenRead(path))
            {
                if (f.Length < 1024 || f.ReadByte() != 'M' || f.ReadByte() != 'Z') return false;
                byte[] b = new byte[4];
                f.Position = 60; if (f.Read(b, 0, 4) != 4) return false;
                int off = BitConverter.ToInt32(b, 0);
                if (off < 64 || off > f.Length - 4) return false;
                f.Position = off; f.Read(b, 0, 4);
                return b[0] == 'P' && b[1] == 'E' && b[2] == 0 && b[3] == 0;
            }
        }

        // Instalatory Inno Setup można aktualizować bez klikania „Dalej”.
        public static bool IsInno(string path)
        {
            byte[] want = Encoding.ASCII.GetBytes("Inno Setup");
            using (FileStream f = File.OpenRead(path))
            {
                byte[] b = new byte[Math.Min(f.Length, 3000000)];
                int n = 0, r; while (n < b.Length && (r = f.Read(b, n, b.Length - n)) > 0) n += r;
                for (int i = 0; i + want.Length <= n; i++)
                {
                    if (b[i] != want[0]) continue;
                    int j = 1; while (j < want.Length && b[i + j] == want[j]) j++;
                    if (j == want.Length) return true;
                }
            }
            return false;
        }

        public static string Sha256(string path)
        {
            using (SHA256 h = SHA256.Create()) using (FileStream f = File.OpenRead(path))
                return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
        }
    }

    // Plik zespołu: IV (16) + AES-256-CBC + HMAC-SHA256 (32) z całości. Klucz: 32 bajty szyfrowania i 32 podpisu. Pisze go narzedzia/wydaj.py.
    public static class Szyfr
    {
        public static bool Otworz(Stream we, Stream wy, byte[] klucz)
        {
            if (klucz == null || klucz.Length != 64 || !we.CanSeek) return false;
            long tresc = we.Length - 48; if (tresc < 16 || tresc % 16 != 0) return false;
            byte[] ke = new byte[32], km = new byte[32], b = new byte[131072], iv = new byte[16]; Array.Copy(klucz, 0, ke, 0, 32); Array.Copy(klucz, 32, km, 0, 32); int n;
            using (HMACSHA256 h = new HMACSHA256(km))
            {
                long zost = we.Length - 32; we.Position = 0;
                while (zost > 0 && (n = we.Read(b, 0, (int)Math.Min(zost, b.Length))) > 0) { h.TransformBlock(b, 0, n, null, 0); zost -= n; }
                if (zost != 0) return false;
                h.TransformFinalBlock(b, 0, 0); byte[] ma = new byte[32]; int g = 0; while (g < 32 && (n = we.Read(ma, g, 32 - g)) > 0) g += n;
                int rozne = g ^ 32; for (int i = 0; i < 32; i++) rozne |= ma[i] ^ h.Hash[i]; if (rozne != 0) return false; // najpierw podpis, potem odszyfrowanie
            }
            we.Position = 0; int m = 0; while (m < 16 && (n = we.Read(iv, m, 16 - m)) > 0) m += n;
            if (m != 16) return false;
            using (AesCryptoServiceProvider a = new AesCryptoServiceProvider { KeySize = 256, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7 }) using (ICryptoTransform d = a.CreateDecryptor(ke, iv))
            {
                byte[] o = new byte[b.Length + 16]; long zost = tresc; m = 0;
                while (zost > 0)
                {
                    int chce = (int)Math.Min(zost, b.Length); m = 0; while (m < chce && (n = we.Read(b, m, chce - m)) > 0) m += n; if (m < chce) return false; zost -= m;
                    if (zost > 0) { n = d.TransformBlock(b, 0, m, o, 0); wy.Write(o, 0, n); } else { byte[] f = d.TransformFinalBlock(b, 0, m); wy.Write(f, 0, f.Length); }
                }
            }
            return true;
        }
    }

    public static class Net
    {
#if TEST
        public static string Site = Environment.GetEnvironmentVariable("CCTVG_TEST_SITE") ?? "https://konradszewcctvg.org";
#else
        public const string Site = "https://konradszewcctvg.org";
#endif
        static readonly JavaScriptSerializer J = new JavaScriptSerializer();
        public static void Init() { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; ServicePointManager.DefaultConnectionLimit = 12; }

        static HttpWebRequest Req(string url, int ms)
        {
            HttpWebRequest r = (HttpWebRequest)WebRequest.Create(url);
            r.AllowAutoRedirect = false;
            r.UserAgent = "CCTVG-Programy/" + App.Version; r.Timeout = ms; r.ReadWriteTimeout = 30000;
            r.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            return r;
        }
        static string Body(WebResponse r) { using (StreamReader s = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) return s.ReadToEnd(); }
        static Dictionary<string, object> Obj(string json) { return J.DeserializeObject(json) as Dictionary<string, object> ?? new Dictionary<string, object>(); }
        static string Str(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : ""; }

        public static Server ParseServer(string json)
        {
            Dictionary<string, object> d = Obj(json);
            Server s = new Server { Ready = Str(d, "ready") == "True", Version = Ver.Nice(Str(d, "version")) };
            double.TryParse(Str(d, "size_mb"), NumberStyles.Float, CultureInfo.InvariantCulture, out s.SizeMb);
            DateTime.TryParse(Str(d, "uploaded_at"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out s.Uploaded);
            if (Str(d, "file") == "apk") s.Ready = false;
            return s;
        }
        // Odszyfrowany lista.bin: [{program, wersja, plik, bajty, sha256, data}]. Bierzemy najnowszą wersję danego programu.
        public static Server ParseTeam(string api, string slug, string json)
        {
            Server best = new Server { Error = "Nie ma jeszcze wydanej wersji" };
            foreach (object o in J.DeserializeObject(json) as object[] ?? new object[0])
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null || Str(d, "program") != slug || !Regex.IsMatch(Str(d, "wersja"), @"^\d+(\.\d+){1,3}$") || !Logic.GoodTeamFile(Str(d, "plik")) || !Regex.IsMatch(Str(d, "sha256"), "^[0-9a-f]{64}$")) continue;
                if (best.Ready && Ver.Compare(best.Version, Str(d, "wersja")) != -1) continue;
                best = new Server { Ready = true, Version = Str(d, "wersja"), Url = api + "/" + Str(d, "plik"), Sha = Str(d, "sha256") };
                long.TryParse(Str(d, "bajty"), NumberStyles.Integer, CultureInfo.InvariantCulture, out best.Bytes); best.SizeMb = best.Bytes / 1048576.0;
                DateTime.TryParse(Str(d, "data"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out best.Uploaded);
            }
            return best;
        }
        static Server CheckTeam(Prog p)
        {
            try
            {
                HttpWebRequest q = Req(p.Api + "/lista.bin", 20000); q.AllowAutoRedirect = false; MemoryStream m = new MemoryStream();
                using (WebResponse r = q.GetResponse()) using (Stream s = r.GetResponseStream()) { byte[] b = new byte[8192]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > 1000000) throw new IOException(); } }
                MemoryStream o = new MemoryStream(); m.Position = 0;
                if (!Szyfr.Otworz(m, o, p.Klucz)) return new Server { Error = "Lista wersji jest nieczytelna. Zainstaluj Sokoła z nowego instalatora." };
                return ParseTeam(p.Api, p.Slug, Encoding.UTF8.GetString(o.ToArray()));
            }
            catch (WebException e) { HttpWebResponse x = e.Response as HttpWebResponse; if (x == null) return new Server { Error = "Brak połączenia" }; int c = (int)x.StatusCode; x.Close(); return new Server { Error = "Serwer aktualizacji nie odpowiada (" + c + ")" }; }
            catch (Exception) { return new Server { Error = "Brak połączenia" }; }
        }
        public static Server Check(string slug)
        {
            Prog p = Catalog.Find(slug); if (p != null && p.Team) return CheckTeam(p);
            try { using (WebResponse r = Req(Site + "/api/download" + "?product=" + slug, 20000).GetResponse()) return ParseServer(Body(r)); }
            catch (Exception) { return new Server { Ready = false, Error = "Brak połączenia" }; }
        }

        // Klucz -> podpisany link ważny 15 minut. Rzuca wyjątek z komunikatem dla użytkownika.
        public static string Link(string slug, string key)
        {
            HttpWebRequest r = Req(Site + "/api/download", 30000);
            r.Method = "POST"; r.ContentType = "application/json";
            byte[] b = Encoding.UTF8.GetBytes(J.Serialize(new Dictionary<string, string> { { "product", slug }, { "key", key } }));
            string body; int code;
            try
            {
                using (Stream s = r.GetRequestStream()) s.Write(b, 0, b.Length);
                using (HttpWebResponse x = (HttpWebResponse)r.GetResponse()) { code = (int)x.StatusCode; body = Body(x); }
            }
            catch (WebException e)
            {
                HttpWebResponse x = e.Response as HttpWebResponse;
                if (x == null) throw new AppError("Brak połączenia z internetem albo ze sklepem. Spróbuj ponownie.", false);
                code = (int)x.StatusCode; body = Body(x);
            }
            Dictionary<string, object> d;
            try { d = Obj(body); } catch (Exception) { d = new Dictionary<string, object>(); }
            if (code == 200 && Str(d, "ok") == "True")
            {
                string url = Str(d, "url");
                if (!Logic.GoodDownloadUrl(url)) throw new AppError("Sklep podał nieznany adres pliku. Nic nie pobrano.", false);
                return url;
            }
            string m = Str(d, "error");
            throw new AppError(m.Length > 0 ? m : "Sklep chwilowo nie odpowiada (" + code + ").", code == 400 || code == 403);
        }

        public static void DownloadTeam(Prog p, Server s, string path, Func<long, long, bool> progress)
        {
            string enc = path + ".bin";
            try
            {
                Fetch(Req(s.Url, 60000), enc, delegate(long g, long total) { return progress(Math.Min(g, s.Bytes), s.Bytes); }); bool ok;
                using (FileStream i = File.OpenRead(enc)) using (FileStream o = File.Create(path)) ok = Szyfr.Otworz(i, o, p.Klucz);
                if (!ok || new FileInfo(path).Length != s.Bytes || Logic.Sha256(path) != s.Sha) { File.Delete(path); throw new AppError("Pobrany plik jest uszkodzony. Nic nie zainstalowano.", false); }
            }
            finally { if (File.Exists(enc)) File.Delete(enc); }
        }
        public static void Download(string url, string path, Func<long, long, bool> progress) { Fetch(Req(url, 60000), path, progress); }
        static void Fetch(HttpWebRequest r, string path, Func<long, long, bool> progress)
        {
            string part = path + ".part";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            r.AllowAutoRedirect = false;
            try
            {
                using (HttpWebResponse x = (HttpWebResponse)r.GetResponse())
                {
                    if (x.StatusCode != HttpStatusCode.OK) throw new AppError("Nie udało się pobrać pliku (" + (int)x.StatusCode + ").", false);
                    long total = x.ContentLength, got = 0;
                    using (Stream s = x.GetResponseStream()) using (FileStream f = File.Create(part))
                    {
                        byte[] b = new byte[131072]; int n;
                        while ((n = s.Read(b, 0, b.Length)) > 0)
                        {
                            f.Write(b, 0, n); got += n;
                            if (!progress(got, total)) throw new OperationCanceledException();
                        }
                    }
                    if (total > 0 && got != total) throw new AppError("Pobieranie zostało przerwane. Spróbuj ponownie.", false);
                }
                if (File.Exists(path)) File.Delete(path);
                File.Move(part, path);
            }
            catch (WebException) { throw new AppError("Pobieranie zostało przerwane. Sprawdź internet i spróbuj ponownie.", false); }
            catch (IOException e) { throw new AppError("Nie udało się zapisać pliku: " + e.Message, false); }
            finally { try { if (File.Exists(part)) File.Delete(part); } catch (IOException) { } }
        }

        // Nowa wersja samego „CCTVG Programy”: /programy/wersja.json {wersja, plik, sha256}
        // U zespołu nie: wersja ze sklepu nie zna programów zespołu i by je ukryła. Nowszą kopię przynoszą instalatory Sokoła.
        public static string[] SelfUpdate()
        {
            foreach (Prog p in Catalog.All) if (p.Team) return null;
            try
            {
                using (WebResponse r = Req(Site + "/programy/wersja.json", 15000).GetResponse())
                {
                    Dictionary<string, object> d = Obj(Body(r));
                    string v = Str(d, "wersja"), f = Str(d, "plik"), h = Str(d, "sha256").ToLowerInvariant();
                    if (Ver.Compare(App.Version, v) != -1 || !Regex.IsMatch(f, @"^[A-Za-z0-9_.-]+\.exe$") || !Regex.IsMatch(h, "^[a-f0-9]{64}$")) return null;
                    return new[] { v, Site + "/programy/" + f, h };
                }
            }
            catch (Exception) { return null; }
        }
    }

    public class AppError : Exception { public readonly bool BadKey; public AppError(string m, bool badKey) : base(m) { BadKey = badKey; } }

    public static class Reg
    {
        const string Path = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
        public static List<Local> Installed()
        {
            List<Local> r = new List<Local>();
            Read(r, RegistryHive.CurrentUser, RegistryView.Default, "HKCU");
            Read(r, RegistryHive.LocalMachine, RegistryView.Registry64, "HKLM64");
            Read(r, RegistryHive.LocalMachine, RegistryView.Registry32, "HKLM32");
            return r;
        }
        static void Read(List<Local> list, RegistryHive hive, RegistryView view, string tag)
        {
            try
            {
                using (RegistryKey b = RegistryKey.OpenBaseKey(hive, view)) using (RegistryKey u = b.OpenSubKey(Path))
                {
                    if (u == null) return;
                    foreach (string n in u.GetSubKeyNames())
                        using (RegistryKey k = u.OpenSubKey(n))
                        {
                            if (k == null) continue;
                            string name = k.GetValue("DisplayName") as string;
                            if (string.IsNullOrEmpty(name)) continue;
                            Local l = new Local { Key = tag + "\\" + n, Name = name, Version = Convert.ToString(k.GetValue("DisplayVersion")) };
                            DateTime d; if (DateTime.TryParseExact(k.GetValue("InstallDate") as string, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) l.Date = d;
                            l.Exe = FindExe(k.GetValue("DisplayIcon") as string, k.GetValue("InstallLocation") as string);
                            list.Add(l);
                        }
                }
            }
            catch (System.Security.SecurityException) { }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }
        static bool Runnable(string f) { string n = System.IO.Path.GetFileName(f).ToLowerInvariant(); return n.EndsWith(".exe") && !n.StartsWith("unins") && !n.StartsWith("uninst"); }
        public static string FindExe(string icon, string dir)
        {
            try
            {
                string f = Regex.Replace(icon ?? "", @",-?\d+$", "").Trim().Trim('"');
                if (f.Length > 0 && Runnable(f) && File.Exists(f)) return f;
                dir = (dir ?? "").Trim().Trim('"');
                if (dir.Length == 0 && f.Length > 0) dir = System.IO.Path.GetDirectoryName(f);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    foreach (string e in Directory.GetFiles(dir, "*.exe")) if (Runnable(e)) return e;
            }
            catch (ArgumentException) { }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }
        public static Local For(Prog p, Entry e, List<Local> all)
        {
            if (e != null && !string.IsNullOrEmpty(e.rejestr)) foreach (Local l in all) if (l.Key == e.rejestr) return l;
            foreach (Local l in all) if (Logic.Matches(p, l.Name)) return l;
            return null;
        }
    }

    public static class Store
    {
        static readonly JavaScriptSerializer J = new JavaScriptSerializer();
        static readonly byte[] Salt = Encoding.UTF8.GetBytes("CCTVG-Programy-1");
        public static string Dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CCTVG", "Programy");
        static string FilePath { get { return System.IO.Path.Combine(Dir, "stan.json"); } }
        public static string Downloads { get { return System.IO.Path.Combine(Dir, "Pobrane"); } }
        public static Dictionary<string, Entry> Load()
        {
            try { return J.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(FilePath, Encoding.UTF8)) ?? new Dictionary<string, Entry>(); }
            catch (Exception) { return new Dictionary<string, Entry>(); }
        }
        public static void Save(Dictionary<string, Entry> d)
        {
            Directory.CreateDirectory(Dir);
            string t = FilePath + ".tmp";
            File.WriteAllText(t, J.Serialize(d), Encoding.UTF8);
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(t, FilePath);
        }
        // Klucz jest szyfrowany kontem Windows użytkownika (DPAPI).
        public static string Protect(string s) { return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(s), Salt, DataProtectionScope.CurrentUser)); }
        public static string Unprotect(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s), Salt, DataProtectionScope.CurrentUser)); }
            catch (Exception) { return ""; }
        }
    }
}
