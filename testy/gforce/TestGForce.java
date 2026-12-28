package org.konradszewcctvg.gforce;

import com.sun.net.httpserver.*;
import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.security.*;
import java.util.*;
import java.util.concurrent.*;
import javax.net.ssl.*;
import org.json.*;

/** Prawdziwy rdzeń telefonu G-Force (Rdzen) kontra ZASTĘPCZY sztab. Prawdziwego sztabu G-Force dla Windows nie było w materiałach. */
public class TestGForce {
    // ---------- magazyn w pamięci, zasady jak w Baza.java (SQLite) ----------
    static class Pamiec implements Rdzen.Magazyn {
        final Map<String, String> kv = new HashMap<>(); final List<String[]> ko = new ArrayList<>(); final List<String> po = new ArrayList<>(); final TreeMap<Long, String> zd = new TreeMap<>();
        public synchronized void blad(String id, String e) { for (String[] w : ko) if (w[0].equals(id)) w[4] = e; }
        public synchronized void doKolejki(String id, String j, String p) { ko.add(new String[]{id, j, p, "", ""}); }
        public synchronized void dodajPozycje(String j) { po.add(j); }
        public synchronized void dodajZdarzenie(long n, String j) { zd.put(n, j); }
        public synchronized String kolejka() { JSONArray a = new JSONArray(); for (String[] w : ko) a.put(new JSONObject().put("e", new JSONObject(w[1])).put("err", w[4])); return a.toString(); }
        public void koniec(boolean ok) { } public void poczatek() { }
        public synchronized void plikWyslany(String id, boolean z) { for (String[] w : ko) if (w[0].equals(id)) w[3] = z ? "1" : ""; }
        public synchronized List<String> pozycje(int n) { return new ArrayList<>(po.subList(0, Math.min(n, po.size()))); }
        public synchronized void usunPozycje(int n) { po.subList(0, Math.min(n, po.size())).clear(); }
        public synchronized void usunZKolejki(String id) { ko.removeIf(w -> w[0].equals(id)); }
        public synchronized String wez(String k) { return kv.get(k); }
        public synchronized void wyczysc() { zd.clear(); ko.clear(); po.clear(); kv.remove("konto"); }
        public synchronized void wyczyscZdarzenia() { zd.clear(); }
        public synchronized List<String[]> zKolejki(int n) { List<String[]> r = new ArrayList<>(); for (String[] w : ko) if (w[4].isEmpty() && r.size() < n) r.add(new String[]{w[0], w[1], w[2], w[3]}); return r; }
        public synchronized void zapisz(String k, String v) { kv.put(k, v); }
        public synchronized String zdarzeniaOd(long n) { return new JSONArray(zd.tailMap(n, false).values()).toString(); }
        synchronized int zostalo() { int b = 0; for (String[] w : ko) if (w[4].isEmpty()) b++; return b + po.size(); }
    }
    // ---------- zastępczy sztab ----------
    static class Sztab {
        final Map<String, JSONObject> ev = new ConcurrentHashMap<>(); final Map<String, Long> kiedy = new ConcurrentHashMap<>(); final Set<String> pliki = ConcurrentHashMap.newKeySet(); final Set<Long> poz = ConcurrentHashMap.newKeySet(); final Set<String> miejsca = ConcurrentHashMap.newKeySet(); volatile int zle; volatile boolean odrzuc; HttpsServer s; volatile long zegar; volatile int dlugo = 1500, ping;
        Sztab(SSLContext c) throws Exception {
            s = HttpsServer.create(new InetSocketAddress("127.0.0.1", 0), 50); s.setHttpsConfigurator(new HttpsConfigurator(c)); s.setExecutor(Executors.newCachedThreadPool(r -> { Thread t = new Thread(r); t.setDaemon(true); return t; }));
            s.createContext("/t/", x -> { try { obsluz(x); } catch (Throwable t) { x.close(); } }); s.start();
        }
        void odp(HttpExchange x, int kod, JSONObject o) throws IOException { byte[] b = o.toString().getBytes(StandardCharsets.UTF_8); x.getResponseHeaders().set("Content-Type", "application/json"); x.sendResponseHeaders(kod, b.length); x.getResponseBody().write(b); x.close(); }
        void obsluz(HttpExchange x) throws Exception {
            String p = x.getRequestURI().getPath(); byte[] b = x.getRequestBody().readAllBytes(); long now = System.currentTimeMillis() + zegar;
            if (p.equals("/t/join")) odp(x, 200, new JSONObject().put("id", "d1").put("key", "k1")); else if (p.equals("/t/ping")) { ping++; odp(x, 200, new JSONObject().put("ok", 1)); }
            else if (p.equals("/t/sync")) { Thread.sleep(x.getRequestURI().getQuery().contains("rv=0") ? 0 : dlugo); odp(x, 200, new JSONObject().put("st", "ok").put("ev", new JSONArray()).put("act", new JSONObject().put("id", "a1")).put("n", 1).put("rv", 1).put("pv", 1).put("me", new JSONObject().put("call", "T1")).put("now", now)); }
            else if (p.startsWith("/t/file/")) { pliki.add(p.substring(8)); odp(x, 200, new JSONObject().put("ok", 1)); }
            else if (p.equals("/t/ev")) {
                JSONObject o = new JSONObject(new String(b, StandardCharsets.UTF_8)), res = new JSONObject(); JSONArray e = o.getJSONArray("ev"), q = o.getJSONArray("pos");
                for (int i = 0; i < e.length(); i++) if (e.getJSONObject(i).toString().contains("TRUCIZNA")) { zle++; odp(x, 400, new JSONObject().put("err", "zły wpis")); return; }
                for (int i = 0; i < e.length(); i++) { JSONObject w = e.getJSONObject(i); String f = w.getJSONObject("p").optString("file", ""); if (f.length() > 0 && !pliki.contains(f)) { res.put(w.getString("id"), "plik"); continue; } ev.put(w.getString("id"), w); kiedy.putIfAbsent(w.getString("id"), System.currentTimeMillis()); res.put(w.getString("id"), ""); }
                for (int i = 0; i < q.length(); i++) { poz.add(q.getJSONObject(i).getLong("t")); miejsca.add(q.getJSONObject(i).get("la") + "," + q.getJSONObject(i).get("lo")); } odp(x, 200, new JSONObject().put("res", res));
            } else odp(x, 404, new JSONObject().put("err", "?"));
        }
    }
    static int bledy = 0; static void spr(boolean ok, String t) { System.out.println((ok ? "OK    " : "BŁĄD  ") + t); if (!ok) bledy++; }
    static void czekaj(int s, Callable<Boolean> w) throws Exception { long k = System.currentTimeMillis() + s * 1000L; while (!w.call() && System.currentTimeMillis() < k) Thread.sleep(50); }
    static Rdzen telefon(Pamiec m, File d, Siec siec, String odcisk) throws Exception {
        Rdzen r = new Rdzen(m, d, new Rdzen.Sluchacz() { public void nowe(JSONObject o) { } public void zmiana() { } });
        r.dolacz(new JSONObject().put("a", new JSONArray().put(new JSONObject().put("u", "https://127.0.0.1:" + siec.port).put("c", false))).put("p", odcisk).put("k", "kod"), new JSONObject().put("call", "T1").put("name", "Test"), false); r.start(); czekaj(8, () -> "ok".equals(r.stan().optString("st"))); if (!"ok".equals(r.stan().optString("st"))) throw new IllegalStateException(r.stan().toString()); return r;
    }
    public static void main(String[] a) throws Exception {
        Path kat = Files.createTempDirectory("gforce"); String[] kt = {System.getProperty("java.home") + "/bin/keytool", "-genkeypair", "-alias", "s", "-keyalg", "RSA", "-dname", "CN=test", "-storepass", "testtest", "-keystore", kat + "/s.p12", "-storetype", "PKCS12"};
        new ProcessBuilder(kt).redirectErrorStream(true).redirectOutput(kat.resolve("kt.log").toFile()).start().waitFor(); KeyStore ks = KeyStore.getInstance("PKCS12"); try (InputStream i = Files.newInputStream(kat.resolve("s.p12"))) { ks.load(i, "testtest".toCharArray()); }
        KeyManagerFactory kf = KeyManagerFactory.getInstance("SunX509"); kf.init(ks, "testtest".toCharArray()); SSLContext c = SSLContext.getInstance("TLS"); c.init(kf.getKeyManagers(), null, null); String odc = Rdzen.doB64(MessageDigest.getInstance("SHA-256").digest(ks.getCertificate("s").getPublicKey().getEncoded()));
        long zegar = System.currentTimeMillis();
        { // 1. SOS w trakcie wysyłania dużego zdjęcia przez słabe łącze
            Sztab s = new Sztab(c); Siec n = new Siec(s.s.getAddress().getPort(), 1); Pamiec m = new Pamiec(); Rdzen r = telefon(m, kat.resolve("t1").toFile(), n, odc); n.bajtowNaSek = 8000; n.opoznienie = 60;
            byte[] z = new byte[120000]; new Random(1).nextBytes(z); String f = r.zapiszPlik(z); r.wyslij("foto", "", new JSONObject().put("file", f)); for (int i = 0; i < 20; i++) r.pozycja(50.5 + i * 1e-5, 22, 5, 100, 1, 0, 40, System.currentTimeMillis() - 20000 + i * 1000); Thread.sleep(3000);
            long t = System.currentTimeMillis(); String id = r.wyslij("alarm", "", new JSONObject().put("la", 50.5).put("lo", 22.0)); czekaj(30, () -> s.ev.containsKey(id)); long ms = s.kiedy.getOrDefault(id, 0L) - t; spr(s.ev.containsKey(id) && ms < 6000, "alarm w trakcie wysyłania zdjęcia (8 KB/s): " + (s.ev.containsKey(id) ? "dotarł po " + ms + " ms" : "nie dotarł w 30 s"));
            n.bajtowNaSek = 0; czekaj(20, () -> m.zostalo() == 0); spr(m.zostalo() == 0 && s.poz.size() == 20 && s.ev.size() == 2, "zdjęcie i 20 pozycji też dotarły: zdarzeń " + s.ev.size() + ", pozycji " + s.poz.size()); r.stop();
        }
        ExecutorService ex = Executors.newCachedThreadPool(); List<Future<?>> w = new ArrayList<>();
        w.add(ex.submit(() -> { // 2. burza: zerwania i gubione odpowiedzi
            Sztab s = new Sztab(c); Siec n = new Siec(s.s.getAddress().getPort(), 2); Pamiec m = new Pamiec(); Rdzen r = telefon(m, kat.resolve("t2").toFile(), n, odc); n.opoznienie = 30; n.rozrzut = 120; n.odmowa = .25; n.zerwanie = .03; n.zgubOdpowiedz = .2; Set<String> id = new HashSet<>(); long t0 = System.currentTimeMillis();
            for (int i = 0; i < 40; i++) { r.pozycja(50.5, 22 + i * 1e-5, 12, 0, 1, 0, 40, t0 + i); if (i % 4 == 0) id.add(r.wyslij(i == 20 ? "alarm" : "msg", "", new JSONObject().put("text", "w" + i))); Thread.sleep(150); }
            czekaj(40, () -> m.zostalo() == 0); synchronized (TestGForce.class) { spr(s.ev.keySet().equals(id) && s.miejsca.size() == 40, "burza: zdarzeń " + s.ev.size() + "/10, pozycji " + s.miejsca.size() + "/40 (różnych godzin " + s.poz.size() + "), w kolejce " + m.zostalo()); } r.stop(); return 0; }));
        w.add(ex.submit(() -> { // 3. jeden zły wpis nie zatrzymuje reszty
            Sztab s = new Sztab(c); Siec n = new Siec(s.s.getAddress().getPort(), 3); Pamiec m = new Pamiec(); Rdzen r = telefon(m, kat.resolve("t3").toFile(), n, odc); n.brakZasiegu(true); for (int i = 0; i < 30; i++) r.wyslij("msg", "", new JSONObject().put("text", i == 7 ? "TRUCIZNA" : "w" + i)); n.brakZasiegu(false);
            czekaj(35, () -> s.ev.size() == 29 && m.zostalo() == 0); synchronized (TestGForce.class) { spr(s.ev.size() == 29 && m.zostalo() == 0, "zły wpis nie blokuje kolejki: dotarło " + s.ev.size() + "/29, w kolejce " + m.zostalo()); } r.stop(); return 0; }));
        w.add(ex.submit(() -> { // 4. brak zasięgu, restart telefonu, zegar sztabu inny o 30 min
            Sztab s = new Sztab(c); s.zegar = 1800000; Siec n = new Siec(s.s.getAddress().getPort(), 4); Pamiec m = new Pamiec(); Rdzen r = telefon(m, kat.resolve("t4").toFile(), n, odc); n.brakZasiegu(true); r.stop();
            Rdzen r2 = new Rdzen(m, kat.resolve("t4").toFile(), new Rdzen.Sluchacz() { public void nowe(JSONObject o) { } public void zmiana() { } }); long t = System.currentTimeMillis(); String id = r2.wyslij("alarm", "", new JSONObject()); r2.start(); Thread.sleep(4000); n.brakZasiegu(false); czekaj(35, () -> s.ev.containsKey(id));
            synchronized (TestGForce.class) { spr(s.ev.containsKey(id), "alarm po restarcie telefonu bez zasięgu dotarł"); if (s.ev.containsKey(id)) spr(Math.abs(s.ev.get(id).getLong("t") - t - 1800000) < 5000, "godzina alarmu w czasie sztabu mimo restartu telefonu (różnica " + (s.ev.get(id).getLong("t") - t - 1800000) / 1000 + " s)"); } r2.stop(); return 0; }));
        w.add(ex.submit(() -> { // 5. podstawiony sztab
            Sztab s = new Sztab(c); Siec n = new Siec(s.s.getAddress().getPort(), 5); String b = null; try { telefon(new Pamiec(), kat.resolve("t5").toFile(), n, "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"); } catch (IOException e) { b = e.getMessage(); } synchronized (TestGForce.class) { spr(b != null, "podstawiony sztab z innym kluczem: odmowa (" + b + ")"); } return 0; }));
        for (Future<?> f : w) try { f.get(); } catch (ExecutionException e) { spr(false, "wyjątek " + e.getCause()); e.getCause().printStackTrace(System.out); }
        System.out.println((bledy == 0 ? "ZALICZONY" : "NIEZALICZONY") + " gforce, błędów: " + bledy + ", " + (System.currentTimeMillis() - zegar) / 1000 + " s"); System.exit(bledy == 0 ? 0 : 1);
    }
}
