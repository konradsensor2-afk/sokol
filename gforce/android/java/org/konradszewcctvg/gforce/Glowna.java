package org.konradszewcctvg.gforce;

import android.app.Activity;
import android.app.KeyguardManager;
import android.content.ActivityNotFoundException;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.PackageManager;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Matrix;
import android.location.Location;
import android.media.ExifInterface;
import android.media.MediaRecorder;
import android.media.projection.MediaProjectionManager;
import android.net.Uri;
import android.nfc.NdefMessage;
import android.nfc.NdefRecord;
import android.nfc.NfcAdapter;
import android.nfc.Tag;
import android.nfc.tech.Ndef;
import android.os.Build;
import android.os.Bundle;
import android.os.PowerManager;
import android.os.Vibrator;
import android.view.View;
import android.view.WindowInsets;
import android.webkit.JavascriptInterface;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.FrameLayout;
import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.IOException;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.net.URLEncoder;
import java.nio.charset.Charset;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.HashMap;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;
import org.konradszewcctvg.gforce.Usluga;

/* loaded from: classes2.dex */
public final class Glowna extends Activity implements Usluga.Ekran, NfcAdapter.ReaderCallback {
    private static final int BLOKADA = 3;
    private static final String DOM = "https://gf.local/";
    private static final int EKRAN = 5;
    private static final int SKAN = 2;
    private static final String UA = "SokolGForce/12.0.0 (Android; +https://konradszewcctvg.org)";
    private static final int ZDJECIE = 1;
    private static final int ZGODA = 4;
    private String celZdjecia = "";
    private boolean gotowa;
    private MediaRecorder nagr;
    private long nagrOd;
    private File nagrPlik;
    private boolean odblokowana;
    private String otworz;
    private long schowana;
    private SharedPreferences ust;
    private WebView w;
    private boolean zadanaBlokada;

    private final class Klient extends WebViewClient {
        private Klient() {
        }

        @Override // android.webkit.WebViewClient
        public void onPageFinished(WebView webView, String str) {
            Glowna.this.gotowa = true;
            Glowna.this.zmiana();
            if (Glowna.this.otworz != null) {
                Glowna.this.js("otworz", JSONObject.quote(Glowna.this.otworz));
            }
            Glowna.this.otworz = null;
        }

        @Override // android.webkit.WebViewClient
        public WebResourceResponse shouldInterceptRequest(WebView webView, WebResourceRequest webResourceRequest) {
            Uri url = webResourceRequest.getUrl();
            String host = url.getHost();
            String path = url.getPath();
            try {
                if (!"gf.local".equals(host) || path == null) {
                    if ("mapy.geoportal.gov.pl".equals(host) || "tile.openstreetmap.org".equals(host)) {
                        byte[] kafel = Glowna.this.kafel(url.toString());
                        return Glowna.odp(Glowna.typPliku(kafel), new ByteArrayInputStream(kafel));
                    }
                } else {
                    if (path.startsWith("/app/") && !path.contains("..")) {
                        return Glowna.odp(Glowna.typ(path), Glowna.this.getAssets().open(path.substring(Glowna.EKRAN)));
                    }
                    if (path.startsWith("/plik/")) {
                        byte[] plik = Usluga.rdzen(Glowna.this).plik(path.substring(6));
                        return Glowna.odp(Glowna.typPliku(plik), new ByteArrayInputStream(plik));
                    }
                    if (path.equals("/kamera.jpg")) {
                        Usluga usluga = Usluga.ja;
                        Obraz obraz = usluga == null ? null : usluga.obraz;
                        byte[] klatka = obraz != null ? obraz.klatka() : null;
                        if (klatka != null) {
                            return Glowna.odp("image/jpeg", new ByteArrayInputStream(klatka));
                        }
                    }
                }
            } catch (IOException e) {
            }
            return new WebResourceResponse("text/plain", "utf-8", 404, "Brak", new HashMap(), new ByteArrayInputStream(new byte[0]));
        }

        @Override // android.webkit.WebViewClient
        public boolean shouldOverrideUrlLoading(WebView webView, String str) {
            return !str.startsWith("https://gf.local/app/");
        }
    }

    final class Most {
        Most() {
        }

        private void ui(Runnable runnable) {
            Glowna.this.runOnUiThread(runnable);
        }

        @JavascriptInterface
        public void cisza() {
            ui(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.Most.9
                @Override // java.lang.Runnable
                public void run() {
                    if (Usluga.ja != null) {
                        Usluga.ja.cisza();
                    }
                }
            });
        }

        @JavascriptInterface
        public void aktualizuj() {
            Aktualizacja.zacznij(Glowna.this, r());
        }

        @JavascriptInterface
        public void dolacz(final String str, final String str2, final boolean z) {
            new Thread(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.Most.4
                @Override // java.lang.Runnable
                public void run() {
                    try {
                        Most.this.r().dolacz(new JSONObject(str), new JSONObject(str2).put("model", Build.MANUFACTURER + " " + Build.MODEL + ", Android " + Build.VERSION.RELEASE), z);
                        Usluga.uruchom(Glowna.this);
                        Glowna.this.js("dolaczono", "\"\"");
                    } catch (Exception e) {
                        Glowna.this.js("dolaczono", JSONObject.quote(Rdzen.opis(e)));
                    }
                }
            }).start();
        }

        @JavascriptInterface
        public void kamera(final String str) {
            ui(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.Most.7
                @Override // java.lang.Runnable
                public void run() {
                    if (Usluga.ja == null) {
                        return;
                    }
                    if (!str.equals("ekran")) {
                        Usluga.ja.kamera(str);
                        return;
                    }
                    try {
                        Glowna.this.startActivityForResult(((MediaProjectionManager) Glowna.this.getSystemService("media_projection")).createScreenCaptureIntent(), Glowna.EKRAN);
                    } catch (ActivityNotFoundException e) {
                        Glowna.this.komunikat("Ten telefon nie pozwala udostępnić ekranu.");
                    }
                }
            });
        }

        @JavascriptInterface
        public String koniecNagrania() {
            return Glowna.this.stopNagrania(true);
        }

        @JavascriptInterface
        public void kopiuj(final String str) {
            ui(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.Most.12
                @Override // java.lang.Runnable
                public void run() {
                    ((ClipboardManager) Glowna.this.getSystemService("clipboard")).setPrimaryClip(ClipData.newPlainText("G-FORCE", str));
                }
            });
        }

        @JavascriptInterface
        public double mapyMB() {
            return Glowna.rozmiar(new File(Glowna.this.getFilesDir(), "mapy")) / 1048576.0d;
        }

        @JavascriptInterface
        public void mow(final String str) {
            ui(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.Most.8
                @Override // java.lang.Runnable
                public void run() {
                    if (Usluga.ja != null) {
                        Usluga.ja.powiedz(str);
                    }
                }
            });
        }

        @JavascriptInterface
        public boolean nagrywaj() {
            synchronized (Glowna.this) {
                if (Glowna.this.nagr != null || !Glowna.this.zgoda("android.permission.RECORD_AUDIO")) {
                    return false;
                }
                Glowna.this.nagrPlik = new File(Glowna.this.getCacheDir(), "glos.m4a");
                MediaRecorder mediaRecorder = new MediaRecorder();
                try {
                    mediaRecorder.setAudioSource(Glowna.ZDJECIE);
                    mediaRecorder.setOutputFormat(Glowna.SKAN);
                    mediaRecorder.setAudioEncoder(3);
                    mediaRecorder.setAudioSamplingRate(16000);
                    mediaRecorder.setAudioEncodingBitRate(32000);
                    mediaRecorder.setAudioChannels(Glowna.ZDJECIE);
                    mediaRecorder.setOutputFile(Glowna.this.nagrPlik.getPath());
                    mediaRecorder.prepare();
                    mediaRecorder.start();
                    Glowna.this.nagrOd = System.currentTimeMillis();
                    Glowna.this.nagr = mediaRecorder;
                    return true;
                } catch (Exception e) {
                    mediaRecorder.release();
                    return false;
                }
            }
        }

        @JavascriptInterface
        public void namierz(final boolean z) {
            ui(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.Most.6
                @Override // java.lang.Runnable
                public void run() {
                    if (Usluga.ja != null) {
                        Usluga.ja.namierz(z);
                    }
                }
            });
        }

        @JavascriptInterface
        public void opusc() {
            Usluga.wylacz(Glowna.this);
            Glowna.this.ust.edit().putString("akcja", "").apply();
            r().opusc();
            Glowna.this.zmiana();
        }

        @JavascriptInterface
        public void pelny(final boolean z) {
            ui(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.Most.1
                @Override // java.lang.Runnable
                public void run() {
                    Glowna.this.getWindow().getDecorView().setSystemUiVisibility(z ? 4102 : 0);
                }
            });
        }

        public Rdzen r() {
            return Usluga.rdzen(Glowna.this);
        }

        @JavascriptInterface
        public void schowaj() {
            ui(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.Most.10
                @Override // java.lang.Runnable
                public void run() {
                    Glowna.this.moveTaskToBack(true);
                }
            });
        }

        @JavascriptInterface
        public void skanuj() {
            ui(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.Most.11
                @Override // java.lang.Runnable
                public void run() {
                    Glowna.this.startActivityForResult(new Intent(Glowna.this, (Class<?>) Skaner.class), Glowna.SKAN);
                }
            });
        }

        @JavascriptInterface
        public String sprawdzKod(String str) {
            try {
                Rdzen.zaproszenie(str);
                return "";
            } catch (Exception e) {
                return e.getMessage();
            }
        }

        @JavascriptInterface
        public void sprawdzLacze(final String str) {
            new Thread(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.Most.3
                @Override // java.lang.Runnable
                public void run() {
                    String str2;
                    try {
                        str2 = Most.this.r().sprawdz(str.length() > 0 ? new JSONObject(str) : null);
                    } catch (JSONException e) {
                        str2 = "Błąd danych serwera.";
                    }
                    Glowna.this.js("diag", JSONObject.quote(str2));
                }
            }).start();
        }

        @JavascriptInterface
        public String stan() {
            try {
                JSONObject stan = r().stan();
                Usluga usluga = Usluga.ja;
                Location location = usluga == null ? null : usluga.poz;
                if (location != null) {
                    stan.put("own", new JSONObject().put("la", location.getLatitude()).put("lo", location.getLongitude()).put("acc", Math.round(location.getAccuracy())).put("alt", Math.round(location.getAltitude())).put("sp", location.getSpeed()).put("hd", location.hasBearing() ? location.getBearing() : -1.0d).put("t", location.getTime()));
                }
                Obraz obraz = usluga == null ? null : usluga.obraz;
                NfcAdapter defaultAdapter = NfcAdapter.getDefaultAdapter(Glowna.this);
                stan.put("bat", usluga == null ? -1 : usluga.bateria()).put("obraz", obraz != null ? Integer.valueOf(Glowna.ZDJECIE) : false).put("obrot", obraz == null ? 0 : obraz.obrot()).put("obrazErr", obraz == null ? "" : obraz.blad()).put("obrazZr", obraz == null ? "" : obraz.rodzaj).put("obrazSt", obraz == null ? "" : obraz.stan()).put("set", new JSONObject().put("lok", Glowna.this.ust.getBoolean("lok", true)).put("glos", Glowna.this.ust.getBoolean("glos", true)).put("blokada", Glowna.this.ust.getBoolean("blokada", false)).put("swieci", Glowna.this.ust.getBoolean("swieci", false))).put("zg", new JSONObject().put("lok", Glowna.this.zgoda("android.permission.ACCESS_FINE_LOCATION")).put("apar", Glowna.this.zgoda("android.permission.CAMERA")).put("bt", Build.VERSION.SDK_INT < 31 ? Glowna.this.zgoda("android.permission.ACCESS_FINE_LOCATION") : (Glowna.this.zgoda("android.permission.BLUETOOTH_SCAN") && Glowna.this.zgoda("android.permission.BLUETOOTH_CONNECT")) ? Glowna.ZDJECIE : false).put("mikr", Glowna.this.zgoda("android.permission.RECORD_AUDIO")).put("pow", (Build.VERSION.SDK_INT < 33 || Glowna.this.zgoda("android.permission.POST_NOTIFICATIONS")) ? Integer.valueOf(Glowna.ZDJECIE) : false).put("bat", ((PowerManager) Glowna.this.getSystemService("power")).isIgnoringBatteryOptimizations(Glowna.this.getPackageName())).put("pelny", Nowe.pelnyEkran(Glowna.this)).put("nfc", defaultAdapter == null ? -1 : defaultAdapter.isEnabled() ? Glowna.ZDJECIE : 0)).put("model", Build.MANUFACTURER + " " + Build.MODEL).put("and", Build.VERSION.RELEASE).put("sdk", Build.VERSION.SDK_INT).put("ver", Glowna.this.getPackageManager().getPackageInfo(Glowna.this.getPackageName(), 0).versionName).put("kod", Glowna.this.getPackageManager().getPackageInfo(Glowna.this.getPackageName(), 0).versionCode);
                return stan.toString();
            } catch (PackageManager.NameNotFoundException e) {
                return "{}";
            } catch (JSONException e2) {
                return "{}";
            }
        }

        @JavascriptInterface
        public void szukaj(final String str, final String str2, final int i) {
            new Thread(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.Most.16
                @Override // java.lang.Runnable
                public void run() {
                    String str3;
                    String str4 = "null";
                    try {
                        String encode = URLEncoder.encode(str2, "UTF-8");
                        HttpURLConnection httpURLConnection = (HttpURLConnection) new URL(str.equals("osm") ? "https://nominatim.openstreetmap.org/search?format=jsonv2&limit=5&countrycodes=pl&accept-language=pl&q=" + encode : "https://services.gugik.gov.pl/uug/?request=GetAddress&address=" + encode).openConnection();
                        httpURLConnection.setConnectTimeout(9000);
                        httpURLConnection.setReadTimeout(12000);
                        httpURLConnection.setRequestProperty("User-Agent", Glowna.UA);
                        str4 = httpURLConnection.getResponseCode() == 200 ? JSONObject.quote(new String(Rdzen.czytaj(httpURLConnection.getInputStream(), 300000), Rdzen.UTF)) : "null";
                        httpURLConnection.disconnect();
                        str3 = str4;
                    } catch (IOException e) {
                        str3 = str4;
                    }
                    Glowna.this.js("szukaj", "{\"nr\":" + i + ",\"b\":" + str3 + "}");
                }
            }).start();
        }

        @JavascriptInterface
        public void szukajSztabu(final String str) {
            new Thread(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.Most.2
                @Override // java.lang.Runnable
                public void run() {
                    JSONArray jSONArray = new JSONArray();
                    try {
                        jSONArray = Usluga.szukajSztabu(Glowna.this, str);
                    } catch (IOException e) {
                    }
                    Glowna.this.js("sztaby", jSONArray.toString());
                }
            }).start();
        }

        @JavascriptInterface
        public void ustaw(final String str, final boolean z) {
            if (Arrays.asList("lok", "glos", "blokada", "swieci").contains(str)) {
                Glowna.this.ust.edit().putBoolean(str, z).apply();
                if (str.equals("lok")) {
                    try {
                        r().wyslij("share", "HQ", new JSONObject().put("loc", z));
                    } catch (JSONException e) {
                        throw new IllegalStateException(e);
                    }
                }
                ui(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.Most.14
                    @Override // java.lang.Runnable
                    public void run() {
                        if (str.equals("blokada") && z && !((KeyguardManager) Glowna.this.getSystemService("keyguard")).isKeyguardSecure()) {
                            Glowna.this.ust.edit().putBoolean(str, false).apply();
                            Glowna.this.komunikat("Najpierw ustaw w telefonie PIN, wzór lub odcisk palca.");
                        }
                        if (str.equals("swieci")) {
                            if (z) {
                                Glowna.this.getWindow().addFlags(128);
                            } else {
                                Glowna.this.getWindow().clearFlags(128);
                            }
                        }
                        if (Usluga.ja != null) {
                            Usluga.ja.odswiezLacze();
                        }
                        Glowna.this.zmiana();
                    }
                });
            }
        }

        @JavascriptInterface
        public void usunMapy() {
            Glowna.usun(new File(Glowna.this.getFilesDir(), "mapy"));
        }

        @JavascriptInterface
        public void usunZKolejki(String str) {
            r().usunZKolejki(str);
        }

        @JavascriptInterface
        public void wAkcji(boolean z) {
            Glowna.this.ust.edit().putString("akcja", z ? r().akcjaId() : "").apply();
            ui(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.Most.5
                @Override // java.lang.Runnable
                public void run() {
                    if (Usluga.ja != null) {
                        Usluga.ja.lokalizacja();
                    }
                }
            });
        }

        @JavascriptInterface
        public void wibruj(int i) {
            Nowe.wibruj((Vibrator) Glowna.this.getSystemService("vibrator"), new long[]{0, Math.min(i, 1000)});
        }

        @JavascriptInterface
        public String wyslij(String str, String str2, String str3) {
            try {
                String id = r().wyslij(str, str2, new JSONObject(str3));
                if (str.equals("alarm")) {
                    Glowna.this.ust.edit().putString("sos", id).apply();
                }
                return id;
            } catch (JSONException e) {
                return "";
            }
        }

        @JavascriptInterface
        public String zKodu(String str) {
            String jSONObject;
            try {
                try {
                    JSONObject zaproszenie = Rdzen.zaproszenie(str);
                    jSONObject = zaproszenie.put("n", "Sztab z kodu").put("nr", Rdzen.numer(zaproszenie.optString("p"))).toString();
                } catch (Exception e) {
                    jSONObject = new JSONObject().put("err", e.getMessage()).toString();
                }
                return jSONObject;
            } catch (JSONException e2) {
                return "{}";
            }
        }

        @JavascriptInterface
        public String zdarzenia(double d) {
            return r().zdarzenia((long) d);
        }

        @JavascriptInterface
        public void zdjecie(final String str) {
            ui(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.Most.13
                @Override // java.lang.Runnable
                public void run() {
                    Glowna.this.celZdjecia = str;
                    try {
                        Zdjecia.plik(Glowna.this).createNewFile();
                        Intent addFlags = new Intent("android.media.action.IMAGE_CAPTURE").putExtra("output", Zdjecia.ADRES).addFlags(3);
                        addFlags.setClipData(ClipData.newRawUri("", Zdjecia.ADRES));
                        Glowna.this.startActivityForResult(addFlags, Glowna.ZDJECIE);
                    } catch (Exception e) {
                        Glowna.this.komunikat("Nie mogę otworzyć aparatu.");
                    }
                }
            });
        }

        @JavascriptInterface
        public void zgody(final String str) {
            ui(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.Most.15
                @Override // java.lang.Runnable
                public void run() {
                    Uri parse = Uri.parse("package:" + Glowna.this.getPackageName());
                    try {
                        if (str.equals("bat")) {
                            try {
                                Glowna.this.startActivity(new Intent("android.settings.REQUEST_IGNORE_BATTERY_OPTIMIZATIONS", parse));
                                return;
                            } catch (ActivityNotFoundException e) {
                                Glowna.this.startActivity(new Intent("android.settings.IGNORE_BATTERY_OPTIMIZATION_SETTINGS"));
                                return;
                            }
                        }
                        if (str.equals("pelny")) {
                            Glowna.this.startActivity(new Intent("android.settings.MANAGE_APP_USE_FULL_SCREEN_INTENT", parse));
                            return;
                        }
                        if (str.equals("nfc")) {
                            Glowna.this.startActivity(new Intent("android.settings.NFC_SETTINGS"));
                            return;
                        }
                        if (str.equals("ustawienia")) {
                            Glowna.this.startActivity(new Intent("android.settings.APPLICATION_DETAILS_SETTINGS", parse));
                            return;
                        }
                        ArrayList arrayList = new ArrayList();
                        if (str.contains("lok")) {
                            arrayList.add("android.permission.ACCESS_FINE_LOCATION");
                            arrayList.add("android.permission.ACCESS_COARSE_LOCATION");
                        }
                        if (str.contains("apar")) {
                            arrayList.add("android.permission.CAMERA");
                        }
                        if (str.equals("bt")) {
                            if (Build.VERSION.SDK_INT >= 31) {
                                arrayList.add("android.permission.BLUETOOTH_SCAN");
                                arrayList.add("android.permission.BLUETOOTH_CONNECT");
                            } else {
                                arrayList.add("android.permission.ACCESS_FINE_LOCATION");
                            }
                        }
                        if (str.contains("mikr")) {
                            arrayList.add("android.permission.RECORD_AUDIO");
                        }
                        if (str.contains("pow") && Build.VERSION.SDK_INT >= 33) {
                            arrayList.add("android.permission.POST_NOTIFICATIONS");
                        }
                        if (arrayList.isEmpty()) {
                            return;
                        }
                        String str2 = "pyt." + ((String) arrayList.get(0));
                        if (!Glowna.this.ust.getBoolean(str2, false) || Glowna.this.zgoda((String) arrayList.get(0)) || Glowna.this.shouldShowRequestPermissionRationale((String) arrayList.get(0))) {
                            Glowna.this.ust.edit().putBoolean(str2, true).apply();
                            Glowna.this.requestPermissions((String[]) arrayList.toArray(new String[0]), Glowna.ZGODA);
                        } else {
                            Glowna.this.komunikat("Włącz tę zgodę w ustawieniach aplikacji.");
                            Glowna.this.startActivity(new Intent("android.settings.APPLICATION_DETAILS_SETTINGS", parse));
                        }
                    } catch (ActivityNotFoundException e2) {
                        Glowna.this.komunikat("Tego ustawienia nie ma w tym telefonie.");
                    }
                }
            });
        }
    }

    public static WebResourceResponse odp(String str, InputStream inputStream) {
        HashMap hashMap = new HashMap();
        hashMap.put("Cache-Control", "no-store");
        hashMap.put("Access-Control-Allow-Origin", "https://gf.local");
        return new WebResourceResponse(str, (str.startsWith("text") || str.endsWith("javascript")) ? "utf-8" : null, 200, "OK", hashMap, inputStream);
    }

    public static long rozmiar(File file) {
        File[] listFiles = file.listFiles();
        if (listFiles == null) {
            return file.length();
        }
        long j = 0;
        int length = listFiles.length;
        for (int i = 0; i < length; i += ZDJECIE) {
            j += rozmiar(listFiles[i]);
        }
        return j;
    }

    public static String typ(String str) {
        return str.endsWith(".html") ? "text/html" : str.endsWith(".js") ? "application/javascript" : str.endsWith(".css") ? "text/css" : str.endsWith(".woff2") ? "font/woff2" : str.endsWith(".webp") ? "image/webp" : str.endsWith(".png") ? "image/png" : "application/octet-stream";
    }

    public static String typPliku(byte[] bArr) {
        return bArr.length < ZGODA ? "application/octet-stream" : bArr[0] == -1 ? "image/jpeg" : bArr[0] == -119 ? "image/png" : bArr[0] == 26 ? "audio/webm" : bArr[0] == 79 ? "audio/ogg" : "audio/mp4";
    }

    public static void usun(File file) {
        File[] listFiles = file.listFiles();
        if (listFiles != null) {
            int length = listFiles.length;
            for (int i = 0; i < length; i += ZDJECIE) {
                usun(listFiles[i]);
            }
        }
        file.delete();
    }

    static byte[] zmniejsz(File file) throws IOException {
        BitmapFactory.Options options = new BitmapFactory.Options();
        options.inJustDecodeBounds = true;
        BitmapFactory.decodeFile(file.getPath(), options);
        int max = Math.max(options.outWidth, options.outHeight);
        if (max <= 0) {
            throw new IOException();
        }
        BitmapFactory.Options options2 = new BitmapFactory.Options();
        options2.inSampleSize = Integer.highestOneBit(Math.max(ZDJECIE, max / 3840));
        Bitmap decodeFile = BitmapFactory.decodeFile(file.getPath(), options2);
        if (decodeFile == null) {
            throw new IOException();
        }
        int attributeInt = new ExifInterface(file.getPath()).getAttributeInt("Orientation", ZDJECIE);
        float min = Math.min(1.0f, 1920.0f / Math.max(decodeFile.getWidth(), decodeFile.getHeight()));
        Matrix matrix = new Matrix();
        matrix.postScale(min, min);
        matrix.postRotate(attributeInt == 6 ? 90.0f : attributeInt == 3 ? 180.0f : attributeInt == 8 ? 270.0f : 0.0f);
        ByteArrayOutputStream byteArrayOutputStream = new ByteArrayOutputStream();
        Bitmap.createBitmap(decodeFile, 0, 0, decodeFile.getWidth(), decodeFile.getHeight(), matrix, true).compress(Bitmap.CompressFormat.JPEG, 82, byteArrayOutputStream);
        file.delete();
        return byteArrayOutputStream.toByteArray();
    }

    public void js(final String str, final String str2) {
        runOnUiThread(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.4
            @Override // java.lang.Runnable
            public void run() {
                if (Glowna.this.gotowa) {
                    Glowna.this.w.evaluateJavascript("window.zMostu&&zMostu(" + JSONObject.quote(str) + "," + str2.replace("\u2028", "\\u2028").replace("\u2029", "\\u2029") + ")", null);
                }
            }
        });
    }

    public byte[] kafel(String str) throws IOException {
        try {
            String doB64 = Rdzen.doB64(MessageDigest.getInstance("SHA-256").digest(str.getBytes(Rdzen.UTF)));
            File file = new File(new File(new File(getFilesDir(), "mapy"), doB64.substring(0, ZDJECIE)), doB64);
            if (file.exists()) {
                return Rdzen.zPliku(file);
            }
            HttpURLConnection httpURLConnection = (HttpURLConnection) new URL(str).openConnection();
            try {
                httpURLConnection.setConnectTimeout(10000);
                httpURLConnection.setReadTimeout(20000);
                httpURLConnection.setRequestProperty("User-Agent", UA);
                String contentType = httpURLConnection.getContentType();
                if (httpURLConnection.getResponseCode() != 200 || contentType == null || !contentType.startsWith("image/")) {
                    throw new IOException("Mapa nie odpowiada.");
                }
                byte[] czytaj = Rdzen.czytaj(httpURLConnection.getInputStream(), 3145728);
                file.getParentFile().mkdirs();
                Rdzen.zapisz(file, czytaj);
                return czytaj;
            } finally {
                httpURLConnection.disconnect();
            }
        } catch (NoSuchAlgorithmException e) {
            throw new IOException(e);
        }
    }

    public void komunikat(String str) {
        js("komunikat", JSONObject.quote(str));
    }

    @Override // org.konradszewcctvg.gforce.Usluga.Ekran
    public void nowe(JSONObject jSONObject) {
        js("nowe", jSONObject.toString());
    }

    @Override // android.app.Activity
    protected void onActivityResult(int i, int i2, Intent intent) {
        super.onActivityResult(i, i2, intent);
        if (i == 3) {
            this.zadanaBlokada = false;
            this.odblokowana = i2 == -1;
            if (this.odblokowana) {
                return;
            }
            finish();
            return;
        }
        if (i == EKRAN) {
            if (i2 != -1 || intent == null || Usluga.ja == null) {
                return;
            }
            Usluga.ja.ekran(intent);
            return;
        }
        if (i != SKAN) {
            if (i == ZDJECIE && i2 == -1) {
                final String str = this.celZdjecia;
                new Thread(new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.3
                    @Override // java.lang.Runnable
                    public void run() {
                        try {
                            Glowna.this.js("zdjecie", new JSONObject().put("cel", str).put("id", Usluga.rdzen(Glowna.this).zapiszPlik(Glowna.zmniejsz(Zdjecia.plik(Glowna.this)))).toString());
                        } catch (Exception e) {
                            Glowna.this.komunikat("Nie udało się zapisać zdjęcia.");
                        }
                    }
                }).start();
                return;
            }
            return;
        }
        if (intent != null && intent.getStringExtra("kod") != null) {
            js("kod", JSONObject.quote(intent.getStringExtra("kod")));
        } else {
            if (intent == null || intent.getStringExtra("blad") == null) {
                return;
            }
            komunikat(intent.getStringExtra("blad"));
        }
    }

    @Override // android.app.Activity
    public void onBackPressed() {
        js("wstecz", "null");
    }

    @Override // android.app.Activity
    protected void onCreate(Bundle bundle) {
        super.onCreate(bundle);
        requestWindowFeature(ZDJECIE);
        this.ust = Usluga.ustawienia(this);
        if (bundle != null) {
            this.celZdjecia = bundle.getString("cel", "");
        }
        getWindow().setStatusBarColor(-15460593);
        getWindow().setNavigationBarColor(-15855349);
        WebView.setWebContentsDebuggingEnabled(false);
        this.w = new WebView(this);
        this.w.setBackgroundColor(-15920884);
        this.w.setOverScrollMode(SKAN);
        WebSettings settings = this.w.getSettings();
        settings.setJavaScriptEnabled(true);
        settings.setDomStorageEnabled(true);
        settings.setAllowFileAccess(false);
        settings.setAllowContentAccess(false);
        settings.setMediaPlaybackRequiresUserGesture(false);
        settings.setTextZoom(100);
        this.w.setWebViewClient(new Klient());
        this.w.addJavascriptInterface(new Most(), "Most");
        FrameLayout frameLayout = new FrameLayout(this);
        frameLayout.setBackgroundColor(-15460593);
        frameLayout.addView(this.w);
        frameLayout.setOnApplyWindowInsetsListener(new View.OnApplyWindowInsetsListener() { // from class: org.konradszewcctvg.gforce.Glowna.1
            @Override // android.view.View.OnApplyWindowInsetsListener
            public WindowInsets onApplyWindowInsets(View view, WindowInsets windowInsets) {
                int[] iArr = new int[Glowna.ZGODA];
                iArr[0] = windowInsets.getSystemWindowInsetLeft();
                iArr[Glowna.ZDJECIE] = windowInsets.getSystemWindowInsetTop();
                iArr[Glowna.SKAN] = windowInsets.getSystemWindowInsetRight();
                iArr[3] = windowInsets.getSystemWindowInsetBottom();
                if (Build.VERSION.SDK_INT >= 30) {
                    try {
                        Object invoke = WindowInsets.class.getMethod("getInsets", Integer.TYPE).invoke(windowInsets, 143);
                        String[] strArr = {"left", "top", "right", "bottom"};
                        for (int i = 0; i < Glowna.ZGODA; i += Glowna.ZDJECIE) {
                            iArr[i] = invoke.getClass().getField(strArr[i]).getInt(invoke);
                        }
                    } catch (Exception e) {
                    }
                }
                view.setPadding(iArr[0], iArr[Glowna.ZDJECIE], iArr[Glowna.SKAN], iArr[3]);
                return windowInsets.consumeSystemWindowInsets();
            }
        });
        setContentView(frameLayout);
        Nowe.wstecz(this, new Runnable() { // from class: org.konradszewcctvg.gforce.Glowna.2
            @Override // java.lang.Runnable
            public void run() {
                Glowna.this.js("wstecz", "null");
            }
        });
        this.otworz = getIntent().getStringExtra("otworz");
        this.w.loadUrl("https://gf.local/app/telefon.html");
        Usluga.uruchom(this);
    }

    @Override // android.app.Activity
    protected void onDestroy() {
        if (Usluga.ekran == this) {
            Usluga.ekran = null;
        }
        this.w.destroy();
        super.onDestroy();
    }

    @Override // android.app.Activity
    protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        setIntent(intent);
        if (Aktualizacja.WYNIK.equals(intent.getAction())) {
            Aktualizacja.wynik(this, intent);
            return;
        }
        String stringExtra = intent.getStringExtra("otworz");
        if (stringExtra != null) {
            js("otworz", JSONObject.quote(stringExtra));
        }
    }

    @Override // android.app.Activity
    protected void onPause() {
        super.onPause();
        stopNagrania(false);
        Usluga.ekran = null;
        Usluga.rdzen(this).ekran(false);
        if (!this.zadanaBlokada) {
            this.schowana = System.currentTimeMillis();
        }
        this.odblokowana = false;
        NfcAdapter defaultAdapter = NfcAdapter.getDefaultAdapter(this);
        if (defaultAdapter != null) {
            defaultAdapter.disableReaderMode(this);
        }
        this.w.onPause();
    }

    @Override // android.app.Activity
    public void onRequestPermissionsResult(int i, String[] strArr, int[] iArr) {
        if (Usluga.ja != null) {
            Usluga.ja.lokalizacja();
        }
        js("zgody", "null");
    }

    @Override // android.app.Activity
    protected void onResume() {
        Intent createConfirmDeviceCredentialIntent;
        super.onResume();
        if (this.ust.getBoolean("blokada", false) && !this.odblokowana && System.currentTimeMillis() - this.schowana > 60000 && (createConfirmDeviceCredentialIntent = ((KeyguardManager) getSystemService("keyguard")).createConfirmDeviceCredentialIntent("SOKÓŁ G-FORCE", "Potwierdź, że to Ty")) != null) {
            this.w.setVisibility(ZGODA);
            if (this.zadanaBlokada) {
                return;
            }
            this.zadanaBlokada = true;
            startActivityForResult(createConfirmDeviceCredentialIntent, 3);
            return;
        }
        this.w.setVisibility(0);
        this.w.onResume();
        Usluga.ekran = this;
        Usluga.rdzen(this).ekran(true);
        if (Usluga.ja == null) {
            Usluga.uruchom(this);
        } else {
            Usluga.ja.lokalizacja();
        }
        if (this.ust.getBoolean("swieci", false)) {
            getWindow().addFlags(128);
        }
        NfcAdapter defaultAdapter = NfcAdapter.getDefaultAdapter(this);
        if (defaultAdapter != null && defaultAdapter.isEnabled()) {
            defaultAdapter.enableReaderMode(this, this, 15, null);
        }
        zmiana();
    }

    @Override // android.app.Activity
    protected void onSaveInstanceState(Bundle bundle) {
        super.onSaveInstanceState(bundle);
        bundle.putString("cel", this.celZdjecia);
    }

    @Override // android.nfc.NfcAdapter.ReaderCallback
    public void onTagDiscovered(Tag tag) {
        StringBuilder sb = new StringBuilder();
        StringBuilder sb2 = new StringBuilder();
        byte[] id = tag.getId();
        int length = id.length;
        for (int i = 0; i < length; i += ZDJECIE) {
            sb.append(String.format("%02X", Integer.valueOf(id[i] & 255)));
        }
        Ndef ndef = Ndef.get(tag);
        NdefMessage cachedNdefMessage = ndef == null ? null : ndef.getCachedNdefMessage();
        if (cachedNdefMessage != null) {
            NdefRecord[] records = cachedNdefMessage.getRecords();
            int length2 = records.length;
            for (int i2 = 0; i2 < length2; i2 += ZDJECIE) {
                NdefRecord ndefRecord = records[i2];
                byte[] payload = ndefRecord.getPayload();
                if (ndefRecord.getTnf() == ZDJECIE && Arrays.equals(ndefRecord.getType(), NdefRecord.RTD_TEXT) && payload.length > ZDJECIE) {
                    int i3 = payload[0] & 63;
                    if (payload.length > i3 + ZDJECIE) {
                        sb2.append(new String(payload, i3 + ZDJECIE, (payload.length - 1) - i3, Charset.forName((payload[0] & 128) == 0 ? "UTF-8" : "UTF-16"))).append(' ');
                    }
                } else if (ndefRecord.toUri() != null) {
                    sb2.append(ndefRecord.toUri()).append(' ');
                }
            }
        }
        try {
            js("nfc", new JSONObject().put("tag", sb.toString()).put("text", sb2.toString().trim()).toString());
            Nowe.wibruj((Vibrator) getSystemService("vibrator"), new long[]{0, 80});
        } catch (JSONException e) {
            throw new IllegalStateException(e);
        }
    }

    @Override // org.konradszewcctvg.gforce.Usluga.Ekran
    public void pozycja() {
        js("pozycja", "null");
    }

    /* JADX WARN: Finally extract failed */
    public synchronized String stopNagrania(boolean z) {
        String str;
        MediaRecorder mediaRecorder = this.nagr;
        this.nagr = null;
        if (mediaRecorder == null) {
            str = "";
        } else {
            boolean z2 = true;
            try {
                mediaRecorder.stop();
            } catch (RuntimeException e) {
                z2 = false;
            }
            mediaRecorder.release();
            long currentTimeMillis = System.currentTimeMillis() - this.nagrOd;
            if (z && z2 && currentTimeMillis >= 700) {
                try {
                    str = new JSONObject().put("id", Usluga.rdzen(this).zapiszPlik(Rdzen.zPliku(this.nagrPlik))).put("sek", Math.max(1L, Math.round(currentTimeMillis / 1000.0d))).toString();
                } catch (Exception e2) {
                    str = "";
                    this.nagrPlik.delete();
                } catch (Throwable th) {
                    this.nagrPlik.delete();
                    throw th;
                }
            } else {
                str = "";
            }
            this.nagrPlik.delete();
        }
        return str;
    }

    public boolean zgoda(String str) {
        return checkSelfPermission(str) == 0;
    }

    @Override // org.konradszewcctvg.gforce.Usluga.Ekran
    public void zmiana() {
        js("zmiana", "null");
    }
}
