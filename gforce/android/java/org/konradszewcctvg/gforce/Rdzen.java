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
            this.klucz = jSONObject.getString("klucz");
        } catch (JSONException e) {
            this.klucz = "";
        }
    }

    static byte[] czytaj(InputStream inputStream, int i) throws IOException {
        ByteArrayOutputStream byteArrayOutputStream = new ByteArrayOutputStream();
        byte[] bArr = new byte[16384];
        do {
            int read = inputStream.read(bArr);
            if (read <= 0) {
                return byteArrayOutputStream.toByteArray();
            }
            byteArrayOutputStream.write(bArr, 0, read);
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

    private void lacze(boolean z, String str) {
        boolean z2 = (this.polaczony == z && this.blad.equals(str)) ? false : true;
        this.polaczony = z;
        this.blad = str;
        if (z) {
            this.ostatnio = System.currentTimeMillis();
        }
        if (z2) {
            this.sl.zmiana();
        }
    }

    /* JADX INFO: Access modifiers changed from: private */
    public void nadawaj(int i) {
        int i2 = 2;
        while (this.dziala && i == this.pokolenie) {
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
            if (this.dziala && i == this.pokolenie && this.st.equals("ok")) {
                while (this.dziala && i == this.pokolenie && paczka()) {
                    try {
                        i2 = 2;
                    } catch (Exception e2) {
                        try {
                            Thread.sleep(i2 * 1000);
                            i2 = Math.min(5, i2 * 2);
                            synchronized (this.budzik) {
                                this.jestCoWyslac = true;
                            }
                        } catch (InterruptedException e3) {
                            return;
                        }
                    }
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
    public void odbieraj(int i) {
        String str;
        Odp zadanie;
        JSONObject jSONObject;
        while (this.dziala && i == this.pokolenie) {
            try {
                this.przerwano = false;
                synchronized (this) {
                    str = "/t/sync?act=" + URLEncoder.encode(this.akcja.optString("id"), "UTF-8") + "&n=" + this.n + "&rv=" + this.rv + "&pv=" + this.pv + "&fg=" + (this.naEkranie ? 1 : 0);
                }
                if (!this.polaczony) {
                    zadanie("GET", "/t/ping", null, null, 9000);
                    lacze(true, "");
                    this.nieudane = 0;
                }
                zadanie = zadanie("GET", str, null, null, 75000);
                jSONObject = new JSONObject(zadanie.tekst());
                if (zadanie.kod == 401) {
                    jSONObject.put("st", "brak");
                }
            } catch (Exception e) {
                if (!this.dziala || i != this.pokolenie) {
                    return;
                }
                if (!this.przerwano) {
                    lacze(false, opis(e));
                    int i2 = this.nieudane + 1;
                    this.nieudane = i2;
                    if (i2 % 3 != 2 || !odszukaj()) {
                        drzemka(this.przerwaSync * 1000);
                        this.przerwaSync = Math.min(30, this.przerwaSync * 2);
                    }
                }
            }
            if (!this.dziala || i != this.pokolenie) {
                return;
            }
            lacze(true, "");
            this.przerwaSync = 1;
            obsluz(jSONObject);
            if (zadanie.kod == 429 || (!this.st.equals("ok") && !this.st.equals("czeka"))) {
                drzemka(60000L);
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
        return Math.round(d * r0) / Math.pow(10.0d, i);
    }

    static String opis(Throwable th) {
        for (Throwable th2 = th; th2 != null; th2 = th2.getCause()) {
            if (th2 instanceof CertificateException) {
                return "Serwer ma inny klucz niż ten z kodu QR. Nie łączę się.";
            }
        }
        return th instanceof Nieudane ? th.getMessage() : th instanceof SocketTimeoutException ? "Sztab nie odpowiada." : th instanceof UnknownHostException ? "Brak internetu albo zły adres sztabu." : ((th instanceof ConnectException) || (th instanceof NoRouteToHostException)) ? "Nie mogę połączyć się ze sztabem. Sprawdź, czy telefon jest w tej samej sieci." : th.getMessage() == null ? "Błąd połączenia." : th.getMessage();
    }

    private boolean paczka() throws IOException, JSONException {
        List<String[]> zKolejki = this.m.zKolejki(40);
        List<String> pozycje = this.m.pozycje(500);
        if (zKolejki.isEmpty() && pozycje.isEmpty()) {
            return false;
        }
        JSONArray jSONArray = new JSONArray();
        JSONArray jSONArray2 = new JSONArray();
        for (String[] strArr : zKolejki) {
            if (strArr[2].length() > 0 && !strArr[3].equals("1")) {
                File plikLokalny = plikLokalny(strArr[2]);
                if (plikLokalny.exists()) {
                    Odp zadanie = zadanie("POST", "/t/file/" + strArr[2], zPliku(plikLokalny), "application/octet-stream", 90000);
                    if (zadanie.kod == 429) {
                        throw new IOException("Za dużo plików naraz.");
                    }
                    if (zadanie.kod != 200) {
                        this.m.blad(strArr[0], new JSONObject(zadanie.tekst()).optString("err", "Nie udało się wysłać pliku."));
                        this.sl.zmiana();
                    }
                }
                this.m.plikWyslany(strArr[0], true);
            }
            jSONArray.put(new JSONObject(strArr[1]));
        }
        Iterator<String> it = pozycje.iterator();
        while (it.hasNext()) {
            jSONArray2.put(new JSONObject(it.next()));
        }
        if (jSONArray.length() == 0 && jSONArray2.length() == 0) {
            return true;
        }
        Odp zadanie2 = zadanie("POST", "/t/ev", new JSONObject().put("ev", jSONArray).put("pos", jSONArray2).toString().getBytes(UTF), "application/json", 30000);
        if (zadanie2.kod != 200) {
            throw new Brak(zadanie2.kod, zadanie2.tekst());
        }
        JSONObject jSONObject = new JSONObject(zadanie2.tekst()).getJSONObject("res");
        this.m.poczatek();
        try {
            this.m.usunPozycje(pozycje.size());
            for (int i = 0; i < jSONArray.length(); i++) {
                String string = jSONArray.getJSONObject(i).getString("id");
                String optString = jSONObject.optString(string, "");
                if (optString.length() == 0) {
                    this.m.usunZKolejki(string);
                } else if (optString.equals("plik")) {
                    this.m.plikWyslany(string, false);
                } else {
                    this.m.blad(string, optString);
                }
            }
            this.m.koniec(true);
            if (jSONArray.length() > 0) {
                this.sl.zmiana();
            }
            return true;
        } catch (Throwable th) {
            this.m.koniec(false);
            throw th;
        }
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
            this.m.zapisz("konto", new JSONObject().put("klucz", this.klucz).put("id", this.id).put("odcisk", this.odcisk).put("adresy", this.adresy).put("st", this.st).put("ja", this.ja).put("koledzy", this.koledzy).put("zespoly", this.zespoly).put("akcja", this.akcja).put("n", this.n).toString());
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

    /* JADX WARN: Removed duplicated region for block: B:30:0x00f0 A[LOOP:1: B:15:0x0077->B:30:0x00f0, LOOP_END] */
    /*
        Code decompiled incorrectly, please refer to instructions dump.
    */
    public String sprawdz(JSONObject jSONObject) {
        String str;
        IOException e;
        Throwable th;
        HttpsURLConnection httpsURLConnection;
        StringBuilder sb = new StringBuilder("Telefon: " + this.otwieracz.siec());
        JSONArray optJSONArray = jSONObject != null ? jSONObject.optJSONArray("a") : this.adresy;
        String optString = jSONObject != null ? jSONObject.optString("p") : this.odcisk;
        if (optJSONArray == null || optJSONArray.length() == 0) {
            return ((Object) sb) + "\nBrak adresu sztabu.";
        }
        for (int i = 0; i < optJSONArray.length() && i < 5; i++) {
            String optString2 = optJSONArray.optJSONObject(i).optString("u", optJSONArray.optJSONObject(i).optString("url"));
            String str2 = "";
            int i2 = 0;
            while (true) {
                if (i2 >= 2) {
                    break;
                }
                HttpsURLConnection httpsURLConnection2 = null;
                try {
                    try {
                        httpsURLConnection = (HttpsURLConnection) this.otwieracz.otworz(new URL(optString2 + "/t/ping"), i2 == 1);
                    } catch (Throwable th2) {
                        th = th2;
                    }
                } catch (IOException e2) {
                    e = e2;
                }
                if (httpsURLConnection != null) {
                    try {
                        httpsURLConnection.setSSLSocketFactory(fabryka(optString));
                        httpsURLConnection.setHostnameVerifier(KAZDA);
                        httpsURLConnection.setConnectTimeout(4000);
                        httpsURLConnection.setReadTimeout(7000);
                        httpsURLConnection.getResponseCode();
                        if (httpsURLConnection != null) {
                            httpsURLConnection.disconnect();
                            str = "działa";
                        } else {
                            str = "działa";
                        }
                    } catch (IOException e3) {
                        e = e3;
                        httpsURLConnection2 = httpsURLConnection;
                        str = etap(e);
                        if (httpsURLConnection2 != null) {
                            httpsURLConnection2.disconnect();
                        }
                        if (str.equals("działa")) {
                            sb.append("\n").append(optString2.replace("https://", "")).append(": ").append(str);
                        }
                    } catch (Throwable th3) {
                        th = th3;
                        httpsURLConnection2 = httpsURLConnection;
                        if (httpsURLConnection2 == null) {
                            throw th;
                        }
                        httpsURLConnection2.disconnect();
                        throw th;
                    }
                    if (str.equals("działa")) {
                        i2++;
                        str2 = str;
                    }
                } else if (httpsURLConnection != null) {
                    httpsURLConnection.disconnect();
                    str = str2;
                }
            }
            str = str2;
            sb.append("\n").append(optString2.replace("https://", "")).append(": ").append(str);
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
                jSONObject = new JSONObject().put("st", this.st).put("me", this.ja).put("id", this.id).put("act", this.akcja).put("teams", this.zespoly).put("mates", this.koledzy).put("pos", jSONArray).put("n", this.n).put("ofs", this.roznica).put("cam", this.kamera).put("q", new JSONArray(kolejka)).put("link", new JSONObject().put("ok", this.polaczony).put("err", this.blad).put("last", this.ostatnio).put("adr", optJSONObject == null ? "" : optJSONObject.optString("url")).put("ile", this.adresy.length()));
            } catch (JSONException e) {
                jSONObject = new JSONObject();
            }
        }
        return jSONObject;
    }

    public String stan0() {
        return this.st;
    }

    public synchronized void start() {
        if (!this.dziala && maKonto()) {
            this.dziala = true;
            this.pv = 0L;
            this.rv = 0L;
            final int i = this.pokolenie + 1;
            this.pokolenie = i;
            new Thread(new Runnable() { // from class: org.konradszewcctvg.gforce.Rdzen.3
                @Override // java.lang.Runnable
                public void run() {
                    Rdzen.this.odbieraj(i);
                }
            }, "gf-odbior").start();
            new Thread(new Runnable() { // from class: org.konradszewcctvg.gforce.Rdzen.4
                @Override // java.lang.Runnable
                public void run() {
                    Rdzen.this.nadawaj(i);
                }
            }, "gf-nadawanie").start();
        }
    }

    public void stop() {
        this.dziala = false;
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
            this.m.doKolejki(nowyId, new JSONObject().put("id", nowyId).put("t", System.currentTimeMillis() + this.roznica).put("type", str).put("to", str2).put("p", jSONObject).toString(), jSONObject.optString("file", ""));
            obudz();
            this.sl.zmiana();
            return nowyId;
        } catch (JSONException e) {
            throw new IllegalArgumentException(e);
        }
    }

    Odp zadanie(String str, String str2, byte[] bArr, String str3, int i) throws IOException {
        String str4;
        byte[] czytaj;
        IOException iOException = null;
        JSONArray jSONArray = this.adresy;
        int i2 = this.ktory;
        boolean startsWith = str2.startsWith("/t/sync");
        if (jSONArray.length() == 0) {
            throw new IOException("Brak adresu sztabu.");
        }
        int i3 = 0;
        String str5 = "";
        while (i3 < jSONArray.length()) {
            int i4 = 0;
            String str6 = str5;
            while (true) {
                if (i4 >= 2) {
                    str4 = str6;
                    break;
                }
                int length = (i2 + i3) % jSONArray.length();
                JSONObject optJSONObject = jSONArray.optJSONObject(length);
                HttpsURLConnection httpsURLConnection = (HttpsURLConnection) this.otwieracz.otworz(new URL(optJSONObject.optString("url") + str2), i4 == 1);
                if (httpsURLConnection == null) {
                    str4 = str6;
                    break;
                }
                try {
                    if (!optJSONObject.optBoolean("ca")) {
                        httpsURLConnection.setSSLSocketFactory(zOdciskiem());
                        httpsURLConnection.setHostnameVerifier(KAZDA);
                    }
                    httpsURLConnection.setInstanceFollowRedirects(false);
                    httpsURLConnection.setUseCaches(false);
                    httpsURLConnection.setConnectTimeout(jSONArray.length() > 1 ? 5000 : 8000);
                    httpsURLConnection.setReadTimeout(i);
                    httpsURLConnection.setRequestMethod(str);
                    if (this.klucz.length() > 0) {
                        httpsURLConnection.setRequestProperty("Authorization", "Bearer " + this.id + "." + this.klucz);
                    }
                    if (startsWith) {
                        this.czeka = httpsURLConnection;
                    }
                    if (bArr != null) {
                        httpsURLConnection.setDoOutput(true);
                        httpsURLConnection.setFixedLengthStreamingMode(bArr.length);
                        httpsURLConnection.setRequestProperty("Content-Type", str3);
                    }
                    httpsURLConnection.connect();
                    if (bArr != null) {
                        OutputStream outputStream = httpsURLConnection.getOutputStream();
                        outputStream.write(bArr);
                        outputStream.close();
                    }
                    Odp odp = new Odp();
                    odp.kod = httpsURLConnection.getResponseCode();
                    odp.typ = httpsURLConnection.getContentType();
                    InputStream inputStream = odp.kod < 400 ? httpsURLConnection.getInputStream() : httpsURLConnection.getErrorStream();
                    if (inputStream == null) {
                        czytaj = new byte[0];
                    } else {
                        czytaj = czytaj(inputStream, str2.startsWith("/t/file") ? MAX_PLIK : 33554432);
                    }
                    odp.b = czytaj;
                    if (inputStream != null) {
                        inputStream.close();
                    }
                    if (odp.kod >= 500 || odp.typ == null || !(odp.typ.startsWith("application/json") || odp.kod == 200)) {
                        throw new IOException("Serwer odpowiedział kodem " + odp.kod + ".");
                    }
                    this.ktory = length;
                    if (startsWith) {
                        this.czeka = null;
                    }
                    return odp;
                } catch (IOException e) {
                    try {
                        httpsURLConnection.disconnect();
                        if (startsWith && this.przerwano) {
                            throw e;
                        }
                        if (iOException == null || waga(e) > waga(iOException)) {
                            str4 = optJSONObject.optString("url").replace("https://", "");
                            iOException = e;
                        } else {
                            str4 = str6;
                        }
                        if (0 != 0) {
                            if (startsWith) {
                                this.czeka = null;
                            }
                            i3++;
                            str5 = str4;
                        } else {
                            if (startsWith) {
                                this.czeka = null;
                            }
                            i4++;
                            str6 = str4;
                        }
                    } catch (Throwable th) {
                        if (startsWith) {
                            this.czeka = null;
                        }
                        throw th;
                    }
                }
            }
        }
        throw new Nieudane(waga(iOException) == 5 ? opis(iOException) : ((iOException instanceof SocketTimeoutException) || (iOException instanceof ConnectException) || (iOException instanceof NoRouteToHostException) || (iOException instanceof SSLException)) ? "Brak połączenia ze sztabem. " + str5 + ": " + etap(iOException) + "." : opis(iOException), iOException);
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
