package org.konradszewcctvg.gforce;

import java.nio.file.*;
import java.security.*;
import java.util.concurrent.*;
import javax.net.ssl.*;
import org.json.*;

/** Strażnik połączenia: decyzje oraz prawdziwy Rdzen z zastępczym sztabem i łączem, które pada po cichu. Buduje się razem z TestGForce i Siec. */
public final class TestStraznikPolaczenia {
    static int bledy;
    static synchronized void spr(boolean ok, String t) { System.out.println((ok ? "OK    " : "BŁĄD  ") + t); if (!ok) bledy++; }
    static void d(String opis, StraznikPolaczenia.Decyzja o, boolean akt, boolean ok, boolean zyje, long odb, long cisza) { spr(StraznikPolaczenia.ocen(akt, ok, zyje, odb, cisza) == o, opis); }
    static boolean ok(Rdzen r) { return r.lacze(); }
    /** Zastępuje usługę Androida: co 10 s woła strażnika. */
    static ScheduledExecutorService pilnuj(Rdzen r) { ScheduledExecutorService e = Executors.newSingleThreadScheduledExecutor(); e.scheduleWithFixedDelay(r::kontrolujLacze, 10, 10, TimeUnit.SECONDS); return e; }
    static long watki(String n) { return Thread.getAllStackTraces().keySet().stream().filter(t -> t.getName().equals(n) && t.isAlive()).count(); }

    public static void main(String[] a) throws Exception {
        var N = StraznikPolaczenia.Decyzja.NIC; var W = StraznikPolaczenia.Decyzja.WZNOW; var S = StraznikPolaczenia.Decyzja.SPRAWDZ; var O = StraznikPolaczenia.Decyzja.ODSWIEZ;
        d("brak konta", N, false, false, false, 200000, 200000); d("świeża odpowiedź", N, true, true, true, 0, 0); d("cisza 19,9 s", N, true, true, true, 19999, 19999);
        d("cisza 20 s: zapytaj sztab", S, true, true, true, 20000, 20000); d("odbiór czeka, ale próba się udała", N, true, true, true, 44000, 3000);
        d("odbiór martwy 110 s mimo udanych prób", O, true, true, true, 110000, 3000); d("bez sieci: nie przeszkadza", N, true, false, true, 500000, 500000);
        d("zakończony wątek", W, true, true, false, 0, 0); d("zakończony wątek bez sieci", W, true, false, false, 0, 0);

        Path kat = Files.createTempDirectory("straznik"); new ProcessBuilder(System.getProperty("java.home") + "/bin/keytool", "-genkeypair", "-alias", "s", "-keyalg", "RSA", "-dname", "CN=test", "-storepass", "testtest", "-keystore", kat + "/s.p12", "-storetype", "PKCS12").redirectErrorStream(true).redirectOutput(kat.resolve("l").toFile()).start().waitFor();
        KeyStore ks = KeyStore.getInstance("PKCS12"); try (var i = Files.newInputStream(kat.resolve("s.p12"))) { ks.load(i, "testtest".toCharArray()); }
        KeyManagerFactory kf = KeyManagerFactory.getInstance("SunX509"); kf.init(ks, "testtest".toCharArray()); SSLContext c = SSLContext.getInstance("TLS"); c.init(kf.getKeyManagers(), null, null);
        String odc = Rdzen.doB64(MessageDigest.getInstance("SHA-256").digest(ks.getCertificate("s").getPublicKey().getEncoded()));

        var s = new TestGForce.Sztab(c); s.dlugo = 45000; Siec n = new Siec(s.s.getAddress().getPort(), 1); var m = new TestGForce.Pamiec(); Rdzen r = TestGForce.telefon(m, kat.resolve("t").toFile(), n, odc); var e = pilnuj(r);
        String konto = m.wez("konto") == null ? "" : new JSONObject(m.wez("konto")).getString("klucz");
        // 1. spokojne czekanie: strażnik nie może zrywać zdrowego łącza
        boolean zerwal = false; for (int i = 0; i < 500; i++) { Thread.sleep(100); if (!ok(r)) zerwal = true; } spr(!zerwal && s.ping > 1, "zdrowe łącze przez 50 s bez zrywania, prób strażnika " + (s.ping - 1));
        // 2. łącze pada po cichu: gniazda otwarte, dane giną
        n.dziura = true; String id = r.wyslij("alarm", "", new JSONObject().put("la", 50.5)); long t = System.currentTimeMillis(); TestGForce.czekaj(90, () -> !ok(r)); long ms = System.currentTimeMillis() - t; spr(!ok(r) && ms < 45000, "cicha awaria wykryta po " + ms / 1000 + " s"); spr(m.zostalo() == 1, "alarm czeka w kolejce");
        Thread.sleep(3000); n.dziura = false; n.brakZasiegu(true); n.brakZasiegu(false); t = System.currentTimeMillis(); TestGForce.czekaj(60, () -> ok(r) && s.ev.containsKey(id) && m.zostalo() == 0); spr(ok(r) && s.ev.containsKey(id) && m.zostalo() == 0, "po powrocie łącza alarm dotarł po " + (System.currentTimeMillis() - t) / 1000 + " s");
        // 3. zmiana sieci przy starym odbiorze, który wisi
        Thread.sleep(2000); n.dziura = true; Thread.sleep(500); n.dziura = false; t = System.currentTimeMillis(); r.zmienionoSiec(); TestGForce.czekaj(20, () -> ok(r)); spr(ok(r), "zmiana sieci: połączony ponownie po " + (System.currentTimeMillis() - t) + " ms");
        // 4. sto szybkich zmian sieci nie mnoży wątków
        for (int i = 0; i < 100; i++) { r.zmienionoSiec(); r.kontrolujLacze(); } TestGForce.czekaj(20, () -> ok(r)); spr(ok(r) && watki("gf-odbior") == 1 && watki("gf-nadawanie") == 1, "100 zmian sieci: odbiorców " + watki("gf-odbior") + ", nadawców " + watki("gf-nadawanie"));
        // 5. konto i zatrzymanie
        spr(konto.length() > 0 && new JSONObject(m.wez("konto")).getString("klucz").equals(konto), "konto zachowane");
        e.shutdownNow(); r.stop(); Thread.sleep(1500); r.kontrolujLacze(); spr(watki("gf-odbior") == 0, "po zatrzymaniu usługi strażnik niczego nie wznawia");
        System.out.println((bledy == 0 ? "ZALICZONY" : "NIEZALICZONY") + " straznik, błędów: " + bledy); System.exit(bledy == 0 ? 0 : 1);
    }
}
