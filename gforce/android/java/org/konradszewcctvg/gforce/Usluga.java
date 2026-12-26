package org.konradszewcctvg.gforce;

import android.app.Notification;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.location.Location;
import android.location.LocationListener;
import android.location.LocationManager;
import android.media.AudioAttributes;
import android.media.Ringtone;
import android.media.RingtoneManager;
import android.net.ConnectivityManager;
import android.net.LinkAddress;
import android.net.LinkProperties;
import android.net.Network;
import android.net.NetworkCapabilities;
import android.net.NetworkRequest;
import android.net.Uri;
import android.os.BatteryManager;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;
import android.os.PowerManager;
import android.os.Vibrator;
import android.speech.tts.TextToSpeech;
import java.io.File;
import java.io.IOException;
import java.net.DatagramSocket;
import java.net.Inet4Address;
import java.net.InetAddress;
import java.net.InterfaceAddress;
import java.net.NetworkInterface;
import java.net.URL;
import java.net.URLConnection;
import java.util.Collections;
import java.util.HashSet;
import java.util.Iterator;
import java.util.Locale;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;
import org.konradszewcctvg.gforce.Rdzen;

/* loaded from: classes2.dex */
public final class Usluga extends Service implements Rdzen.Sluchacz, LocationListener {
    static final String CZYTAJ = "czytaj";
    static final String PRZYJMIJ = "przyjmij";
    private static final int STALY = 201326592;
    static final String START = "start";
    static volatile Ekran ekran;
    static volatile Usluga ja;
    private static Rdzen rdzen;
    private static volatile Network wifi;
    private PowerManager.WakeLock budz;
    private boolean gps;
    private long namiarDo;
    Obraz obraz;
    private long ostGps;
    private Location ostWysl;
    private long ostWyslana;
    volatile Location poz;
    private ConnectivityManager.NetworkCallback siec;
    private ConnectivityManager.NetworkCallback siecWifi;
    private boolean sosCzeka;
    private Ringtone syrena;
    private TextToSpeech tts;
    private String ttsCzeka;
    private boolean ttsGotowy;
    private SharedPreferences ust;
    private Intent zgodaEkranu;
    private final Handler h = new Handler(Looper.getMainLooper());
    private final Runnable kontrolaLacza = new Runnable() {
        @Override public void run() {
            if (Usluga.ja != Usluga.this) return;
            rdzen(Usluga.this).kontrolujLacze();
            odswiezLacze();
            h.postDelayed(this, StraznikPolaczenia.OKRES_MS);
        }
    };
    private final Runnable zmianaSieci = () -> {
        if (Usluga.ja == Usluga.this) rdzen(Usluga.this).zmienionoSiec();
    };

    private void zaplanujZmianeSieci() {
        h.removeCallbacks(zmianaSieci);
        h.postDelayed(zmianaSieci, 1500L);
    }

    private String opisLacza = "";
    private int rodzaj = -1;
    private boolean gpsTlo = true;

    interface Ekran {
        void nowe(JSONObject jSONObject);

        void pozycja();

        void zmiana();
    }

    private void doslijSos(Location location) {
        if (this.sosCzeka) {
            this.sosCzeka = false;
            if (System.currentTimeMillis() <= this.namiarDo) {
                try {
                    rdzen(this).wyslij("msg", "ALL", new JSONObject().put("text", "SOS: moja pozycja").put("la", location.getLatitude()).put("lo", location.getLongitude()));
                } catch (JSONException e) {
                    throw new IllegalStateException(e);
                }
            }
        }
    }

    private static boolean goPro(Context context, Network network) {
        LinkProperties linkProperties = ((ConnectivityManager) context.getSystemService("connectivity")).getLinkProperties(network);
        if (linkProperties != null) {
            Iterator<LinkAddress> it = linkProperties.getLinkAddresses().iterator();
            while (it.hasNext()) {
                if (it.next().getAddress().getHostAddress().startsWith("10.5.5.")) {
                    return true;
                }
            }
        }
        return false;
    }

    private Notification lacze() {
        Rdzen rdzen2 = rdzen(this);
        String stan0 = rdzen2.stan0();
        String str = stan0.equals("czeka") ? "Konto czeka na akceptację sztabu" : (stan0.equals("off") || stan0.equals("brak")) ? "Sztab odebrał dostęp" : rdzen2.lacze() ? "Połączony ze sztabem" : "Brak łączności. Meldunki czekają w telefonie.";
        String str2 = (wAkcji() ? !this.ust.getBoolean("lok", true) ? "W operacji, bez pozycji" : this.gpsTlo ? "W operacji, podaje pozycję" : "Otwórz aplikację, aby podawać pozycję" : "Lobby, bez pozycji") + (this.obraz == null ? "" : ", sztab widzi obraz");
        this.opisLacza = str + str2;
        Notification.Builder addAction = Nowe.powiadomienie(this, "lacze").setSmallIcon(R.drawable.znak).setColor(-7693266).setContentTitle("Strażnik połączenia: " + str).setContentText(str2).setOngoing(true).setOnlyAlertOnce(true).setShowWhen(false).setContentIntent(otworz(null, 0)).addAction(0, "Skróty", otworz("skroty", 2)).addAction(0, "Rozkazy", otworz("rozkazy", 3));
        Nowe.odrazu(addAction);
        return addAction.build();
    }

    private LocationManager lok() {
        return (LocationManager) getSystemService("location");
    }

    private void naWierzch() {
        int podstawa = (this.gps ? 8 : 0) | Nowe.podstawa() | (this.obraz == null ? 0 : this.obraz.rodzaj.equals("ekran") ? 32 : (!this.obraz.rodzaj.equals("aparat") || Build.VERSION.SDK_INT < 30) ? 0 : 64);
        if (podstawa == this.rodzaj) {
            return;
        }
        if (Nowe.naWierzchu(this, lacze(), podstawa)) {
            this.rodzaj = podstawa;
            this.gpsTlo = true;
            return;
        }
        this.gpsTlo = this.gps ? false : true;
        if (this.rodzaj < 0) {
            if (Nowe.naWierzchu(this, lacze(), Nowe.podstawa())) {
                this.rodzaj = Nowe.podstawa();
            } else {
                stopSelf();
            }
        }
    }

    private PendingIntent otworz(String str, int i) {
        Intent flags = new Intent(this, (Class<?>) Glowna.class).setFlags(805306368);
        if (str != null) {
            flags.putExtra("otworz", str);
        }
        return PendingIntent.getActivity(this, i, flags, STALY);
    }

    private NotificationManager pow() {
        return (NotificationManager) getSystemService("notification");
    }

    private void powiadom(String str, String str2, String str3, String str4, String str5, String str6, String str7, boolean z) {
        Notification.Builder contentIntent = Nowe.powiadomienie(this, str2).setSmallIcon(R.drawable.znak).setColor(z ? -1754827 : -7693266).setContentTitle(str3).setContentText(str4).setStyle(new Notification.BigTextStyle().bigText(str4)).setAutoCancel(true).setCategory(z ? "alarm" : "msg").setVisibility(0).setContentIntent(otworz(str5, str.hashCode()));
        if (str6 != null) {
            contentIntent.addAction(0, "Przyjmuję", PendingIntent.getService(this, str6.hashCode(), new Intent(this, (Class<?>) Usluga.class).setAction(PRZYJMIJ).putExtra("ref", str6), STALY));
            contentIntent.addAction(0, "Odczytaj", PendingIntent.getService(this, str6.hashCode() + 1, new Intent(this, (Class<?>) Usluga.class).setAction(CZYTAJ).putExtra("tekst", str7), STALY));
        }
        if (z && ekran == null) {
            contentIntent.setFullScreenIntent(otworz(str5, str.hashCode() + 7), true);
        }
        pow().notify(str.hashCode(), contentIntent.build());
    }

    static synchronized Rdzen rdzen(Context context) {
        Rdzen rdzen2;
        synchronized (Usluga.class) {
            synchronized (Usluga.class) {
                if (rdzen == null) {
                    final Context applicationContext = context.getApplicationContext();
                    rdzen = new Rdzen(new Baza(applicationContext), new File(applicationContext.getFilesDir(), "pliki"), new Rdzen.Sluchacz() { // from class: org.konradszewcctvg.gforce.Usluga.1
                        @Override // org.konradszewcctvg.gforce.Rdzen.Sluchacz
                        public void nowe(JSONObject jSONObject) {
                            Usluga usluga = Usluga.ja;
                            if (usluga != null) {
                                usluga.nowe(jSONObject);
                            }
                        }

                        @Override // org.konradszewcctvg.gforce.Rdzen.Sluchacz
                        public void zmiana() {
                            Usluga usluga = Usluga.ja;
                            if (usluga != null) {
                                usluga.zmiana();
                                return;
                            }
                            Ekran ekran2 = Usluga.ekran;
                            if (ekran2 != null) {
                                ekran2.zmiana();
                            }
                        }
                    });
                    rdzen.otwieracz = new Rdzen.Otwieracz() { // from class: org.konradszewcctvg.gforce.Usluga.2
                        @Override // org.konradszewcctvg.gforce.Rdzen.Otwieracz
                        public URLConnection otworz(URL url, boolean z) throws IOException {
                            Network siecWifi = (!Rdzen.prywatny(url.getHost()) || Usluga.vpn(applicationContext)) ? null : Usluga.siecWifi(applicationContext);
                            if (!z) {
                                return siecWifi != null ? siecWifi.openConnection(url) : url.openConnection();
                            }
                            if (siecWifi != null) {
                                return url.openConnection();
                            }
                            return null;
                        }

                        @Override // org.konradszewcctvg.gforce.Rdzen.Otwieracz
                        public String siec() {
                            StringBuilder sb = new StringBuilder();
                            try {
                                Iterator it = Collections.list(NetworkInterface.getNetworkInterfaces()).iterator();
                                while (it.hasNext()) {
                                    NetworkInterface networkInterface = (NetworkInterface) it.next();
                                    if (networkInterface.isUp() && !networkInterface.isLoopback()) {
                                        for (InterfaceAddress interfaceAddress : networkInterface.getInterfaceAddresses()) {
                                            if (interfaceAddress.getAddress() instanceof Inet4Address) {
                                                sb.append(sb.length() > 0 ? ", " : "").append(interfaceAddress.getAddress().getHostAddress()).append(networkInterface.getName().startsWith("wlan") ? " (Wi-Fi)" : (networkInterface.getName().startsWith("rmnet") || networkInterface.getName().startsWith("ccmni")) ? " (komórkowa)" : networkInterface.getName().startsWith("tun") ? " (VPN)" : " (" + networkInterface.getName() + ")");
                                            }
                                        }
                                    }
                                }
                            } catch (IOException e) {
                            }
                            if (sb.length() == 0) {
                                return "bez sieci";
                            }
                            return ((Object) sb) + (Usluga.siecWifi(applicationContext) == null ? ", bez Wi-Fi" : "");
                        }

                        @Override // org.konradszewcctvg.gforce.Rdzen.Otwieracz
                        public JSONArray szukaj(String str) throws IOException {
                            return Usluga.szukajSztabu(applicationContext, str);
                        }
                    };
                }
                rdzen2 = rdzen;
            }
            return rdzen2;
        }
    }

    static Network siecWifi(Context context) {
        if (wifi != null && !goPro(context, wifi)) {
            return wifi;
        }
        ConnectivityManager connectivityManager = (ConnectivityManager) context.getSystemService("connectivity");
        for (Network network : connectivityManager.getAllNetworks()) {
            NetworkCapabilities networkCapabilities = connectivityManager.getNetworkCapabilities(network);
            if (networkCapabilities != null && networkCapabilities.hasTransport(1) && !goPro(context, network)) {
                return network;
            }
        }
        return null;
    }

    private void syrena() {
        cisza();
        this.syrena = RingtoneManager.getRingtone(this, RingtoneManager.getDefaultUri(4));
        if (this.syrena != null) {
            this.syrena.setAudioAttributes(new AudioAttributes.Builder().setUsage(4).build());
            this.syrena.play();
        }
        Nowe.wibruj((Vibrator) getSystemService("vibrator"), new long[]{0, 800, 300, 800, 300, 800, 300, 800});
        final Ringtone ringtone = this.syrena;
        this.h.postDelayed(new Runnable() { // from class: org.konradszewcctvg.gforce.Usluga.7
            @Override // java.lang.Runnable
            public void run() {
                if (ringtone == null || ringtone != Usluga.this.syrena) {
                    return;
                }
                Usluga.this.cisza();
            }
        }, 45000L);
    }

    static JSONArray szukajSztabu(Context context, String str) throws IOException {
        Network wifi = siecWifi(context);
        JSONArray wynik = new JSONArray();
        for (int droga = wifi == null ? 1 : 0; droga < 2 && wynik.length() == 0; droga++) {
            DatagramSocket gniazdo = new DatagramSocket();
            try {
                if (droga == 0) {
                    try {
                        wifi.bindSocket(gniazdo);
                    } catch (IOException e) {
                        // Wi-Fi właśnie zniknęło: szukamy zwykłą drogą
                    }
                }
                HashSet<InetAddress> cele = new HashSet<>();
                if (str.length() > 0) {
                    cele.add(InetAddress.getByName(str.replace("https://", "").split("[:/]")[0]));
                } else {
                    cele.add(InetAddress.getByName("255.255.255.255"));
                    for (NetworkInterface karta : Collections.list(NetworkInterface.getNetworkInterfaces())) {
                        if (karta.isUp()) {
                            for (InterfaceAddress a : karta.getInterfaceAddresses()) {
                                if (a.getBroadcast() != null) {
                                    cele.add(a.getBroadcast());
                                }
                            }
                        }
                    }
                }
                wynik = Rdzen.szukaj(gniazdo, cele);
            } finally {
                gniazdo.close();
            }
        }
        return wynik;
    }

    static void uruchom(Context context) {
        if (rdzen(context).maKonto()) {
            Nowe.uruchom(context, new Intent(context, (Class<?>) Usluga.class).setAction(START));
        }
    }

    static SharedPreferences ustawienia(Context context) {
        return context.getSharedPreferences("ustawienia", 0);
    }

    public static boolean vpn(Context context) {
        ConnectivityManager connectivityManager = (ConnectivityManager) context.getSystemService("connectivity");
        for (Network network : connectivityManager.getAllNetworks()) {
            NetworkCapabilities networkCapabilities = connectivityManager.getNetworkCapabilities(network);
            if (networkCapabilities != null && networkCapabilities.hasTransport(4)) {
                return true;
            }
        }
        return false;
    }

    static void wylacz(Context context) {
        context.stopService(new Intent(context, (Class<?>) Usluga.class));
    }

    int bateria() {
        int procent = ((BatteryManager) getSystemService("batterymanager")).getIntProperty(4);
        return procent < 0 || procent > 100 ? -1 : procent; // część telefonów nie podaje stanu
    }

    void cisza() {
        if (this.syrena != null) {
            this.syrena.stop();
        }
        this.syrena = null;
        if (this.tts != null) {
            this.tts.stop();
        }
    }

    void ekran(Intent intent) {
        this.zgodaEkranu = intent;
        kamera("ekran");
    }

    void kamera(String str) {
        Zrodlo zrodlo;
        boolean z = this.obraz != null;
        if (z) {
            Obraz obraz = this.obraz;
            this.obraz = null;
            obraz.stop();
        }
        if (str.equals("aparat")) {
            zrodlo = new ZAparat(this);
        } else if (str.equals("gopro") && Build.VERSION.SDK_INT >= 29) {
            zrodlo = new ZGoPro(this, new Runnable() { // from class: org.konradszewcctvg.gforce.Usluga.9
                @Override // java.lang.Runnable
                public void run() {
                    Usluga.this.zmiana();
                }
            });
        } else if (!str.equals("ekran") || this.zgodaEkranu == null) {
            zrodlo = null;
        } else {
            zrodlo = new ZEkran(this, this.zgodaEkranu, new Runnable() { // from class: org.konradszewcctvg.gforce.Usluga.10
                @Override // java.lang.Runnable
                public void run() {
                    Obraz obraz2 = Usluga.this.obraz;
                    if (obraz2 == null || !obraz2.rodzaj.equals("ekran")) {
                        return;
                    }
                    Usluga.this.kamera("");
                }
            });
            this.zgodaEkranu = null;
        }
        try {
            if (zrodlo != null) {
                this.obraz = new Obraz(this, rdzen(this), str, zrodlo);
                naWierzch();
                rdzen(this).wyslij("cam", "HQ", new JSONObject().put("on", true).put("src", str));
                this.obraz.start();
            } else if (z) {
                rdzen(this).wyslij("cam", "HQ", new JSONObject().put("on", false));
                naWierzch();
            }
            odswiezLacze();
            Ekran ekran2 = ekran;
            if (ekran2 != null) {
                ekran2.zmiana();
            }
        } catch (JSONException e) {
            throw new IllegalStateException(e);
        }
    }

    void lokalizacja() {
        boolean z = maZgode("android.permission.ACCESS_FINE_LOCATION") && (wAkcji() || System.currentTimeMillis() < this.namiarDo);
        if (this.gps && !z) {
            lok().removeUpdates(this);
            this.gps = false;
            this.poz = null;
            naWierzch();
        }
        if (!this.gps && z) {
            for (String str : new String[]{"gps", "network"}) {
                try {
                    if (lok().getAllProviders().contains(str)) {
                        lok().requestLocationUpdates(str, 3000L, 0.0f, this, Looper.getMainLooper());
                        this.gps = true;
                    }
                } catch (RuntimeException e) {
                }
            }
            naWierzch();
        } else if (this.gps && !this.gpsTlo) {
            naWierzch();
        }
        odswiezLacze();
    }

    boolean maZgode(String str) {
        return checkSelfPermission(str) == 0;
    }

    void namierz(boolean z) {
        long currentTimeMillis = System.currentTimeMillis();
        long j = z ? 600000L : 180000L;
        this.namiarDo = Math.max(this.namiarDo, currentTimeMillis + j);
        if (z) {
            this.sosCzeka = true;
        }
        lokalizacja();
        if (this.poz != null) {
            doslijSos(this.poz);
        } else if (maZgode("android.permission.ACCESS_FINE_LOCATION")) {
            for (String str : new String[]{"gps", "network"}) {
                try {
                    Location lastKnownLocation = lok().getAllProviders().contains(str) ? lok().getLastKnownLocation(str) : null;
                    if (lastKnownLocation != null && Math.abs(currentTimeMillis - lastKnownLocation.getTime()) < 120000) {
                        onLocationChanged(lastKnownLocation);
                        break;
                    }
                } catch (RuntimeException e) {
                }
            }
        }
        this.h.postDelayed(new Runnable() { // from class: org.konradszewcctvg.gforce.Usluga.11
            @Override // java.lang.Runnable
            public void run() {
                if (Usluga.ja != null) {
                    Usluga.this.lokalizacja();
                }
            }
        }, j + 1000);
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Sluchacz
    public void nowe(final JSONObject jSONObject) {
        this.h.post(new Runnable() { // from class: org.konradszewcctvg.gforce.Usluga.5
            @Override // java.lang.Runnable
            public void run() {
                if (Usluga.ja != null) {
                    Usluga.this.pokaz(jSONObject);
                }
            }
        });
    }

    void odswiezLacze() {
        String str = this.opisLacza;
        Notification lacze = lacze();
        if (str.equals(this.opisLacza)) {
            return;
        }
        pow().notify(1, lacze);
    }

    @Override // android.app.Service
    public IBinder onBind(Intent intent) {
        return null;
    }

    @Override // android.app.Service
    public void onCreate() {
        super.onCreate();
        ja = this;
        this.ust = ustawienia(this);
        AudioAttributes build = new AudioAttributes.Builder().setUsage(5).build();
        AudioAttributes build2 = new AudioAttributes.Builder().setUsage(4).build();
        Uri defaultUri = RingtoneManager.getDefaultUri(2);
        Uri defaultUri2 = RingtoneManager.getDefaultUri(4);
        Nowe.kanal(this, "lacze", "Łączność ze sztabem", "Stała informacja, że aplikacja jest połączona", 2, null, null, null);
        Nowe.kanal(this, "rozkazy", "Rozkazy", "Nowe rozkazy ze sztabu", 4, defaultUri, build, new long[]{0, 300, 150, 300});
        Nowe.kanal(this, "pilne", "Rozkazy pilne i alarmy", "Pilne rozkazy i alarmy, głośno", 4, defaultUri2, build2, new long[]{0, 600, 200, 600, 200, 600});
        Nowe.kanal(this, "wiadomosci", "Wiadomości", "Wiadomości ze sztabu i zespołu", 3, defaultUri, build, new long[]{0, 150});
        naWierzch();
        this.budz = ((PowerManager) getSystemService("power")).newWakeLock(1, "gforce:lacze");
        this.budz.setReferenceCounted(false);
        this.budz.acquire();
        ConnectivityManager connectivityManager = (ConnectivityManager) getSystemService("connectivity");
        this.siec = new ConnectivityManager.NetworkCallback() { // from class: org.konradszewcctvg.gforce.Usluga.3
            @Override // android.net.ConnectivityManager.NetworkCallback
            public void onAvailable(Network network) {
                zaplanujZmianeSieci();
            }

            @Override
            public void onLost(Network network) {
                zaplanujZmianeSieci();
            }
        };
        connectivityManager.registerNetworkCallback(new NetworkRequest.Builder().addCapability(12).build(), this.siec);
        this.siecWifi = new ConnectivityManager.NetworkCallback() { // from class: org.konradszewcctvg.gforce.Usluga.4
            @Override // android.net.ConnectivityManager.NetworkCallback
            public void onAvailable(Network network) {
                Network unused = Usluga.wifi = network;
                zaplanujZmianeSieci();
            }

            @Override // android.net.ConnectivityManager.NetworkCallback
            public void onLost(Network network) {
                if (network.equals(Usluga.wifi)) {
                    Network unused = Usluga.wifi = null;
                }
                zaplanujZmianeSieci();
            }
        };
        connectivityManager.registerNetworkCallback(new NetworkRequest.Builder().addTransportType(1).removeCapability(12).build(), this.siecWifi);
    }

    @Override // android.app.Service
    public void onDestroy() {
        ja = null;
        this.h.removeCallbacks(kontrolaLacza);
        this.h.removeCallbacks(zmianaSieci);
        rdzen(this).stop();
        if (this.obraz != null) {
            this.obraz.stop();
        }
        if (this.gps) {
            lok().removeUpdates(this);
        }
        ConnectivityManager connectivityManager = (ConnectivityManager) getSystemService("connectivity");
        for (ConnectivityManager.NetworkCallback networkCallback : new ConnectivityManager.NetworkCallback[]{this.siec, this.siecWifi}) {
            try {
                connectivityManager.unregisterNetworkCallback(networkCallback);
            } catch (IllegalArgumentException e) {
            }
        }
        cisza();
        if (this.tts != null) {
            this.tts.shutdown();
        }
        if (this.budz.isHeld()) {
            this.budz.release();
        }
        super.onDestroy();
    }

    @Override // android.location.LocationListener
    public void onLocationChanged(Location location) {
        long currentTimeMillis = System.currentTimeMillis();
        if ("gps".equals(location.getProvider())) {
            this.ostGps = currentTimeMillis;
        } else if (currentTimeMillis - this.ostGps < 20000) {
            return;
        }
        if (location.getAccuracy() > 3000.0f) {
            return;
        }
        this.poz = location;
        Ekran ekran2 = ekran;
        if (ekran2 != null) {
            ekran2.pozycja();
        }
        doslijSos(location);
        if (this.ust.getBoolean("lok", true) && wAkcji()) {
            float distanceTo = this.ostWysl == null ? 1000000.0f : this.ostWysl.distanceTo(location);
            if (currentTimeMillis - this.ostWyslana > 120000 || (currentTimeMillis - this.ostWyslana > 5000 && distanceTo > Math.max(6.0f, location.getAccuracy() / 2.0f))) {
                this.ostWysl = location;
                this.ostWyslana = currentTimeMillis;
                rdzen(this).pozycja(location.getLatitude(), location.getLongitude(), location.getAccuracy(), location.getAltitude(), location.getSpeed(), location.hasBearing() ? location.getBearing() : -1.0d, bateria(), currentTimeMillis);
            }
        }
    }

    @Override // android.location.LocationListener
    public void onProviderDisabled(String str) {
    }

    @Override // android.location.LocationListener
    public void onProviderEnabled(String str) {
    }

    @Override // android.app.Service
    public int onStartCommand(Intent intent, int i, int i2) {
        if (this.rodzaj < 0) {
            naWierzch();
        } else {
            Nowe.naWierzchu(this, lacze(), this.rodzaj);
        }
        Rdzen rdzen2 = rdzen(this);
        if (!rdzen2.maKonto()) {
            stopSelf();
            return 2;
        }
        rdzen2.start();
        this.h.removeCallbacks(kontrolaLacza);
        this.h.postDelayed(kontrolaLacza, StraznikPolaczenia.OKRES_MS);
        lokalizacja();
        String action = intent == null ? START : intent.getAction();
        String stringExtra = intent == null ? null : intent.getStringExtra("ref");
        if (stringExtra != null) {
            pow().cancel(stringExtra.hashCode());
        }
        if (PRZYJMIJ.equals(action) && stringExtra != null) {
            try {
                rdzen2.wyslij("order.st", "HQ", new JSONObject().put("ref", stringExtra).put("st", "ok"));
                cisza();
                powiedz("Rozkaz przyjęty.");
            } catch (JSONException e) {
                throw new IllegalStateException(e);
            }
        } else if (CZYTAJ.equals(action)) {
            powiedz(intent.getStringExtra("tekst"));
        }
        return 1;
    }

    @Override // android.location.LocationListener
    public void onStatusChanged(String str, int i, Bundle bundle) {
    }

    public void pokaz(JSONObject jSONObject) {
        String optString = jSONObject.optString("type");
        String optString2 = jSONObject.optString("id");
        String optString3 = jSONObject.optString("by").startsWith("HQ") ? "Sztab" : jSONObject.optString("nm");
        JSONObject optJSONObject = jSONObject.optJSONObject("p");
        JSONObject jSONObject2 = optJSONObject == null ? new JSONObject() : optJSONObject;
        Ekran ekran2 = ekran;
        if (ekran2 != null) {
            ekran2.nowe(jSONObject);
        }
        boolean z = this.ust.getBoolean("glos", true);
        if (optString.equals("order")) {
            boolean equals = "pilny".equals(jSONObject2.optString("prio"));
            String optString4 = jSONObject2.optString("title");
            String optString5 = jSONObject2.optString("text");
            String str = (equals ? "Pilny rozkaz. " : "Rozkaz. ") + optString4 + ". " + optString5;
            powiadom(optString2, equals ? "pilne" : "rozkazy", (equals ? "PILNY ROZKAZ: " : "ROZKAZ: ") + optString4, optString5, "rozkaz:" + optString2, optString2, str, equals);
            if (z) {
                powiedz(str);
                return;
            }
            return;
        }
        if (optString.equals("order.off")) {
            powiadom(jSONObject2.optString("ref"), "rozkazy", "Rozkaz odwołany", jSONObject2.optString("text"), "rozkazy", null, null, false);
            if (z) {
                powiedz("Sztab odwołał rozkaz.");
                return;
            }
            return;
        }
        if (optString.equals("alarm")) {
            String optString6 = jSONObject2.optString("text");
            powiadom(optString2, "pilne", "ALARM: " + optString3, optString6, "alarm", null, null, true);
            syrena();
            if (z) {
                powiedz("Alarm. " + optString3 + ". " + optString6);
                return;
            }
            return;
        }
        if (optString.equals("alarm.ack")) {
            if (jSONObject.optString("by").startsWith("HQ") && jSONObject2.optString("ref").length() > 0 && jSONObject2.optString("ref").equals(this.ust.getString("sos", ""))) {
                this.ust.edit().remove("sos").apply();
                powiadom("sos", "rozkazy", "Sztab potwierdził Twój SOS", "Pomoc wie o alarmie. Zostań na miejscu, jeśli możesz.", "mapa", null, null, false);
                if (z) {
                    powiedz("Sztab potwierdził Twój sygnał SOS.");
                }
            }
            return;
        }
        if (optString.equals("alarm.off")) {
            cisza();
            pow().cancel(jSONObject2.optString("ref").hashCode());
            return;
        }
        if (optString.equals("act") && "koniec".equals(jSONObject2.optString("st"))) {
            boolean z2 = this.ust.getString("akcja", "").length() > 0;
            this.ust.edit().putString("akcja", "").apply();
            lokalizacja();
            if (this.obraz != null) {
                kamera("");
            }
            if (z2) {
                powiadom("akcja", "rozkazy", "Operacja zakończona", "Wracasz do lobby. Sztab nie widzi już Twojej pozycji.", "lobby", null, null, false);
                return;
            }
            return;
        }
        if (optString.equals("msg") && ekran2 == null) {
            powiadom("msg", "wiadomosci", optString3, "glos".equals(jSONObject2.optString("kind")) ? "Wiadomość głosowa" : "foto".equals(jSONObject2.optString("kind")) ? "Zdjęcie" : jSONObject2.optString("text"), "czat", null, null, false);
            return;
        }
        if (optString.equals("scen")) {
            powiadom("scen", "rozkazy", "Scenariusz operacji: " + jSONObject2.optString("title"), "Przeczytaj, zanim dołączysz.", "scenariusz", null, null, false);
            if (z) {
                powiedz("Dowódca wysłał scenariusz operacji. " + jSONObject2.optString("title"));
                return;
            }
            return;
        }
        if (optString.equals("cam.req")) {
            powiadom("cam", "rozkazy", "Sztab prosi o obraz z kamery", "Otwórz aplikację, żeby się zgodzić.", "kamera", null, null, false);
        } else {
            if (!optString.equals("cam.end") || this.obraz == null) {
                return;
            }
            kamera("");
        }
    }

    void powiedz(String str) {
        if (str == null || str.length() == 0) {
            return;
        }
        if (this.tts == null) {
            this.ttsCzeka = str;
            this.tts = new TextToSpeech(this, new TextToSpeech.OnInitListener() { // from class: org.konradszewcctvg.gforce.Usluga.8
                @Override // android.speech.tts.TextToSpeech.OnInitListener
                public void onInit(int i) {
                    Usluga.this.ttsGotowy = i == 0 && Usluga.this.tts != null;
                    if (Usluga.this.ttsGotowy) {
                        Usluga.this.tts.setLanguage(new Locale("pl", "PL"));
                        Usluga.this.tts.setAudioAttributes(new AudioAttributes.Builder().setUsage(12).setContentType(1).build());
                        String str2 = Usluga.this.ttsCzeka;
                        Usluga.this.ttsCzeka = null;
                        Usluga.this.powiedz(str2);
                    }
                }
            });
        } else {
            if (!this.ttsGotowy) {
                this.ttsCzeka = str;
                return;
            }
            TextToSpeech textToSpeech = this.tts;
            if (str.length() > 3500) {
                str = str.substring(0, 3500);
            }
            textToSpeech.speak(str, 1, null, "gf" + System.nanoTime());
        }
    }

    boolean wAkcji() {
        String string = this.ust.getString("akcja", "");
        return string.length() > 0 && string.equals(rdzen(this).akcjaId());
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Sluchacz
    public void zmiana() {
        this.h.post(new Runnable() { // from class: org.konradszewcctvg.gforce.Usluga.6
            @Override // java.lang.Runnable
            public void run() {
                if (Usluga.ja == null) {
                    return;
                }
                if ((Usluga.this.gps && !Usluga.this.wAkcji()) || (!Usluga.this.gps && Usluga.this.wAkcji())) {
                    Usluga.this.lokalizacja();
                }
                Usluga.this.odswiezLacze();
                if (Usluga.this.obraz != null && !Usluga.rdzen(Usluga.this).kameraWlaczona() && Usluga.this.obraz.dziala() > 8000) {
                    Usluga.this.kamera("");
                }
                Ekran ekran2 = Usluga.ekran;
                if (ekran2 != null) {
                    ekran2.zmiana();
                }
            }
        });
    }
}
