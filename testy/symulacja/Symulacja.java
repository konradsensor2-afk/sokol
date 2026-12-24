import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.*;
import java.util.concurrent.atomic.*;
import pl.cctvg.sokol.core.Engine;
import pl.cctvg.sokol.core.Json;

/** Prawdziwy rdzeń telefonu (Engine) kontra prawdziwy serwer sztabu, w trudnych warunkach. */
public class Symulacja {
    static final double LAT = 50.57, LON = 22.05;
    static String dll, nazwa; static Path kat; static int http, tls; static Process serwer; static int blad = 0, ok = 0;
    static long start = java.lang.System.currentTimeMillis();
    static Random los = new Random(7);

    static void log(String s) { java.lang.System.out.printf("  [%5.1fs] %s%n", (java.lang.System.currentTimeMillis() - start) / 1000.0, s); }
    static void sprawdz(boolean w, String co) { if (w) { ok++; log("OK    " + co); } else { blad++; log("BŁĄD  " + co); } }
    static void czekaj(int sek, Callable<Boolean> w) throws Exception { long k = java.lang.System.currentTimeMillis() + sek * 1000L; while (!w.call() && java.lang.System.currentTimeMillis() < k) Thread.sleep(100); }

    // ---------- sztab ----------
    static Process odpal(Path dane, int h, int t, String... dod) throws Exception {
        List<String> c = new ArrayList<>(List.of("dotnet", dll, "--data", dane.toString(), "--http", "" + h, "--tls", "" + t, "--host", "127.0.0.1", "--web", kat + "/brak"));
        c.addAll(List.of(dod)); Process p = new ProcessBuilder(c).redirectErrorStream(true).redirectOutput(ProcessBuilder.Redirect.appendTo(dane.resolveSibling(dane.getFileName() + ".log").toFile())).start();
        for (int i = 0; i < 300; i++) { if (!p.isAlive()) break; try { new Socket("127.0.0.1", t).close(); new Socket("127.0.0.1", h).close(); return p; } catch (IOException e) { Thread.sleep(100); } }
        throw new IllegalStateException("serwer nie wstał, zobacz " + dane + ".log");
    }
    static String admin(String m, String path, Object body) throws Exception { return admin(kat.resolve("dane"), http, m, path, body); }
    static String admin(Path dane, int port, String m, String path, Object body) throws Exception {
        HttpURLConnection c = (HttpURLConnection) new URL("http://127.0.0.1:" + port + "/api/admin" + path).openConnection(Proxy.NO_PROXY);
        c.setRequestMethod(m); c.setRequestProperty("X-Sokol-Admin", Files.readString(dane.resolve("klucz-dowodcy.txt")).trim()); c.setReadTimeout(30000);
        if (body != null) { c.setDoOutput(true); c.setRequestProperty("Content-Type", "application/json"); c.getOutputStream().write(Json.write(body).getBytes(StandardCharsets.UTF_8)); }
        InputStream in = c.getResponseCode() < 400 ? c.getInputStream() : c.getErrorStream();
        String r = in == null ? "" : new String(in.readAllBytes(), StandardCharsets.UTF_8);
        if (c.getResponseCode() >= 400) throw new IOException(c.getResponseCode() + " " + r);
        return r;
    }
    static Map<String, Object> stan() throws Exception { return Json.obj(Json.parse(admin("GET", "/state?since=0", null))); }
    static List<Object> lista(String k) throws Exception { return Json.arr(stan().get(k)); }
    static void akcja(String kod) throws Exception { admin("POST", "/op", Json.map("code", kod, "goal", "Poszukiwanie osoby (test)", "lat", LAT, "lon", LON)); admin("POST", "/op/status", Json.map("status", "aktywna")); }

    // ---------- telefon ----------
    static class Telefon {
        final String imie; Path dir; Siec siec; volatile Engine e; volatile boolean zyje = true; String pid; long zegar; int punkty, meldunki; double la, lo; double acc = 6; volatile boolean stoi; final List<Future<?>> f = new ArrayList<>();
        ScheduledExecutorService ex;
        Telefon(String imie, long zegar) throws Exception { this.imie = imie; this.zegar = zegar; dir = kat.resolve("tel-" + imie); siec = new Siec(tls, imie.hashCode()); la = LAT + los.nextDouble() * .004; lo = LON + los.nextDouble() * .004; ozyw(); }
        void ozyw() {
            pl.cctvg.sokol.core.System.PRZESUNIECIE.set(zegar);
            e = new Engine(dir.toFile(), b -> Base64.getEncoder().encodeToString(b));
            ex = Executors.newScheduledThreadPool(2, r -> { Thread t = new Thread(r); t.setDaemon(true); return t; });
            Engine en = e; // jak w Core.java: co 3 s wymiana, a SOS osobno co sekundę
            ex.scheduleWithFixedDelay(() -> { try { en.sync(); en.takeEvents(); } catch (Throwable t) { t.printStackTrace(); } }, 50, 700, TimeUnit.MILLISECONDS);
            ex.scheduleWithFixedDelay(() -> { try { Engine.class.getMethod("sosNow").invoke(en); } catch (NoSuchMethodException t) { } catch (Throwable t) { t.printStackTrace(); } }, 50, 400, TimeUnit.MILLISECONDS);
            pl.cctvg.sokol.core.System.PRZESUNIECIE.remove();
        }
        <T> T jako(Callable<T> c) { pl.cctvg.sokol.core.System.PRZESUNIECIE.set(zegar); try { return c.call(); } catch (Exception x) { throw new RuntimeException(x); } finally { pl.cctvg.sokol.core.System.PRZESUNIECIE.remove(); } }
        void padnij() { ex.shutdownNow(); try { ex.awaitTermination(25, TimeUnit.SECONDS); } catch (InterruptedException x) { } }
        void dolacz(String formacja, String rola) throws Exception {
            Map<String, Object> z = Json.obj(Json.parse(admin("POST", "/invite", Json.map("label", imie, "role", rola, "formation", formacja, "maxUses", 1))));
            String link = Json.str(z.get("appLink")).replace("%3A" + tls, "%3A" + siec.port);
            String b = null; for (int i = 0; i < 60; i++) { b = jako(() -> e.openLink(link)); if (b == null) break; Thread.sleep(100); }
            if (b != null) throw new IllegalStateException(imie + ": " + b);
            for (int i = 0; i < 60; i++) { b = jako(() -> e.join(imie, "Testowy", formacja, "poszukiwacz")); if (b == null) break; Thread.sleep(100); }
            if (b != null) throw new IllegalStateException(imie + ": " + b);
            for (Object o : lista("participants")) if (imie.equals(Json.obj(o).get("first"))) pid = Json.str(Json.obj(o).get("id"));
            admin("POST", "/participant/" + pid, Json.map("action", "approve"));
            czekaj(30, () -> "aktywny".equals(e.status())); e.setSharing(true);
        }
        void krok() { jako(() -> { la += (los.nextDouble() - .3) * 2e-5; lo += (los.nextDouble() - .3) * 3e-5; if (e.sharing()) { e.addPoint(pl.cctvg.sokol.core.System.currentTimeMillis(), la, lo, acc * (.7 + los.nextDouble() * .6), 1.2, 90.0); punkty++; } return 0; }); }
        void melduj(String typ, String tresc, int bajtyZdjecia) { byte[] z = null; if (bajtyZdjecia > 0) { z = new byte[bajtyZdjecia]; new Random(meldunki).nextBytes(z); z[0] = (byte) 255; z[1] = (byte) 216; } byte[] zz = z; String b = jako(() -> e.report(typ, typ, tresc, zz)); if (b != null) throw new IllegalStateException(b); meldunki++; }
        Map<String, Object> widok() { return Json.obj(Json.parse(e.view())); }
        int zaległe() { Map<String, Object> w = widok(); return (int) (Json.num(w.get("queuedPoints")) + Json.num(w.get("queuedItems"))); }
        String stanSos() { for (Object o : Json.arr(widok().get("sent"))) if ("sos".equals(Json.obj(o).get("kind"))) return Json.str(Json.obj(o).get("state")); return "?"; }
    }
    static List<Telefon> zespol(String... f) throws Exception { // "Policja1:policja"
        List<Telefon> t = Collections.synchronizedList(new ArrayList<>()); ExecutorService ex = Executors.newFixedThreadPool(8); List<Future<?>> w = new ArrayList<>();
        for (String s : f) { String[] a = s.split(":"); w.add(ex.submit(() -> { Telefon x = new Telefon(a[0], a.length > 2 ? Long.parseLong(a[2]) * 60000 : 0); x.dolacz(a[1], "uczestnik"); t.add(x); return 0; })); }
        for (Future<?> x : w) x.get(); ex.shutdown(); t.sort(Comparator.comparing(x -> x.imie)); return t;
    }
    static void chodz(List<Telefon> t, int sek) throws Exception { for (int i = 0; i < sek * 4; i++) { for (Telefon x : t) if (!x.stoi) x.krok(); Thread.sleep(250); } }
    static void zgodne(List<Telefon> t, int sek) throws Exception {
        czekaj(sek, () -> t.stream().allMatch(x -> x.zaległe() == 0));
        Map<String, Object> s = stan(); int brakP = 0, podw = 0, brakM = 0;
        for (Telefon x : t) {
            Set<Long> seq = new HashSet<>(); int n = 0;
            for (Object o : Json.arr(s.get("positions"))) if (x.pid.equals(Json.obj(o).get("pid"))) { n++; seq.add((long) Json.num(Json.obj(o).get("seq"))); }
            podw += n - seq.size(); brakP += x.punkty - seq.size();
            int m = 0; for (Object o : Json.arr(s.get("reports"))) if (x.pid.equals(Json.obj(o).get("pid"))) m++; brakM += Math.abs(x.meldunki - m);
        }
        int razem = t.stream().mapToInt(x -> x.punkty).sum(), mel = t.stream().mapToInt(x -> x.meldunki).sum();
        sprawdz(brakP == 0 && podw == 0, "pozycje: " + razem + " z telefonów, brakuje " + brakP + ", podwójnych " + podw);
        sprawdz(brakM == 0, "zgłoszenia: " + mel + ", niezgodnych " + brakM);
    }
    static long sosDotarl(Telefon t, int sek) throws Exception { long a = java.lang.System.currentTimeMillis(); czekaj(sek, () -> lista("sos").stream().anyMatch(o -> t.pid.equals(Json.obj(o).get("pid")))); return lista("sos").stream().anyMatch(o -> t.pid.equals(Json.obj(o).get("pid"))) ? java.lang.System.currentTimeMillis() - a : -1; }

    // ---------- scenariusze ----------
    static void pogodnie() throws Exception {
        akcja("LAS – pogodnie"); List<Telefon> t = zespol("Policja1:policja", "Policja2:policja", "Straz1:psp", "Pies1:k9", "Medyk1:medyk", "Sokol1:sokol");
        String r = Json.str(Json.obj(Json.parse(admin("POST", "/rozkaz", Json.map("text", "Przeszukać brzeg", "to", "f:policja", "prio", true, "ring", List.of(Json.map("lat", LAT, "lon", LON), Json.map("lat", LAT + .001, "lon", LON), Json.map("lat", LAT, "lon", LON + .001)))))).get("id"));
        chodz(t, 5); Telefon p = t.stream().filter(x -> x.imie.equals("Policja1")).findFirst().get(), m = t.stream().filter(x -> x.imie.equals("Medyk1")).findFirst().get(), p2 = t.stream().filter(x -> x.imie.equals("Policja2")).findFirst().get();
        sprawdz(Json.arr(p.widok().get("orders")).size() == 1 && Json.arr(m.widok().get("orders")).isEmpty(), "rozkaz dla policji widzi policja, a medyk nie");
        p.jako(() -> p.e.answer(r, "przyjety", "")); p2.jako(() -> p2.e.answer(r, "odmowa", "brak łodzi")); chodz(t, 3); p.jako(() -> p.e.answer(r, "wykonany", "")); chodz(t, 3);
        sprawdz(lista("answers").size() == 2 && Json.write(lista("answers")).contains("wykonany") && Json.write(lista("answers")).contains("brak łodzi"), "sztab widzi obie odpowiedzi na rozkaz");
        admin("POST", "/rozkaz/" + r + "/odwolaj", Json.map()); chodz(t, 2); sprawdz(Json.write(p.widok().get("orders")).contains("\"cancelled\":true"), "odwołanie rozkazu dotarło do telefonu");
        admin("POST", "/sluzby", Json.map("sluzba", "PSP", "czynnosc", "przekazano sektor B", "osoba", "dyżurny")); admin("POST", "/warunki", Json.map("temp", 14.5, "wiatr", 8, "opady", "bez opadów", "widocznosc", 10000));
        t.get(0).melduj("osoba", "Znaleziona przytomna", 60000); m.jako(() -> m.e.message("Jadę do poszkodowanego", "dowodca")); zgodne(t, 15);
        sprawdz(lista("messages").size() == 1, "wiadomość do dowódcy dotarła raz");
    }
    static void burza() throws Exception {
        akcja("GÓRY – burza"); List<Telefon> t = zespol("Gopr1:gpr", "Gopr2:gpr", "Straz1:psp", "Medyk1:medyk");
        for (Telefon x : t) { x.siec.opoznienie = 60; x.siec.rozrzut = 250; x.siec.odmowa = .3; x.siec.zerwanie = .02; x.siec.zgubOdpowiedz = .25; x.acc = 28; }
        chodz(t, 6); for (Telefon x : t) { x.melduj("slad", "ślad buta", 30000); x.melduj("zagrozenie", "powalone drzewo", 0); x.jako(() -> x.e.message("Jesteśmy przy szlaku", "all")); }
        chodz(t, 6); t.get(1).jako(() -> t.get(1).e.sos()); long ms = sosDotarl(t.get(1), 30); sprawdz(ms >= 0, "SOS w burzy dotarł po " + ms + " ms"); chodz(t, 4);
        zgodne(t, 60); long n = lista("messages").size(); sprawdz(n == 4, "wiadomości bez zgubionych i podwójnych: " + n + " z 4");
        sprawdz(lista("sos").size() == 1, "SOS zapisany dokładnie raz mimo gubionych odpowiedzi");
    }
    static void sniezyca() throws Exception {
        akcja("ŚNIEŻYCA – łącze 6 KB/s"); List<Telefon> t = zespol("Straz1:psp"); Telefon x = t.get(0); x.siec.bajtowNaSek = 6000; x.siec.opoznienie = 100; x.siec.rozrzut = 100;
        x.melduj("rzecz", "czapka w śniegu", 60000); Thread.sleep(4000); // zdjęcie właśnie się wysyła
        x.jako(() -> x.e.sos()); log("SOS wciśnięty w trakcie wysyłania zdjęcia"); long ms = sosDotarl(x, 40);
        sprawdz(ms >= 0, ms >= 0 ? "SOS dotarł po " + ms + " ms" : "SOS PRZEPADŁ (stan w telefonie: " + x.stanSos() + ", w kolejce: " + x.zaległe() + ")");
        sprawdz(ms >= 0 && ms < 9000, "SOS nie czekał na zdjęcie (limit 9 s)"); x.siec.bajtowNaSek = 0; zgodne(t, 40);
        String id = null; for (Object o : lista("sos")) id = Json.str(Json.obj(o).get("id"));
        if (id != null) { admin("POST", "/sos/" + id + "/ack", Json.map()); czekaj(10, () -> x.stanSos().startsWith("potwierdzone")); sprawdz(x.stanSos().startsWith("potwierdzone"), "ratownik widzi potwierdzenie SOS"); }
    }
    static void zaklocenia() throws Exception {
        akcja("MGŁA – zakłócanie GPS"); List<Telefon> t = zespol("Wojsko1:wojsko", "Policja1:policja"); Telefon x = t.get(0); chodz(t, 5);
        for (int i = 0; i < 12; i++) { int k = i; x.jako(() -> { x.e.addPoint(pl.cctvg.sokol.core.System.currentTimeMillis(), 54.7 + k * .01, 20.5, 8, 0, null); x.punkty++; return 0; }); x.krok(); Thread.sleep(150); }
        chodz(t, 4); x.stoi = true; x.jako(() -> x.e.sos()); sprawdz(sosDotarl(x, 10) >= 0, "SOS dotarł"); zgodne(t, 15);
        for (Object o : lista("sos")) sprawdz(Math.abs(Json.num(Json.obj(o).get("lat")) - LAT) < .1, "SOS ma właściwe miejsce mimo zakłóceń");
        String h = admin("GET", "/raport", null); sprawdz(h.contains("12 skoków GPS"), "raport oznacza 12 skoków GPS jako zakłócenia"); sprawdz(!h.matches("(?s).*>\\d{2,4},\\d km<.*"), "skoki nie zawyżyły przebytej drogi");
    }
    static void powodz() throws Exception {
        akcja("POWÓDŹ – brak zasięgu i awaria sztabu"); List<Telefon> t = zespol("Straz1:psp", "Straz2:psp", "Wojsko1:wojsko", "Policja1:policja"); chodz(t, 4);
        for (Telefon x : t) x.siec.brakZasiegu(true); log("brak zasięgu wszędzie"); for (Telefon x : t) x.melduj("osoba", "Osoba na dachu", 20000); t.get(2).jako(() -> t.get(2).e.sos()); chodz(t, 8);
        serwer.destroyForcibly().waitFor(); log("komputer sztabu stracił zasilanie (kill -9)"); t.get(1).padnij(); t.get(1).ozyw(); t.get(1).e.setSharing(true); log("telefon Straz2 zrestartowany bez zasięgu");
        // urwany w połowie wiersz dziennika, jak po zaniku prądu
        Files.write(kat.resolve("dane/dziennik.jsonl"), "{\"k\":\"pos\",\"d\":{\"pid\":\"urw".getBytes(), StandardOpenOption.APPEND);
        chodz(t, 4); serwer = odpal(kat.resolve("dane"), http, tls); log("sztab wrócił"); for (Telefon x : t) x.siec.brakZasiegu(false); chodz(t, 5);
        sprawdz(sosDotarl(t.get(2), 20) >= 0, "SOS z czasu bez zasięgu dotarł"); zgodne(t, 40);
        Map<String, Object> sos = Json.obj(lista("sos").get(0)); sprawdz(Json.num(sos.get("recv")) - Json.num(sos.get("t")) > 8000, "SOS ma godzinę wciśnięcia, nie godzinę dotarcia");
        admin("POST", "/message", Json.map("text", "Wracamy", "to", "all")); czekaj(8, () -> t.stream().allMatch(x -> Json.arr(x.widok().get("messages")).size() == 1)); sprawdz(t.stream().allMatch(x -> Json.arr(x.widok().get("messages")).size() == 1), "po awarii wiadomości znów docierają do wszystkich");
    }
    static void zegar() throws Exception {
        akcja("MRÓZ – złe zegary"); List<Telefon> t = zespol("Spieszy:gpr:25", "Spozniony:gpr:-40", "Dobry:sokol"); chodz(t, 8); for (Telefon x : t) x.melduj("slad", "odcisk", 0); t.get(1).stoi = false; for (Telefon x : t) if (x.zegar != 0) x.jako(() -> x.e.sos()); zgodne(t, 20);
        long teraz = java.lang.System.currentTimeMillis(); boolean dobre = true; Map<String, Object> s = stan();
        for (String k : List.of("positions", "reports", "sos")) for (Object o : Json.arr(s.get(k))) if (Math.abs(teraz - Json.num(Json.obj(o).get("t"))) > 90000) dobre = false;
        sprawdz(dobre, "wszystkie godziny poprawione na czas sztabu"); sprawdz(Json.arr(s.get("sos")).size() == 2, "SOS z obu telefonów ze złym zegarem"); sprawdz(admin("GET", "/raport", null).contains("Poprawiono godziny"), "raport informuje o poprawionych godzinach");
    }
    static void koniec() throws Exception {
        akcja("NOC – koniec akcji, a dwa telefony w dolinie"); List<Telefon> t = zespol("Pies1:k9", "Medyk1:medyk", "Sokol1:sokol"); chodz(t, 4); Telefon a = t.get(0), b = t.get(1), c = t.get(2);
        a.siec.brakZasiegu(true); b.siec.brakZasiegu(true); a.melduj("rzecz", "plecak", 25000); chodz(t, 5); c.stoi = true; czekaj(10, () -> c.zaległe() == 0);
        a.stoi = b.stoi = true; admin("POST", "/op/status", Json.map("status", "zakończona")); Thread.sleep(2500); b.jako(() -> b.e.sos()); // po zakończeniu, bez zasięgu
        try { admin("POST", "/archive", Json.map()); sprawdz(false, "archiwizacja powinna ostrzec o telefonach bez łączności"); } catch (IOException e) { sprawdz(e.getMessage().contains("Nie wszystkie telefony"), "archiwizacja ostrzega: " + e.getMessage()); }
        a.siec.brakZasiegu(false); b.siec.brakZasiegu(false); czekaj(30, () -> Json.str(a.widok().get("closed")).length() > 0 && Json.str(b.widok().get("closed")).length() > 0);
        Map<String, Object> s = stan(); int brak = 0; for (Telefon x : t) { long n = Json.arr(s.get("positions")).stream().filter(o -> x.pid.equals(Json.obj(o).get("pid"))).count(); brak += x.punkty - n; }
        sprawdz(brak == 0, "ślad z doliny dosłany po zakończeniu, brakuje " + brak); sprawdz(Json.arr(s.get("reports")).size() == 1, "zdjęcie z doliny dosłane"); sprawdz(Json.arr(s.get("sos")).size() == 1, "SOS wciśnięty po zakończeniu akcji dotarł do sztabu");
        sprawdz(Json.str(a.widok().get("closed")).contains("zaległe dane dotarły"), "telefon mówi, że wszystko dotarło, i kasuje dane akcji"); czekaj(25, () -> { try { return Json.arr(Json.obj(stan().get("server")).get("late")).isEmpty(); } catch (Exception e) { return false; } });
        admin("POST", "/archive", Json.map()); String n = Json.str(Json.obj(Json.arr(Json.parse(admin("GET", "/archiwum", null))).get(0)).get("name")); String h = admin("GET", "/raport?a=" + n, null); sprawdz(h.contains("plecak") && h.contains("PO ZAKOŃCZENIU AKCJI"), "raport z archiwum zawiera dosłane dane");
    }
    /** Czy SOS ginie, gdy zostanie wciśnięty w trakcie wysyłania innego zgłoszenia: 12 prób na zwykłym, wolnym łączu. */
    static void sosproby() throws Exception {
        akcja("SOS w trakcie wysyłania – 12 prób"); String[] f = new String[12]; for (int i = 0; i < 12; i++) f[i] = String.format("P%02d:psp", i); List<Telefon> t = zespol(f);
        for (Telefon x : t) { x.siec.opoznienie = 250; x.siec.rozrzut = 100; x.melduj("slad", "ślad", 15000); } long a = java.lang.System.currentTimeMillis();
        for (int i = 0; i < 12; i++) { Telefon x = t.get(i); spijDo(a + 300 + i * 250); x.jako(() -> x.e.sos()); }
        czekaj(30, () -> t.stream().allMatch(x -> x.zaległe() == 0)); Thread.sleep(1500); Set<String> ma = new HashSet<>(); for (Object o : lista("sos")) ma.add(Json.str(Json.obj(o).get("pid")));
        int klam = 0; for (Telefon x : t) if (!ma.contains(x.pid)) { klam++; log("ZGUBIONY SOS " + x.imie + ", telefon pokazuje: " + x.stanSos()); } sprawdz(klam == 0, "SOS z 12 telefonów: dotarło " + ma.size() + ", zgubione " + klam);
    }
    static void spijDo(long t) throws Exception { Thread.sleep(Math.max(0, t - java.lang.System.currentTimeMillis())); }
    static void film() throws Exception {
        akcja("DESZCZ – film przez rwące się łącze"); List<Telefon> t = zespol("Sokol1:sokol"); Telefon x = t.get(0); x.siec.zerwanie = .04; x.siec.opoznienie = 10; x.siec.odmowa = .2;
        byte[] f = new byte[400000]; new Random(3).nextBytes(f); f[0] = 0x1A; f[1] = 0x45; f[2] = (byte) 0xDF; f[3] = (byte) 0xA3; Path szkic = x.dir.resolve("film-szkic.webm");
        String b = x.jako(() -> { String w = x.e.filmStart(); for (int i = 0; i < f.length && w == null; i += 200000) w = x.e.filmData(Arrays.copyOfRange(f, i, Math.min(f.length, i + 200000))); x.e.filmEnd(12, null); return w; });
        log("film w telefonie: " + Files.exists(szkic) + " " + b); x.melduj("material", "film z drona", 8000); long a = java.lang.System.currentTimeMillis();
        int[] co = { 0 }; czekaj(50, () -> { if (co[0]++ % 30 == 0) x.krok(); return Json.write(x.widok().get("sent")).contains("dotarło z filmem") || Json.write(x.widok().get("sent")).contains("utracony"); }); String st = Json.write(x.widok().get("sent"));
        sprawdz(st.contains("dotarło z filmem"), "film dotarł mimo ciągłych zerwań po " + (java.lang.System.currentTimeMillis() - a) / 1000 + " s"); Object pl = Json.obj(lista("reports").get(0)).get("film");
        Path p = null; try (var z = Files.walk(kat.resolve("dane"))) { p = z.filter(q -> q.getFileName().toString().equals(Json.str(pl))).findFirst().orElse(null); } sprawdz(p != null && Arrays.equals(Files.readAllBytes(p), f), "film w sztabie jest identyczny co do bajta");
    }
    static void tlum() throws Exception {
        akcja("STADION – 90 telefonów"); String[] f = new String[90]; String[] fo = { "policja", "psp", "medyk", "wojsko", "sokol", "ochotnik", "gpr", "k9" }; for (int i = 0; i < 90; i++) f[i] = String.format("T%02d:%s", i, fo[i % 8]);
        List<Telefon> t = zespol(f); log("90 telefonów w akcji"); for (int i = 0; i < 90; i += 3) { t.get(i).siec.opoznienie = 40; t.get(i).siec.odmowa = .15; } 
        long a = java.lang.System.nanoTime(); chodz(t, 10); for (Telefon x : t) x.melduj("inne", "melduję", 0);
        Telefon z = new Telefon("Nadliczbowy", 0); try { z.dolacz("psp", "uczestnik"); sprawdz(false, "91. telefon powinien czekać"); } catch (Exception e) { sprawdz(e.toString().contains("limit 90"), "91. telefon: sztab dostaje jasny komunikat o limicie"); }
        List<Telefon> s = List.of(t.get(3), t.get(40), t.get(77)); for (Telefon x : s) x.jako(() -> x.e.sos()); long max = 0; for (Telefon x : s) max = Math.max(max, sosDotarl(x, 15)); sprawdz(max >= 0 && lista("sos").size() == 3, "3 alarmy SOS w tłoku dotarły, najdłużej " + max + " ms"); zgodne(t, 40);
        long q = java.lang.System.nanoTime(); admin("GET", "/state?since=0", null); long ms = (java.lang.System.nanoTime() - q) / 1000000; sprawdz(ms < 1500, "pełny obraz akcji w sztabie w " + ms + " ms");
    }
    /** Panel pobiera stan bez przerwy, a w tym czasie ludzie dołączają, meldują i wciskają SOS. Każda odpowiedź ma być cała. */
    static void wyscig() throws Exception {
        akcja("STADION – wszyscy naraz"); AtomicInteger dobre = new AtomicInteger(), zle = new AtomicInteger(); String[] co = { "" }; boolean[] stop = { false }; List<Thread> w = new ArrayList<>();
        for (int i = 0; i < 4; i++) { Thread q = new Thread(() -> { while (!stop[0]) try { Json.obj(Json.parse(admin("GET", "/state?since=0", null))); dobre.incrementAndGet(); } catch (Exception e) { zle.incrementAndGet(); String t = e.toString(); co[0] = t.substring(0, Math.min(60, t.length())) + "…" + t.substring(Math.max(0, t.length() - 60)); } }); q.start(); w.add(q); }
        for (int i = 0; i < 3; i++) { int k = i; Thread q = new Thread(() -> { for (int j = 0; j < 400 && !stop[0]; j++) try { admin("POST", "/invite", Json.map("label", "Z" + k + "-" + j, "role", "uczestnik", "formation", "psp", "maxUses", 1)); } catch (Exception e) { } }); q.start(); w.add(q); }
        String[] f = new String[24]; for (int i = 0; i < 24; i++) f[i] = String.format("T%02d:%s", i, i % 2 == 0 ? "psp" : "policja"); List<Telefon> t = null; String b = "";
        try { t = zespol(f); chodz(t, 3); for (Telefon x : t) { x.melduj("inne", "melduję", 0); x.jako(() -> x.e.sos()); } czekaj(20, () -> { try { return lista("sos").size() == 24; } catch (Exception e) { return false; } }); } catch (Exception e) { b = e.toString(); }
        stop[0] = true; for (Thread q : w) q.join();
        sprawdz(zle.get() == 0, "stan akcji w panelu: " + dobre.get() + " odpowiedzi całych, " + zle.get() + " urwanych " + co[0]); sprawdz(b.isEmpty(), "24 telefony dołączają w tłoku " + b.substring(0, Math.min(90, b.length())));
        if (t != null) { sprawdz(lista("sos").size() == 24, "24 SOS naraz: " + lista("sos").size()); zgodne(t, 40); }
    }
    /** Ktoś w tej samej sieci podstawia własny serwer. Telefon ma mu nic nie oddać i dalej czekać na prawdziwy sztab. */
    static void podszyty() throws Exception {
        akcja("LAS – podstawiony serwer"); Telefon x = zespol("Medyk1:medyk").get(0); chodz(List.of(x), 3); Path d2 = kat.resolve("obcy"); Files.createDirectories(d2); int h2 = http + 1, t2 = tls + 1; Process z = odpal(d2, h2, t2);
        try {
            x.siec.brakZasiegu(true); x.siec.cel = t2; x.siec.brakZasiegu(false); x.melduj("osoba", "TAJNE miejsce", 20000); x.jako(() -> x.e.sos()); chodz(List.of(x), 6); String o = admin(d2, h2, "GET", "/state?since=0", null);
            sprawdz(Json.arr(Json.obj(Json.parse(o)).get("sos")).isEmpty() && !o.contains("TAJNE") && x.zaległe() > 2, "obcy serwer nic nie dostał, w telefonie czeka " + x.zaległe()); sprawdz("oczekuje".equals(x.stanSos()) || x.stanSos().contains("ocz") || !x.stanSos().contains("dotar"), "telefon nie twierdzi, że SOS dotarł: " + x.stanSos());
            Map<String, Object> zap = Json.obj(Json.parse(admin("POST", "/invite", Json.map("label", "Nowy", "role", "uczestnik", "formation", "psp", "maxUses", 1)))); String b = new Engine(kat.resolve("tel-nowy").toFile(), q -> Base64.getEncoder().encodeToString(q)).openLink(Json.str(zap.get("appLink")).replace("%3A" + tls, "%3A" + t2));
            sprawdz(b != null, "nowy telefon nie dołączy do obcego serwera: " + b);
            x.siec.brakZasiegu(true); x.siec.cel = tls; x.siec.brakZasiegu(false); czekaj(15, () -> lista("sos").size() == 1); sprawdz(lista("sos").size() == 1, "po powrocie prawdziwego sztabu SOS dotarł"); zgodne(List.of(x), 30);
        } finally { z.destroyForcibly(); }
    }
    static void zapas() throws Exception {
        akcja("WICHURA – pada główny komputer"); List<Telefon> t = zespol("Policja1:policja", "Straz1:psp"); chodz(t, 3);
        Path d2 = kat.resolve("dane2"); Files.createDirectories(d2); String kod = Json.str(Json.obj(Json.parse(admin("GET", "/zapas-kod", null))).get("code")); Path kp = kat.resolve("kod.txt"); Files.writeString(kp, kod);
        int h2 = http + 1, t2 = tls + 1; Process z = odpal(d2, h2, t2, "--zapas-plik", kp.toString()); log("serwer zapasowy działa"); admin("POST", "/rozkaz", Json.map("text", "Odwrót do remizy", "to", "all")); chodz(t, 7);
        sprawdz(Json.arr(Json.obj(Json.parse(admin(d2, h2, "GET", "/state?since=0", null))).get("orders")).size() == 1, "rozkaz skopiował się na zapas");
        serwer.destroyForcibly().waitFor(); for (Telefon x : t) x.siec.brakZasiegu(true); log("główny komputer padł"); Telefon x = t.get(0); x.jako(() -> x.e.sos());
        czekaj(20, () -> Json.arr(Json.obj(Json.parse(admin(d2, h2, "GET", "/state?since=0", null))).get("sos")).size() == 1); sprawdz(Json.arr(Json.obj(Json.parse(admin(d2, h2, "GET", "/state?since=0", null))).get("sos")).size() == 1, "SOS poszedł na serwer zapasowy"); chodz(t, 6);
        serwer = odpal(kat.resolve("dane"), http, tls); for (Telefon y : t) y.siec.brakZasiegu(false); log("główny wrócił"); czekaj(25, () -> { try { return lista("sos").size() == 1; } catch (Exception e) { return false; } }); sprawdz(lista("sos").size() == 1, "po powrocie główny ma SOS z zapasu"); zgodne(t, 40); z.destroyForcibly();
    }

    public static void main(String[] a) throws Exception {
        nazwa = a[0]; dll = a[1]; kat = Paths.get(a[2]).toAbsolutePath(); http = Integer.parseInt(a[3]); tls = http + 1000; Files.createDirectories(kat.resolve("dane"));
        try { serwer = odpal(kat.resolve("dane"), http, tls); Symulacja.class.getDeclaredMethod(nazwa).invoke(null); }
        catch (Throwable t) { Throwable c = t.getCause() == null ? t : t.getCause(); blad++; log("BŁĄD  wyjątek: " + c); c.printStackTrace(java.lang.System.out); }
        finally { if (serwer != null) serwer.destroyForcibly(); }
        java.lang.System.out.printf("%s %s: %d dobrze, %d źle, %.0f s%n", blad == 0 ? "ZALICZONY  " : "NIEZALICZONY", nazwa, ok, blad, (java.lang.System.currentTimeMillis() - start) / 1000.0);
        java.lang.System.exit(blad == 0 ? 0 : 1);
    }
}
