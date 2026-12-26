import java.io.*;
import java.net.*;
import java.util.*;
import java.util.concurrent.*;

/** Pośrednik TCP udający złą łączność: opóźnienia, wolne łącze, zerwania, gubione odpowiedzi i całkowity brak zasięgu. */
final class Siec implements Closeable {
    volatile int opoznienie, rozrzut;       // ms na paczkę
    volatile int bajtowNaSek;               // 0 = bez limitu
    volatile double odmowa, zerwanie;       // szansa odrzucenia połączenia / zerwania w trakcie (na paczkę)
    volatile double zgubOdpowiedz;          // serwer dostał, telefon nie zobaczył odpowiedzi
    volatile boolean cisza;                 // brak zasięgu
    volatile boolean dziura;                // cicha awaria: połączenia wiszą, dane nie przechodzą
    volatile int cel;
    final int port;
    private static int licznik = 1;
    private final String adres;            // każdy telefon ma swój adres, jak w terenie
    private final ServerSocket ss;
    private final Set<Socket> otwarte = ConcurrentHashMap.newKeySet();
    private final Random los;

    Siec(int cel, long ziarno) throws IOException {
        this.cel = cel; synchronized (Siec.class) { licznik++; adres = "127.0." + (licznik / 250) + "." + (licznik % 250 + 2); } this.los = new Random(ziarno);
        ss = new ServerSocket(0, 200, InetAddress.getByName("127.0.0.1")); port = ss.getLocalPort();
        watek(() -> { while (true) { Socket a; try { a = ss.accept(); } catch (IOException e) { return; } watek(() -> obsluz(a)); } });
    }
    static void watek(Runnable r) { Thread t = new Thread(r); t.setDaemon(true); t.start(); }
    static void spij(long ms) { try { Thread.sleep(Math.max(0, ms)); } catch (InterruptedException e) { throw new RuntimeException(e); } }
    void brakZasiegu(boolean tak) { cisza = tak; if (tak) for (Socket s : otwarte) zamknij(s); }

    private void obsluz(Socket a) {
        if (cisza || los.nextDouble() < odmowa) { zamknij(a); return; }
        otwarte.add(a); while (dziura && !a.isClosed()) spij(50);
        try {
            Socket b = new Socket(InetAddress.getByName("127.0.0.1"), cel, InetAddress.getByName(adres), 0); otwarte.add(b);
            boolean gub = los.nextDouble() < zgubOdpowiedz;
            watek(() -> pompuj(a, b, false)); pompuj(b, a, gub);
        } catch (IOException e) { zamknij(a); }
    }
    private void pompuj(Socket z, Socket d, boolean gub) {
        byte[] buf = new byte[bajtowNaSek > 0 ? Math.max(256, bajtowNaSek / 8) : 16384]; long razem = 0;
        try {
            InputStream in = z.getInputStream(); OutputStream out = d.getOutputStream(); int n;
            while ((n = in.read(buf)) > 0) {
                if (cisza || los.nextDouble() < zerwanie) break;
                while (dziura && !z.isClosed()) spij(50);
                razem += n; if (gub && razem > 2600) break; // po uzgodnieniu TLS: odpowiedź HTTP ginie
                if (opoznienie > 0) spij(opoznienie + los.nextInt(rozrzut + 1));
                if (bajtowNaSek > 0) spij(n * 1000L / bajtowNaSek);
                out.write(buf, 0, n);
            }
        } catch (IOException | RuntimeException e) { /* zerwane */ }
        zamknij(z); zamknij(d);
    }
    private void zamknij(Socket s) { otwarte.remove(s); try { s.close(); } catch (IOException e) { } }
    public void close() throws IOException { ss.close(); for (Socket s : otwarte) zamknij(s); }
}
