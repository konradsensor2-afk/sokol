package org.konradszewcctvg.gforce;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.ConnectException;
import java.net.DatagramPacket;
import java.net.DatagramSocket;
import java.net.InetAddress;
import java.net.NoRouteToHostException;
import java.net.SocketTimeoutException;
import java.net.URL;
import java.net.URLConnection;
import java.net.URLEncoder;
import java.net.UnknownHostException;
import java.nio.charset.Charset;
import java.security.GeneralSecurityException;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.security.SecureRandom;
import java.security.cert.CertificateException;
import java.security.cert.X509Certificate;
import java.util.ArrayList;
import java.util.Collection;
import java.util.HashMap;
import java.util.HashSet;
import java.util.Iterator;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import javax.net.ssl.HostnameVerifier;
import javax.net.ssl.HttpsURLConnection;
import javax.net.ssl.SSLContext;
import javax.net.ssl.SSLException;
import javax.net.ssl.SSLSession;
import javax.net.ssl.SSLSocketFactory;
import javax.net.ssl.TrustManager;
import javax.net.ssl.X509TrustManager;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

/* loaded from: classes.dex */
public class Rdzen {
    private static final String ALF = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";
    private static final int MAX_PLIK = 15728640;
    private JSONArray adresy;
    private JSONObject akcja;
    private volatile JSONObject apk = new JSONObject();
    private volatile HttpsURLConnection czeka;
    private volatile boolean dziala;
    private SSLSocketFactory fabryka;
    private volatile String id;
    private JSONObject ja;
    private volatile boolean kamera;
    private volatile String klucz;
    private JSONArray koledzy;
    private volatile int ktory;
    private final Magazyn m;
    private long n;
    private volatile boolean naEkranie;
    private int nieudane;
    private volatile String odcisk;
    private volatile long ostatnio;
    /** Ostatni znak życia ze sztabu: dowolna odebrana porcja danych, także w trakcie wolnego pobierania. */
    private volatile long znakNs = System.nanoTime();
    /** Ostatnia porcja danych z długiego odbioru. */
    private volatile long odbiorNs = System.nanoTime();
    private volatile String czekaUrl = "";
    private volatile boolean czekaZapas;
    private volatile Thread proba;
    private Thread odbiorca;
    private Thread nadawca;
    private final File pliki;
    private volatile int pokolenie;
    private volatile boolean polaczony;
    private volatile boolean przerwano;
    private long pv;
    private volatile long roznica;
    private long rv;
    private final Sluchacz sl;
    private volatile String st;
    private JSONArray zespoly;
    static final Charset UTF = Charset.forName("UTF-8");
    private static final HostnameVerifier KAZDA = new HostnameVerifier() { // from class: org.konradszewcctvg.gforce.Rdzen.2
        @Override // javax.net.ssl.HostnameVerifier
        public boolean verify(String str, SSLSession sSLSession) {
            return true;
        }
    };
    public volatile Otwieracz otwieracz = new Otwieracz() { // from class: org.konradszewcctvg.gforce.Rdzen.1
        @Override // org.konradszewcctvg.gforce.Rdzen.Otwieracz
        public URLConnection otworz(URL url, boolean z) throws IOException {
            if (z) {
                return null;
            }
            return url.openConnection();
        }

        @Override // org.konradszewcctvg.gforce.Rdzen.Otwieracz
        public String siec() {
            return "próba";
        }

        @Override // org.konradszewcctvg.gforce.Rdzen.Otwieracz
        public JSONArray szukaj(String str) {
            return new JSONArray();
        }
    };
    private final Object budzik = new Object();
    private volatile String blad = "";
    private final Map<String, JSONObject> poz = new HashMap();
    private volatile boolean jestCoWyslac = true;
    private volatile int przerwaSync = 1;
    private volatile int partia = 40;
    private String fabrykaOdcisk = "";

    public static class Brak extends IOException {
        public final int kod;

        Brak(int i, String str) {
            super(str);
            this.kod = i;
        }
    }

    public interface Magazyn {
        void blad(String str, String str2);

        void doKolejki(String str, String str2, String str3);

        void dodajPozycje(String str);

        void dodajZdarzenie(long j, String str);

        String kolejka();

        void koniec(boolean z);

        void plikWyslany(String str, boolean z);

        void poczatek();

        List<String> pozycje(int i);

        void usunPozycje(int i);

        void usunZKolejki(String str);

        String wez(String str);

        void wyczysc();

        void wyczyscZdarzenia();

        List<String[]> zKolejki(int i);

        void zapisz(String str, String str2);

        String zdarzeniaOd(long j);
    }

    static class Nieudane extends IOException {
        Nieudane(String str, IOException iOException) {
            super(str, iOException);
        }
    }

    public static class Odp {
        public byte[] b;
        public int kod;
        public String typ;

        public String tekst() {
            return new String(this.b, Rdzen.UTF);
        }
    }

    public interface Otwieracz {
        URLConnection otworz(URL url, boolean z) throws IOException;

        String siec();

        JSONArray szukaj(String str) throws IOException;
    }

    public interface Sluchacz {
        void nowe(JSONObject jSONObject);

        void zmiana();
    }

    public Rdzen(Magazyn magazyn, File file, Sluchacz sluchacz) {
        this.adresy = new JSONArray();
        this.koledzy = new JSONArray();
        this.zespoly = new JSONArray();
        this.akcja = new JSONObject();
        this.ja = new JSONObject();
        this.id = "";
        this.klucz = "";
        this.odcisk = "";
        this.st = "";
        this.m = magazyn;
        this.sl = sluchacz;
        this.pliki = file;
        file.mkdirs();
        String wez = magazyn.wez("konto");
        if (wez == null) {
            return;
        }
        try {
            JSONObject jSONObject = new JSONObject(wez);
            this.id = jSONObject.getString("id");
            this.odcisk = jSONObject.optString("odcisk");
            this.adresy = jSONObject.getJSONArray("adresy");
            this.st = jSONObject.optString("st", "czeka");
            this.ja = obj(jSONObject, "ja");
            this.akcja = obj(jSONObject, "akcja");
            this.koledzy = tab(jSONObject, "koledzy");
            this.zespoly = tab(jSONObject, "zespoly");
            this.n = jSONObject.optLong("n");
            this.roznica = jSONObject.optLong("roznica");
            this.klucz = jSONObject.getString("klucz");
        } catch (JSONException e) {
            this.klucz = "";
        }
    }

    static byte[] czytaj(InputStream inputStream, int i) throws IOException {
        return czytaj(inputStream, i, null);
    }

    private static byte[] czytaj(InputStream inputStream, int i, Runnable znak) throws IOException {
        ByteArrayOutputStream byteArrayOutputStream = new ByteArrayOutputStream();
        byte[] bArr = new byte[16384];
        do {
            int read = inputStream.read(bArr);
            if (read <= 0) {
                return byteArrayOutputStream.toByteArray();
            }
            byteArrayOutputStream.write(bArr, 0, read);
            if (znak != null) {
                znak.run();
            }
        } while (byteArrayOutputStream.size() <= i);
        throw new IOException("Za duża odpowiedź.");
    }

    static String doB64(byte[] bArr) {
        StringBuilder sb = new StringBuilder();
        int length = bArr.length;
        int i = 0;
        int i2 = 0;
        int i3 = 0;
        while (i < length) {
            i2 = (i2 << 8) | (bArr[i] & 255);
            int i4 = i3 + 8;
            while (i4 >= 6) {
                i4 -= 6;
                sb.append(ALF.charAt((i2 >> i4) & 63));
            }
            i++;
            i3 = i4;
        }
        if (i3 > 0) {
            sb.append(ALF.charAt((i2 << (6 - i3)) & 63));
        }
        return sb.toString();
    }

    private void drzemka(long j) {
        synchronized (this.budzik) {
            try {
                this.budzik.wait(j);
            } catch (InterruptedException e) {
                this.dziala = false;
            }
        }
    }

    /** Zrozumiały powód dla ratownika. Szczegóły techniczne są w „Sprawdź połączenie”. */
    private static String powod(IOException e) {
        String t = etap(e);
        return t.startsWith("błąd szyfrowania") || t.equals(String.valueOf(e.getMessage())) ? "" : ": " + t;
    }

    private static String etap(IOException iOException) {
        for (Throwable th = iOException; th != null; th = th.getCause()) {
            if (th instanceof CertificateException) {
                return "to inny serwer (inny klucz)";
            }
        }
        String valueOf = String.valueOf(iOException.getMessage());
        return iOException instanceof SocketTimeoutException ? valueOf.contains("connect") ? "komputer nie odpowiada: inna sieć albo blokuje zapora" : "komputer odebrał połączenie, ale szyfrowanie stanęło" : iOException instanceof ConnectException ? valueOf.contains("refused") ? "komputer odpowiada, ale serwer sztabu nie działa" : "nie ma drogi do komputera: inna sieć albo blokuje zapora" : iOException instanceof NoRouteToHostException ? "nie ma drogi do komputera: inna sieć" : iOException instanceof SSLException ? "błąd szyfrowania: " + valueOf : valueOf;
    }

    private synchronized SSLSocketFactory fabryka(final String str) throws IOException {
        SSLSocketFactory sSLSocketFactory;
        if (this.fabryka != null && this.fabrykaOdcisk.equals(str)) {
            sSLSocketFactory = this.fabryka;
        } else {
            if (str.length() < 40) {
                throw new IOException("Brak odcisku serwera. Zeskanuj kod zaproszenia jeszcze raz.");
            }
            try {
                SSLContext sSLContext = SSLContext.getInstance("TLS");
                sSLContext.init(null, new TrustManager[]{new X509TrustManager() { // from class: org.konradszewcctvg.gforce.Rdzen.6
                    @Override // javax.net.ssl.X509TrustManager
                    public void checkClientTrusted(X509Certificate[] x509CertificateArr, String str2) throws CertificateException {
                        throw new CertificateException();
                    }

                    @Override // javax.net.ssl.X509TrustManager
                    public void checkServerTrusted(X509Certificate[] x509CertificateArr, String str2) throws CertificateException {
                        try {
                            if (!MessageDigest.isEqual(Rdzen.doB64(MessageDigest.getInstance("SHA-256").digest(x509CertificateArr[0].getPublicKey().getEncoded())).getBytes(Rdzen.UTF), str.getBytes(Rdzen.UTF))) {
                                throw new CertificateException("Serwer ma inny klucz niż ten z kodu QR.");
                            }
                        } catch (NoSuchAlgorithmException e) {
                            throw new CertificateException(e);
                        }
                    }

                    @Override // javax.net.ssl.X509TrustManager
                    public X509Certificate[] getAcceptedIssuers() {
                        return new X509Certificate[0];
                    }
                }}, new SecureRandom());
                this.fabryka = sSLContext.getSocketFactory();
                this.fabrykaOdcisk = str;
                sSLSocketFactory = this.fabryka;
            } catch (GeneralSecurityException e) {
                throw new IOException(e);
            }
        }
        return sSLSocketFactory;
    }

    private synchronized void lacze(boolean z, String str) {
        boolean z2 = (this.polaczony == z && this.blad.equals(str)) ? false : true;
        this.polaczony = z;
        this.blad = str;
        if (z) {
            this.ostatnio = System.currentTimeMillis();
            this.znakNs = System.nanoTime();
            this.odbiorNs = this.znakNs;
        }
        if (z2) {
            this.sl.zmiana();
        }
    }

    /* JADX INFO: Access modifiers changed from: private */
    public void nadawaj(int nr) {
        int przerwa = 2;
        while (this.dziala && nr == this.pokolenie) {
            synchronized (this.budzik) {
                if (!this.jestCoWyslac) {
                    try {
                        this.budzik.wait(20000L);
                    } catch (InterruptedException e) {
                        return;
                    }
                }
                this.jestCoWyslac = false;
            }
            try {
                while (this.dziala && nr == this.pokolenie && this.st.equals("ok") && paczka()) {
                    przerwa = 2;
                }
            } catch (Exception e) {
                try {
                    Thread.sleep(przerwa * 1000);
                } catch (InterruptedException e2) {
                    return;
                }
                przerwa = Math.min(5, przerwa * 2);
                synchronized (this.budzik) {
                    this.jestCoWyslac = true;
                }
            }
        }
    }

    public static String nowyId() {
        byte[] bArr = new byte[12];
        new SecureRandom().nextBytes(bArr);
        StringBuilder sb = new StringBuilder();
        for (byte b : bArr) {
            sb.append(String.format("%02x", Integer.valueOf(b & 255)));
        }
        return sb.toString();
    }

    public static String numer(String str) {
        try {
            byte[] digest = MessageDigest.getInstance("SHA-256").digest(str.getBytes(UTF));
            long j = ((digest[3] & 255) | ((((digest[0] & 255) << 24) | ((digest[1] & 255) << 16)) | ((digest[2] & 255) << 8))) % 1000000;
            return String.format(Locale.ROOT, "%03d %03d", Long.valueOf(j / 1000), Long.valueOf(j % 1000));
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);
        }
    }

    private static JSONObject obj(JSONObject jSONObject, String str) {
        JSONObject optJSONObject = jSONObject.optJSONObject(str);
        return optJSONObject != null ? optJSONObject : new JSONObject();
    }

    private void obsluz(JSONObject jSONObject) throws JSONException {
        boolean z = true;
        ArrayList arrayList = new ArrayList();
        synchronized (this) {
            String optString = jSONObject.optString("st", this.st);
            boolean z2 = !optString.equals(this.st);
            this.st = optString;
            if (this.st.equals("ok")) {
                JSONArray jSONArray = jSONObject.getJSONArray("ev");
                boolean optBoolean = jSONObject.optBoolean("reset");
                this.m.poczatek();
                if (optBoolean) {
                    try {
                        this.m.wyczyscZdarzenia();
                    } catch (Throwable th) {
                        this.m.koniec(false);
                        throw th;
                    }
                }
                for (int i = 0; i < jSONArray.length(); i++) {
                    JSONObject jSONObject2 = jSONArray.getJSONObject(i);
                    this.m.dodajZdarzenie(jSONObject2.getLong("n"), jSONObject2.toString());
                    if (!jSONObject2.getString("by").equals("D:" + this.id) && (!optBoolean || jSONObject2.getLong("at") > jSONObject.getLong("now") - 600000)) {
                        arrayList.add(jSONObject2);
                    }
                }
                this.akcja = jSONObject.getJSONObject("act");
                this.n = jSONObject.getLong("n");
                this.rv = jSONObject.getLong("rv");
                this.pv = jSONObject.getLong("pv");
                this.ja = jSONObject.getJSONObject("me");
                this.kamera = jSONObject.optBoolean("cam");
                this.apk = obj(jSONObject, "apk");
                this.roznica = jSONObject.getLong("now") - System.currentTimeMillis();
                if (optBoolean) {
                    this.poz.clear();
                }
                JSONArray optJSONArray = jSONObject.optJSONArray("pos");
                if (optJSONArray != null) {
                    this.poz.clear();
                    for (int i2 = 0; i2 < optJSONArray.length(); i2++) {
                        this.poz.put(optJSONArray.getJSONObject(i2).getString("d"), optJSONArray.getJSONObject(i2));
                    }
                }
                if (jSONObject.has("mates")) {
                    this.koledzy = jSONObject.getJSONArray("mates");
                    this.zespoly = jSONObject.getJSONArray("teams");
                    JSONArray optJSONArray2 = jSONObject.optJSONArray("addrs");
                    if (optJSONArray2 != null && optJSONArray2.length() > 0) {
                        polaczAdresy(optJSONArray2);
                    }
                }
                zapiszKonto();
                this.m.koniec(true);
            } else {
                if (z2) {
                    zapiszKonto();
                }
                z = z2;
            }
            if (!this.st.equals("ok")) {
                this.kamera = false;
            }
        }
        if (z) {
            obudz();
            this.sl.zmiana();
        }
        Iterator it = arrayList.iterator();
        while (it.hasNext()) {
            this.sl.nowe((JSONObject) it.next());
        }
    }

    private void obudz() {
        synchronized (this.budzik) {
            this.jestCoWyslac = true;
            this.budzik.notifyAll();
        }
    }

    /* JADX INFO: Access modifiers changed from: private */
    public void odbieraj(int nr) {
        while (this.dziala && nr == this.pokolenie) {
            try {
                this.przerwano = false;
                String str;
                synchronized (this) {
                    str = "/t/sync?act=" + URLEncoder.encode(this.akcja.optString("id"), "UTF-8") + "&n=" + this.n + "&rv=" + this.rv + "&pv=" + this.pv + "&fg=" + (this.naEkranie ? 1 : 0);
                }
                if (!this.polaczony) {
                    zadanie("GET", "/t/ping", null, null, 9000);
                    if (!this.dziala || nr != this.pokolenie) return;
                    lacze(true, "");
                    this.nieudane = 0;
                }
                // sztab odpowiada najpóźniej co 45 s, nawet gdy nic się nie dzieje
                Odp odp = zadanie("GET", str, null, null, 60000);
                JSONObject o = new JSONObject(odp.tekst());
                if (odp.kod == 401) {
                    o.put("st", "brak");
                }
                if (!this.dziala || nr != this.pokolenie) {
                    return;
                }
                lacze(true, "");
                this.przerwaSync = 1;
                obsluz(o);
                if (odp.kod == 429 || (!this.st.equals("ok") && !this.st.equals("czeka"))) {
                    drzemka(60000L);
                }
            } catch (Exception e) {
                if (!this.dziala || nr != this.pokolenie) {
                    return;
                }
                if (this.przerwano) {
                    continue;
                }
                lacze(false, opis(e));
                this.nieudane++;
                if (this.nieudane % 3 != 2 || !odszukaj()) {
                    drzemka(this.przerwaSync * 1000);
                    this.przerwaSync = Math.min(30, this.przerwaSync * 2);
                }
            }
        }
    }

    private boolean odszukaj() {
        try {
            JSONArray szukaj = this.otwieracz.szukaj("");
            for (int i = 0; i < szukaj.length(); i++) {
                if (szukaj.getJSONObject(i).optString("p").equals(this.odcisk)) {
                    JSONArray jSONArray = szukaj.getJSONObject(i).getJSONArray("a");
                    JSONArray jSONArray2 = new JSONArray();
                    HashSet hashSet = new HashSet();
                    for (int i2 = 0; i2 < jSONArray.length(); i2++) {
                        if (hashSet.add(jSONArray.getJSONObject(i2).getString("u"))) {
                            jSONArray2.put(new JSONObject().put("url", jSONArray.getJSONObject(i2).getString("u")));
                        }
                    }
                    for (int i3 = 0; i3 < this.adresy.length() && jSONArray2.length() < 8; i3++) {
                        if (hashSet.add(this.adresy.getJSONObject(i3).optString("url"))) {
                            jSONArray2.put(this.adresy.getJSONObject(i3));
                        }
                    }
                    synchronized (this) {
                        this.adresy = jSONArray2;
                        this.ktory = 0;
                    }
                    zapiszKonto();
                    return true;
                }
            }
            return false;
        } catch (Exception e) {
            return false;
        }
    }

    private static double okr(double d, int i) {
        if (Double.isNaN(d) || Double.isInfinite(d)) {
            return 0.0d;
        }
        double skala = Math.pow(10.0d, i);
        return Math.round(d * skala) / skala;
    }

    static String opis(Throwable th) {
        for (Throwable th2 = th; th2 != null; th2 = th2.getCause()) {
            if (th2 instanceof CertificateException) {
                return "Serwer ma inny klucz niż ten z kodu QR. Nie łączę się.";
            }
        }
        return th instanceof Nieudane ? th.getMessage() : th instanceof SocketTimeoutException ? "Sztab nie odpowiada." : th instanceof UnknownHostException ? "Brak internetu albo zły adres sztabu." : ((th instanceof ConnectException) || (th instanceof NoRouteToHostException)) ? "Nie mogę połączyć się ze sztabem. Sprawdź, czy telefon jest w tej samej sieci." : th.getMessage() == null ? "Błąd połączenia." : th.getMessage();
    }

    /**
     * Jedna runda wysyłania. Najpierw idą zdarzenia bez plików i pozycje (SOS na przedzie), dopiero potem jeden plik.
     * Dzięki temu duże zdjęcie przy słabym zasięgu nie zatrzymuje alarmów ani śladu.
     */
    private boolean paczka() throws IOException, JSONException {
        List<String[]> gotowe = new ArrayList<>();
        String[] zPlikiem = null;
        for (String[] w : this.m.zKolejki(200)) {
            if (w[2].length() == 0 || w[3].equals("1")) {
                if (pilne(w[1])) {
                    gotowe.add(0, w);
                } else {
                    gotowe.add(w);
                }
            } else if (zPlikiem == null) {
                zPlikiem = w;
            }
        }
        while (gotowe.size() > Math.min(40, this.partia)) {
            gotowe.remove(gotowe.size() - 1);
        }
        List<String> pozycje = this.partia > 1 ? this.m.pozycje(500) : gotowe.isEmpty() ? this.m.pozycje(1) : new ArrayList<String>();
        if (!gotowe.isEmpty() || !pozycje.isEmpty()) {
            zdarzenia(gotowe, pozycje);
            return true;
        }
        if (zPlikiem == null) {
            return false;
        }
        File plik = plikLokalny(zPlikiem[2]);
        if (plik.exists()) {
            Odp odp = zadanie("POST", "/t/file/" + zPlikiem[2], zPliku(plik), "application/octet-stream", 90000);
            if (odp.kod == 429) {
                throw new IOException("Za dużo plików naraz.");
            }
            if (odp.kod != 200) {
                this.m.blad(zPlikiem[0], new JSONObject(odp.tekst()).optString("err", "Nie udało się wysłać pliku."));
                this.sl.zmiana();
            }
        }
        this.m.plikWyslany(zPlikiem[0], true);
        return true;
    }

    private static boolean pilne(String j) {
        try {
            JSONObject o = new JSONObject(j);
            return o.optString("type").equals("alarm") || obj(o, "p").optString("text").startsWith("SOS:");
        } catch (JSONException e) {
            return false;
        }
    }

    private void zdarzenia(List<String[]> wpisy, List<String> pozycje) throws IOException, JSONException {
        JSONArray ev = new JSONArray();
        JSONArray pos = new JSONArray();
        for (String[] w : wpisy) {
            ev.put(new JSONObject(w[1]));
        }
        for (String p : pozycje) {
            pos.put(new JSONObject(p));
        }
        Odp odp = zadanie("POST", "/t/ev", new JSONObject().put("ev", ev).put("pos", pos).toString().getBytes(UTF), "application/json", 30000);
        if (odp.kod == 400 || odp.kod == 413) {
            // jeden zły wpis nie może zatrzymać całej kolejki: dzielimy paczkę, aż zostanie sam winny
            if (this.partia > 1) {
                this.partia = this.partia > 40 ? 20 : this.partia / 2;
                return;
            }
            this.m.usunPozycje(pozycje.size());
            for (String[] w : wpisy) {
                this.m.blad(w[0], "Sztab odrzucił wpis.");
            }
            this.partia = 40;
            this.sl.zmiana();
            return;
        }
        if (odp.kod != 200) {
            throw new Brak(odp.kod, odp.tekst());
        }
        this.partia = Math.min(40, this.partia * 2);
        JSONObject res = new JSONObject(odp.tekst()).getJSONObject("res");
        boolean ok = false;
        this.m.poczatek();
        try {
            this.m.usunPozycje(pozycje.size());
            for (int i = 0; i < ev.length(); i++) {
                String nr = ev.getJSONObject(i).getString("id");
                String wynik = res.optString(nr, "");
                if (wynik.length() == 0) {
                    this.m.usunZKolejki(nr);
                } else if (wynik.equals("plik")) {
                    this.m.plikWyslany(nr, false);
                } else {
                    this.m.blad(nr, wynik);
                }
            }
            ok = true;
        } finally {
            this.m.koniec(ok);
        }
        if (ev.length() > 0) {
            this.sl.zmiana();
        }
    }

    /** SOS idzie natychmiast osobnym połączeniem, nawet gdy w tle wysyła się duży plik. Sztab rozpoznaje powtórkę po id. */
    private void sosTeraz(final String id, final String j) {
        final int nr = this.pokolenie;
        new Thread(new Runnable() {
            @Override
            public void run() {
                for (int i = 0; i < 40 && Rdzen.this.dziala && nr == Rdzen.this.pokolenie; i++) {
                    try {
                        Odp odp = zadanie("POST", "/t/ev", new JSONObject().put("ev", new JSONArray().put(new JSONObject(j))).put("pos", new JSONArray()).toString().getBytes(UTF), "application/json", 10000);
                        if (odp.kod == 200) {
                            if (new JSONObject(odp.tekst()).getJSONObject("res").optString(id, "").length() == 0) {
                                Rdzen.this.m.usunZKolejki(id);
                                Rdzen.this.sl.zmiana();
                            }
                            return;
                        }
                    } catch (Exception e) {
                        // kolejna próba niżej; wpis i tak czeka w kolejce
                    }
                    try {
                        Thread.sleep(Math.min(10000, 1000 * (i + 1)));
                    } catch (InterruptedException e) {
                        return;
                    }
                }
            }
        }, "gf-sos").start();
    }

    private void polaczAdresy(JSONArray jSONArray) throws JSONException {
        JSONObject optJSONObject = this.adresy.optJSONObject(this.ktory);
        JSONArray jSONArray2 = new JSONArray();
        int i = -1;
        for (int i2 = 0; i2 < jSONArray.length(); i2++) {
            JSONObject jSONObject = jSONArray.getJSONObject(i2);
            if (jSONObject.optString("url").startsWith("https://")) {
                if (optJSONObject != null && jSONObject.optString("url").equals(optJSONObject.optString("url"))) {
                    i = jSONArray2.length();
                }
                jSONArray2.put(jSONObject);
            }
        }
        if (i < 0 && optJSONObject != null) {
            i = jSONArray2.length();
            jSONArray2.put(optJSONObject);
        }
        this.adresy = jSONArray2;
        this.ktory = Math.max(0, i);
    }

    static boolean prywatny(String str) {
        return str.matches("(192\\.168|10\\.\\d+|172\\.(1[6-9]|2\\d|3[01]))\\.\\d+\\.\\d+");
    }

    private void przerwij() {
        final HttpsURLConnection httpsURLConnection = this.czeka;
        if (httpsURLConnection == null) {
            return;
        }
        this.przerwano = true;
        new Thread(new Runnable() { // from class: org.konradszewcctvg.gforce.Rdzen.5
            @Override // java.lang.Runnable
            public void run() {
                httpsURLConnection.disconnect();
            }
        }).start();
    }

    public static JSONArray szukaj(DatagramSocket datagramSocket, Collection<InetAddress> collection) throws IOException {
        JSONArray jSONArray = new JSONArray();
        HashSet hashSet = new HashSet();
        byte[] bytes = "SGF1?\n".getBytes(UTF);
        byte[] bArr = new byte[4096];
        datagramSocket.setBroadcast(true);
        datagramSocket.setSoTimeout(500);
        long currentTimeMillis = 2600 + System.currentTimeMillis();
        int i = 0;
        while (System.currentTimeMillis() < currentTimeMillis) {
            if (i % 2 == 0) {
                Iterator<InetAddress> it = collection.iterator();
                while (it.hasNext()) {
                    try {
                        datagramSocket.send(new DatagramPacket(bytes, bytes.length, it.next(), 5192));
                    } catch (IOException e) {
                    }
                }
            }
            DatagramPacket datagramPacket = new DatagramPacket(bArr, bArr.length);
            try {
                datagramSocket.receive(datagramPacket);
                try {
                    JSONObject jSONObject = new JSONObject(new String(datagramPacket.getData(), 0, datagramPacket.getLength(), UTF));
                    String string = jSONObject.getString("p");
                    if (string.length() >= 40 && hashSet.add(string)) {
                        String str = "https://" + datagramPacket.getAddress().getHostAddress() + ":5191";
                        JSONArray put = new JSONArray().put(new JSONObject().put("u", str));
                        JSONArray jSONArray2 = jSONObject.getJSONArray("a");
                        for (int i2 = 0; i2 < jSONArray2.length(); i2++) {
                            String string2 = jSONArray2.getJSONObject(i2).getString("u");
                            if (string2.startsWith("https://") && !string2.equals(str)) {
                                put.put(new JSONObject().put("u", string2));
                            }
                        }
                        jSONArray.put(new JSONObject().put("n", jSONObject.getString("n")).put("a", put).put("p", string).put("nr", numer(string)));
                    }
                } catch (JSONException e2) {
                }
            } catch (SocketTimeoutException e3) {
            }
            i++;
        }
        return jSONArray;
    }

    private static JSONArray tab(JSONObject jSONObject, String str) {
        JSONArray optJSONArray = jSONObject.optJSONArray(str);
        return optJSONArray != null ? optJSONArray : new JSONArray();
    }

    private static int waga(IOException iOException) {
        for (Throwable th = iOException; th != null; th = th.getCause()) {
            if (th instanceof CertificateException) {
                return 5;
            }
        }
        if (iOException instanceof SSLException) {
            return 4;
        }
        if ((iOException instanceof SocketTimeoutException) || (iOException instanceof NoRouteToHostException)) {
            return 1;
        }
        return iOException instanceof ConnectException ? 2 : 3;
    }

    static byte[] zB64(String str) throws IOException {
        ByteArrayOutputStream byteArrayOutputStream = new ByteArrayOutputStream();
        int i = 0;
        int i2 = 0;
        int i3 = 0;
        while (i < str.length()) {
            int indexOf = ALF.indexOf(str.charAt(i));
            if (indexOf < 0) {
                throw new IOException("To nie jest kod zaproszenia G-FORCE.");
            }
            int i4 = indexOf | (i2 << 6);
            i3 += 6;
            if (i3 >= 8) {
                i3 -= 8;
                byteArrayOutputStream.write((i4 >> i3) & 255);
            }
            i++;
            i2 = i4;
        }
        return byteArrayOutputStream.toByteArray();
    }

    private SSLSocketFactory zOdciskiem() throws IOException {
        return fabryka(this.odcisk);
    }

    static byte[] zPliku(File file) throws IOException {
        FileInputStream fileInputStream = new FileInputStream(file);
        try {
            return czytaj(fileInputStream, MAX_PLIK);
        } finally {
            fileInputStream.close();
        }
    }

    static void zapisz(File file, byte[] bArr) throws IOException {
        File file2 = new File(file.getPath() + "." + Thread.currentThread().getId() + ".tmp");
        FileOutputStream fileOutputStream = new FileOutputStream(file2);
        try {
            fileOutputStream.write(bArr);
            fileOutputStream.close();
            if (!file2.renameTo(file)) {
                throw new IOException("Brak miejsca w telefonie.");
            }
        } catch (Throwable th) {
            fileOutputStream.close();
            throw th;
        }
    }

    private synchronized void zapiszKonto() {
        try {
            this.m.zapisz("konto", new JSONObject().put("klucz", this.klucz).put("id", this.id).put("odcisk", this.odcisk).put("adresy", this.adresy).put("st", this.st).put("ja", this.ja).put("koledzy", this.koledzy).put("zespoly", this.zespoly).put("akcja", this.akcja).put("n", this.n).put("roznica", this.roznica).toString());
        } catch (JSONException e) {
            throw new IllegalStateException(e);
        }
    }

    public static JSONObject zaproszenie(String str) throws IOException {
        String replaceAll = str == null ? "" : str.replaceAll("\\s+", "");
        if (!replaceAll.startsWith("SGF1.")) {
            throw new IOException("To nie jest kod zaproszenia G-FORCE.");
        }
        try {
            JSONObject jSONObject = new JSONObject(new String(zB64(replaceAll.substring(5)), UTF));
            JSONArray jSONArray = jSONObject.getJSONArray("a");
            if (jSONArray.length() == 0 || jSONObject.getString("k").length() < 8) {
                throw new IOException("Kod zaproszenia jest niepełny.");
            }
            for (int i = 0; i < jSONArray.length(); i++) {
                if (!jSONArray.getJSONObject(i).getString("u").startsWith("https://")) {
                    throw new IOException("Kod zaproszenia jest niepoprawny.");
                }
            }
            return jSONObject;
        } catch (JSONException e) {
            throw new IOException("Kod zaproszenia jest niepełny.");
        }
    }

    public synchronized String akcjaId() {
        return this.akcja.optString("id");
    }

    public void dolacz(JSONObject jSONObject, JSONObject jSONObject2, boolean z) throws IOException {
        try {
            JSONArray jSONArray = jSONObject.getJSONArray("a");
            JSONArray jSONArray2 = new JSONArray();
            for (int i = 0; i < jSONArray.length(); i++) {
                jSONArray2.put(new JSONObject().put("url", jSONArray.getJSONObject(i).getString("u")).put("ca", jSONArray.getJSONObject(i).optBoolean("c")));
            }
            this.adresy = jSONArray2;
            this.odcisk = jSONObject.optString("p");
            this.ktory = 0;
            this.klucz = "";
            JSONObject put = new JSONObject().put("code", jSONObject.optString("k"));
            for (String str : new String[]{"call", "name", "rank", "func", "model", "login", "haslo", "org"}) {
                put.put(str, jSONObject2.optString(str));
            }
            Odp zadanie = zadanie("POST", z ? "/t/login" : "/t/join", put.toString().getBytes(UTF), "application/json", 20000);
            JSONObject jSONObject3 = new JSONObject(zadanie.tekst());
            if (zadanie.kod != 200) {
                throw new Brak(zadanie.kod, jSONObject3.optString("err", "Sztab odrzucił zgłoszenie."));
            }
            this.m.wyczysc();
            synchronized (this) {
                this.id = jSONObject3.getString("id");
                this.klucz = jSONObject3.getString("key");
                this.st = "czeka";
                this.pv = 0L;
                this.rv = 0L;
                this.n = 0L;
                this.akcja = new JSONObject();
                this.koledzy = new JSONArray();
                this.zespoly = new JSONArray();
                this.poz.clear();
                this.ja = new JSONObject().put("call", z ? jSONObject2.optString("login") : jSONObject2.optString("call"));
            }
            zapiszKonto();
            this.sl.zmiana();
        } catch (JSONException e) {
            throw new IOException("Sztab odpowiedział w niezrozumiały sposób.");
        }
    }

    public void ekran(boolean z) {
        if (this.naEkranie == z) {
            return;
        }
        this.naEkranie = z;
        if (z) {
            przerwij();
        }
    }

    public boolean kameraWlaczona() {
        return this.kamera;
    }

    public int klatka(byte[] bArr, int i) throws IOException {
        Odp zadanie = zadanie("POST", "/t/cam?r=" + i, bArr, "image/jpeg", 15000);
        if (zadanie.kod != 200) {
            return 0;
        }
        try {
            JSONObject jSONObject = new JSONObject(zadanie.tekst());
            return !jSONObject.optBoolean("on") ? 0 : jSONObject.optBoolean("w") ? 2 : 1;
        } catch (JSONException e) {
            return 1;
        }
    }

    public boolean lacze() {
        return this.polaczony;
    }

    public boolean maKonto() {
        return this.klucz.length() > 0;
    }

    public String mojeId() {
        return this.id;
    }

    public void opusc() {
        stop();
        this.id = "";
        this.klucz = "";
        this.st = "";
        this.kamera = false;
        this.m.wyczysc();
        File[] listFiles = this.pliki.listFiles();
        if (listFiles != null) {
            for (File file : listFiles) {
                file.delete();
            }
        }
    }

    public byte[] plik(String str) throws IOException {
        File plikLokalny = plikLokalny(str);
        if (plikLokalny.exists()) {
            return zPliku(plikLokalny);
        }
        Odp zadanie = zadanie("GET", "/t/file/" + str, null, null, 60000);
        if (zadanie.kod != 200) {
            throw new IOException("Nie ma pliku.");
        }
        zapisz(plikLokalny, zadanie.b);
        return zadanie.b;
    }

    /** Pobiera ze sztabu nowszą aplikację i sprawdza sumę. Podpis i tak sprawdza jeszcze sam Android. */
    public byte[] nowaAplikacja() throws IOException {
        JSONObject a = this.apk;
        if (a.optInt("kod") <= 0) {
            throw new IOException("Sztab nie ma nowszej aplikacji.");
        }
        Odp odp = zadanie("GET", "/t/apk", null, null, 60000);
        if (odp.kod != 200) {
            throw new IOException("Sztab nie wydał aplikacji. Spróbuj za chwilę.");
        }
        try {
            StringBuilder s = new StringBuilder();
            for (byte b : MessageDigest.getInstance("SHA-256").digest(odp.b)) {
                s.append(String.format("%02x", b & 255));
            }
            if (odp.b.length != a.optInt("bajty") || !s.toString().equals(a.optString("sha256"))) {
                throw new IOException("Plik pobrał się z błędem. Spróbuj jeszcze raz.");
            }
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);
        }
        return odp.b;
    }

    public File plikLokalny(String str) throws IOException {
        if (str.matches("[A-Za-z0-9_-]{8,40}")) {
            return new File(this.pliki, str);
        }
        throw new IOException("Zły numer pliku.");
    }

    public void pozycja(double d, double d2, double d3, double d4, double d5, double d6, int i, long j) {
        if (this.st.equals("ok")) {
            try {
                this.m.dodajPozycje(new JSONObject().put("t", this.roznica + j).put("la", okr(d, 6)).put("lo", okr(d2, 6)).put("acc", okr(d3, 1)).put("alt", okr(d4, 0)).put("sp", okr(d5, 1)).put("hd", okr(d6, 0)).put("bat", i).toString());
                obudz();
            } catch (JSONException e) {
            }
        }
    }

    public void siec() {
        this.przerwaSync = 1;
        if (!this.polaczony) {
            przerwij();
        }
        obudz();
    }

    private void znak(boolean odbior) {
        long t = System.nanoTime();
        this.znakNs = t;
        if (odbior) {
            this.odbiorNs = t;
        }
    }

    private boolean pilnowac() {
        return this.dziala && maKonto() && ("ok".equals(this.st) || "czeka".equals(this.st));
    }

    /** Zmiana sieci unieważnia stary długi odbiór; nie usuwa konta, kolejki ani adresów. */
    public synchronized void zmienionoSiec() {
        if (!pilnowac()) return;
        lacze(false, "Zmiana sieci. Sprawdzam połączenie.");
        siec();
    }

    /** Wywoływane co 10 s przez istniejącą usługę działającą w tle. */
    public synchronized void kontrolujLacze() {
        if (!pilnowac()) return;
        boolean zyje = this.odbiorca != null && this.odbiorca.isAlive();
        long teraz = System.nanoTime();
        StraznikPolaczenia.Decyzja d = StraznikPolaczenia.ocen(true, this.polaczony, zyje, (teraz - this.odbiorNs) / 1000000L, (teraz - this.znakNs) / 1000000L);
        if (d == StraznikPolaczenia.Decyzja.WZNOW) {
            zerwane("Wznawiam odbiór.");
        } else if (d == StraznikPolaczenia.Decyzja.ODSWIEZ) {
            zerwane("Sztab nie odpowiada. Ponawiam połączenie.");
        } else if (d == StraznikPolaczenia.Decyzja.SPRAWDZ) {
            sprobuj(this.pokolenie);
        }
        // Martwy wątek można uruchomić ponownie; żywego nie duplikujemy.
        uruchomWatki(this.pokolenie);
    }

    private void zerwane(String powod) {
        lacze(false, powod);
        siec();
    }

    /** Pyta sztab w osobnym wątku tą samą drogą, którą idzie odbiór. Dwie nieudane próby = łącze padło po cichu. */
    private void sprobuj(final int nr) {
        final HttpsURLConnection odbior = this.czeka;
        final String url = this.czekaUrl;
        final boolean zapas = this.czekaZapas;
        if (odbior == null || (this.proba != null && this.proba.isAlive())) return;
        Thread t = new Thread(() -> {
            final long od = System.nanoTime();
            for (int i = 0; i < 2; i++) {
                if (odpowiada(url, zapas)) {
                    znak(false);
                    return;
                }
            }
            synchronized (Rdzen.this) {
                // w międzyczasie odbiór mógł się sam odnowić albo coś nadeszło
                if (nr == this.pokolenie && pilnowac() && this.polaczony && this.czeka == odbior && this.znakNs - od < 0) {
                    zerwane("Sztab nie odpowiada. Ponawiam połączenie.");
                }
            }
        }, "gf-proba");
        this.proba = t;
        t.start();
    }

    private boolean odpowiada(String url, boolean zapas) {
        HttpsURLConnection c = null;
        try {
            c = (HttpsURLConnection) this.otwieracz.otworz(new URL(url + "/t/ping"), zapas);
            if (c == null) return false;
            JSONArray lista = this.adresy;
            boolean ca = false;
            for (int i = 0; i < lista.length(); i++) {
                JSONObject a = lista.optJSONObject(i);
                if (a != null && url.equals(a.optString("url"))) ca = a.optBoolean("ca");
            }
            if (!ca) {
                c.setSSLSocketFactory(zOdciskiem());
                c.setHostnameVerifier(KAZDA);
            }
            c.setInstanceFollowRedirects(false);
            c.setUseCaches(false);
            c.setConnectTimeout(StraznikPolaczenia.PROBA_MS);
            c.setReadTimeout(StraznikPolaczenia.PROBA_MS);
            c.setRequestProperty("Authorization", "Bearer " + this.id + "." + this.klucz);
            if (c.getResponseCode() != 200) return false;
            try (InputStream we = c.getInputStream()) {
                czytaj(we, 65536);
            }
            return true;
        } catch (IOException | RuntimeException e) {
            if (c != null) c.disconnect();
            return false;
        }
    }

    public String sprawdz(JSONObject zapr) {
        StringBuilder sb = new StringBuilder("Telefon: " + this.otwieracz.siec());
        JSONArray adr = zapr != null ? zapr.optJSONArray("a") : this.adresy;
        String odc = zapr != null ? zapr.optString("p") : this.odcisk;
        if (adr == null || adr.length() == 0) {
            return sb + "\nBrak adresu sztabu.";
        }
        for (int i = 0; i < adr.length() && i < 5; i++) {
            String url = adr.optJSONObject(i).optString("u", adr.optJSONObject(i).optString("url"));
            String wynik = "";
            for (int droga = 0; droga < 2 && !wynik.equals("działa"); droga++) {
                HttpsURLConnection c = null;
                try {
                    c = (HttpsURLConnection) this.otwieracz.otworz(new URL(url + "/t/ping"), droga == 1);
                    if (c == null) {
                        break;
                    }
                    c.setSSLSocketFactory(fabryka(odc));
                    c.setHostnameVerifier(KAZDA);
                    c.setConnectTimeout(4000);
                    c.setReadTimeout(7000);
                    c.getResponseCode();
                    wynik = "działa";
                } catch (IOException e) {
                    wynik = etap(e);
                } finally {
                    if (c != null) {
                        c.disconnect();
                    }
                }
            }
            sb.append("\n").append(url.replace("https://", "")).append(": ").append(wynik);
        }
        return sb.toString();
    }

    public JSONObject stan() {
        JSONObject jSONObject;
        String kolejka = this.m.kolejka();
        synchronized (this) {
            try {
                JSONArray jSONArray = new JSONArray();
                Iterator<JSONObject> it = this.poz.values().iterator();
                while (it.hasNext()) {
                    jSONArray.put(it.next());
                }
                JSONObject optJSONObject = this.adresy.length() > 0 ? this.adresy.optJSONObject(this.ktory % this.adresy.length()) : null;
                jSONObject = new JSONObject().put("st", this.st).put("me", this.ja).put("id", this.id).put("act", this.akcja).put("teams", this.zespoly).put("mates", this.koledzy).put("pos", jSONArray).put("n", this.n).put("ofs", this.roznica).put("cam", this.kamera).put("apk", this.apk).put("q", new JSONArray(kolejka)).put("link", new JSONObject().put("ok", this.polaczony).put("err", this.blad).put("last", this.ostatnio).put("adr", optJSONObject == null ? "" : optJSONObject.optString("url")).put("ile", this.adresy.length()).put("straznik", pilnowac()));
            } catch (JSONException e) {
                jSONObject = new JSONObject();
            }
        }
        return jSONObject;
    }

    public String stan0() {
        return this.st;
    }

    private void uruchomWatki(final int nr) {
        if (this.odbiorca == null || !this.odbiorca.isAlive()) {
            this.odbiorca = new Thread(() -> odbieraj(nr), "gf-odbior");
            this.odbiorca.start();
        }
        if (this.nadawca == null || !this.nadawca.isAlive()) {
            this.nadawca = new Thread(() -> nadawaj(nr), "gf-nadawanie");
            this.nadawca.start();
        }
    }

    public synchronized void start() {
        if (!this.dziala && maKonto()) {
            this.dziala = true;
            this.polaczony = false;
            this.znakNs = System.nanoTime();
            this.odbiorNs = this.znakNs;
            this.pv = 0L;
            this.rv = 0L;
            this.pokolenie++;
            this.odbiorca = null;
            this.nadawca = null;
            uruchomWatki(this.pokolenie);
        }
    }

    public synchronized void stop() {
        this.dziala = false;
        this.polaczony = false;
        przerwij();
        obudz();
    }

    public void usunZKolejki(String str) {
        this.m.usunZKolejki(str);
        this.sl.zmiana();
    }

    public String wyslij(String str, String str2, JSONObject jSONObject) {
        String nowyId = nowyId();
        try {
            String j = new JSONObject().put("id", nowyId).put("t", System.currentTimeMillis() + this.roznica).put("type", str).put("to", str2).put("p", jSONObject).toString();
            this.m.doKolejki(nowyId, j, jSONObject.optString("file", ""));
            obudz();
            if (pilne(j) && jSONObject.optString("file", "").length() == 0) {
                sosTeraz(nowyId, j);
            }
            this.sl.zmiana();
            return nowyId;
        } catch (JSONException e) {
            throw new IllegalArgumentException(e);
        }
    }

    Odp zadanie(String str, String str2, byte[] bArr, String str3, int i) throws IOException {
        IOException iOException = null;
        JSONArray jSONArray = this.adresy;
        int i2 = this.ktory;
        boolean startsWith = str2.startsWith("/t/sync");
        if (jSONArray.length() == 0) {
            throw new IOException("Brak adresu sztabu.");
        }
        String str5 = "";
        for (int i3 = 0; i3 < jSONArray.length(); i3++) {
            int length = (i2 + i3) % jSONArray.length();
            JSONObject adres = jSONArray.optJSONObject(length);
            // droga 0: Wi-Fi sztabu, droga 1: zwykła sieć telefonu; drugiej próbujemy tylko wtedy, gdy pierwsza w ogóle się nie połączyła
            for (int droga = 0; droga < 2; droga++) {
                HttpsURLConnection c = (HttpsURLConnection) this.otwieracz.otworz(new URL(adres.optString("url") + str2), droga == 1);
                if (c == null) {
                    break;
                }
                boolean polaczono = false;
                try {
                    if (!adres.optBoolean("ca")) {
                        c.setSSLSocketFactory(zOdciskiem());
                        c.setHostnameVerifier(KAZDA);
                    }
                    c.setInstanceFollowRedirects(false);
                    c.setUseCaches(false);
                    c.setConnectTimeout(jSONArray.length() > 1 ? 5000 : 8000);
                    c.setReadTimeout(i);
                    c.setRequestMethod(str);
                    if (this.klucz.length() > 0) {
                        c.setRequestProperty("Authorization", "Bearer " + this.id + "." + this.klucz);
                    }
                    if (startsWith) {
                        this.czekaUrl = adres.optString("url");
                        this.czekaZapas = droga == 1;
                        this.czeka = c;
                    }
                    if (bArr != null) {
                        c.setDoOutput(true);
                        c.setFixedLengthStreamingMode(bArr.length);
                        c.setRequestProperty("Content-Type", str3);
                    }
                    c.connect();
                    polaczono = true;
                    if (bArr != null) {
                        OutputStream wy = c.getOutputStream();
                        wy.write(bArr);
                        wy.close();
                    }
                    Odp odp = new Odp();
                    odp.kod = c.getResponseCode();
                    odp.typ = c.getContentType();
                    InputStream we = odp.kod < 400 ? c.getInputStream() : c.getErrorStream();
                    odp.b = we == null ? new byte[0] : czytaj(we, str2.startsWith("/t/file") ? MAX_PLIK : 33554432, () -> znak(startsWith));
                    if (we != null) {
                        we.close();
                    }
                    if (odp.kod >= 500 || odp.typ == null || !(odp.typ.startsWith("application/json") || odp.kod == 200)) {
                        throw new IOException("Serwer odpowiedział kodem " + odp.kod + ".");
                    }
                    this.ktory = length;
                    return odp;
                } catch (IOException e) {
                    c.disconnect();
                    if (startsWith && this.przerwano) {
                        throw e;
                    }
                    if (iOException == null || waga(e) > waga(iOException)) {
                        str5 = adres.optString("url").replace("https://", "");
                        iOException = e;
                    }
                    if (polaczono) {
                        break;
                    }
                } finally {
                    if (startsWith) {
                        this.czeka = null;
                    }
                }
            }
        }
        throw new Nieudane(waga(iOException) == 5 ? opis(iOException) : ((iOException instanceof SocketTimeoutException) || (iOException instanceof ConnectException) || (iOException instanceof NoRouteToHostException) || (iOException instanceof SSLException)) ? "Brak połączenia ze sztabem" + powod(iOException) + "." : opis(iOException), iOException);
    }

    public String zapiszPlik(byte[] bArr) throws IOException {
        String nowyId = nowyId();
        zapisz(plikLokalny(nowyId), bArr);
        return nowyId;
    }

    public String zdarzenia(long j) {
        return this.m.zdarzeniaOd(j);
    }
}
