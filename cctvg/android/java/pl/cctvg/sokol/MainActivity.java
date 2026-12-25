package pl.cctvg.sokol;

import android.app.Activity;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Context;
import android.content.Intent;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Matrix;
import android.location.Location;
import android.location.LocationManager;
import android.media.ExifInterface;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.util.Base64;
import android.view.View;
import android.view.WindowInsets;
import android.webkit.JavascriptInterface;
import android.webkit.PermissionRequest;
import android.webkit.ValueCallback;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.FrameLayout;
import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.lang.reflect.InvocationHandler;
import java.lang.reflect.Method;
import java.lang.reflect.Proxy;
import java.util.Map;
import pl.cctvg.sokol.core.Engine;
import pl.cctvg.sokol.core.Json;

/* loaded from: classes.dex */
public class MainActivity extends Activity {
    private static final int CAMERA = 1;
    private static final int CAMERA_GRANT = 5;
    private static final int FILM_GRANT = 6;
    private static final int GALLERY = 2;
    private static final String HOST = "appassets.androidplatform.net";
    private static final int LOCATION = 3;
    private static final String NOTIFY = "android.permission.POST_NOTIFICATIONS";
    private static final int QR_PICTURE = 4;
    private volatile boolean asking;
    private volatile boolean busy;
    private Engine engine;
    private volatile int linkId;
    private volatile byte[] photo;
    private boolean photoAfterGrant;
    private volatile int toastId;
    private WebView web;
    private volatile String toast = "";
    private volatile String link = "";
    private volatile String photoPreview = "";
    private volatile String qrImg = "";

    private class Bridge {
        private Bridge() {
        }

        @JavascriptInterface
        public void call(String str) {
            String filmStart;
            final Map<String, Object> obj = Json.obj(Json.parse(str));
            final String str2 = Json.str(obj.get("a"));
            if (str2.equals("open") || str2.equals("join") || str2.equals("leave") || str2.equals("register") || str2.equals("login") || str2.equals("reset") || str2.equals("joinMember") || str2.equals("logout") || str2.equals("centre") || str2.equals("sendLocal") || str2.equals("codes")) {
                if (MainActivity.this.busy) {
                    return;
                }
                MainActivity.this.busy = true;
                Core.net.execute(new Runnable() { // from class: pl.cctvg.sokol.MainActivity.Bridge.1
                    @Override // java.lang.Runnable
                    public void run() {
                        String str3 = null;
                        try {
                            String str4 = Json.str(obj.get("first"));
                            String str5 = Json.str(obj.get("last"));
                            if (str2.equals("open")) {
                                str3 = MainActivity.this.engine.openAny(Json.str(obj.get("link")));
                            } else if (str2.equals("join")) {
                                str3 = MainActivity.this.engine.join(str4, str5, Json.str(obj.get("formation")), Json.str(obj.get("func")), Json.str(obj.get("rank")));
                            } else if (str2.equals("register")) {
                                str3 = MainActivity.this.engine.register(Json.str(obj.get("rank")), str4, str5, Json.str(obj.get("pass")), Json.str(obj.get("pass2")), Json.flag(obj.get("leader")));
                            } else if (str2.equals("codes")) {
                                str3 = MainActivity.this.engine.loadCodes();
                            } else if (str2.equals("login")) {
                                str3 = MainActivity.this.engine.login(Json.str(obj.get("number")), Json.str(obj.get("pass")));
                            } else if (str2.equals("reset")) {
                                str3 = MainActivity.this.engine.resetPassword(Json.str(obj.get("number")), Json.str(obj.get("code")), Json.str(obj.get("pass")), Json.str(obj.get("pass2")));
                            } else if (str2.equals("centre")) {
                                str3 = MainActivity.this.engine.useCentre(Json.str(obj.get("fp")));
                            } else if (str2.equals("sendLocal")) {
                                str3 = MainActivity.this.engine.submitLocal();
                            } else if (str2.equals("joinMember")) {
                                str3 = MainActivity.this.engine.joinAsMember(Json.str(obj.get("func")));
                            } else if (str2.equals("logout")) {
                                MainActivity.this.engine.logout();
                                MainActivity.this.stopService(new Intent(MainActivity.this, (Class<?>) TrackService.class));
                            } else {
                                MainActivity.this.engine.leave();
                            }
                            if (str2.equals("register") || str2.equals("centre") || str2.equals("sendLocal") || str2.equals("open") || str2.equals("login") || str2.equals("reset") || str2.equals("logout") || str2.equals("join") || str2.equals("joinMember") || str2.equals("leave")) {
                                CheckJob.schedule(MainActivity.this, MainActivity.this.engine.needsCheck());
                            }
                            if (str3 != null) {
                                MainActivity.this.say(str3);
                            }
                        } catch (Throwable th) {
                            MainActivity.this.say("Błąd: " + th.getMessage());
                        } finally {
                            MainActivity.this.busy = false;
                        }
                    }
                });
                return;
            }
            if (str2.equals("filmdata")) {
                String filmData = MainActivity.this.engine.filmData(Base64.decode(Json.str(obj.get("d")), 0));
                if (filmData != null) {
                    MainActivity.this.say(filmData);
                    return;
                }
                return;
            }
            if (str2.equals("filmend")) {
                String str3 = Json.str(obj.get("still"));
                MainActivity.this.engine.filmEnd((int) Json.num(obj.get("sec")), str3.length() == 0 ? null : Base64.decode(str3, 0));
            }
            if (str2.equals("filmstart") && (filmStart = MainActivity.this.engine.filmStart()) != null) {
                MainActivity.this.say(filmStart);
            }
            MainActivity.this.runOnUiThread(new Runnable() { // from class: pl.cctvg.sokol.MainActivity.Bridge.2
                @Override // java.lang.Runnable
                public void run() {
                    MainActivity.this.action(str2, obj);
                }
            });
        }

        @JavascriptInterface
        public String state() {
            return Json.write(Json.map("s", Json.parse(MainActivity.this.engine.view()), "toast", MainActivity.this.toast, "toastId", Integer.valueOf(MainActivity.this.toastId), "link", MainActivity.this.link, "linkId", Integer.valueOf(MainActivity.this.linkId), "busy", Boolean.valueOf(MainActivity.this.busy), "photo", MainActivity.this.photoPreview, "gps", Boolean.valueOf(MainActivity.this.hasGps()), "cam", Boolean.valueOf(MainActivity.this.hasCam()), "mic", Boolean.valueOf(MainActivity.this.hasMic()), "asking", Boolean.valueOf(MainActivity.this.asking), "vis", Boolean.valueOf(Core.visible), "qrImg", MainActivity.this.qrImg));
        }
    }

    /* JADX INFO: Access modifiers changed from: private */
    public void action(String str, Map<String, Object> map) {
        if (str.equals("share")) {
            if (!Json.flag(map.get("on"))) {
                this.engine.setSharing(false);
                stopService(new Intent(this, (Class<?>) TrackService.class));
                return;
            } else if (hasGps()) {
                startSharing();
                return;
            } else {
                requestPermissions(Build.VERSION.SDK_INT >= 33 ? new String[]{"android.permission.ACCESS_FINE_LOCATION", "android.permission.ACCESS_COARSE_LOCATION", NOTIFY} : new String[]{"android.permission.ACCESS_FINE_LOCATION", "android.permission.ACCESS_COARSE_LOCATION"}, LOCATION);
                return;
            }
        }
        if (str.equals("report")) {
            refreshFix();
            String report = this.engine.report(Json.str(map.get("type")), Json.str(map.get("label")), Json.str(map.get("note")), this.photo);
            if (report != null) {
                say(report);
            } else {
                say("Zgłoszenie zapisane. Wyślę je do centrum.");
                this.photo = null;
                this.photoPreview = "";
            }
            syncNow();
            return;
        }
        if (str.equals("sos")) {
            refreshFix();
            String sos = this.engine.sos();
            if (sos == null) {
                sos = "Wysyłam SOS. Czekaj na potwierdzenie.";
                SosService.start(this);
                Core.sos.execute(new Runnable() {
                    @Override
                    public void run() {
                        try {
                            MainActivity.this.engine.sosNow();
                        } catch (Throwable th) {
                        }
                    }
                });
                if (hasGps() && !this.engine.sharing() && !this.engine.observer()) {
                    startSharing(); // sztab ma widzieć, gdzie szukać
                    sos = "Wysyłam SOS i Twoją pozycję. Czekaj na potwierdzenie.";
                }
            }
            say(sos);
            syncNow();
            return;
        }
        if (str.equals("msg")) {
            String message = this.engine.message(Json.str(map.get("text")), Json.str(map.get("to")));
            if (message != null) {
                say(message);
            }
            syncNow();
            return;
        }
        if (str.equals("answer")) {
            String answer = this.engine.answer(Json.str(map.get("order")), Json.str(map.get("state")), Json.str(map.get("note")));
            if (answer != null) {
                say(answer);
            }
            syncNow();
            return;
        }
        if (str.equals("dismiss")) {
            this.engine.dismiss();
            return;
        }
        if (str.equals("nophoto")) {
            this.photo = null;
            this.photoPreview = "";
            return;
        }
        if (str.equals("paste")) {
            ClipData primaryClip = ((ClipboardManager) getSystemService("clipboard")).getPrimaryClip();
            if (primaryClip == null || primaryClip.getItemCount() <= 0) {
                say("Schowek jest pusty.");
                return;
            } else {
                this.link = String.valueOf(primaryClip.getItemAt(0).coerceToText(this));
                this.linkId += CAMERA;
                return;
            }
        }
        if (str.equals("search")) {
            Core.net.execute(new Runnable() { // from class: pl.cctvg.sokol.MainActivity.7
                @Override // java.lang.Runnable
                public void run() {
                    try {
                        MainActivity.this.engine.search();
                    } catch (Throwable th) {
                        MainActivity.this.say("Nie udało się szukać centrum.");
                    }
                }
            });
            return;
        }
        if (str.equals("hidecodes")) {
            this.engine.hideCodes();
            return;
        }
        if (str.equals("forget")) {
            this.engine.forgetCentre();
            return;
        }
        if (str.equals("dropLocal")) {
            this.engine.dropLocal();
            return;
        }
        if (str.equals("camperm")) {
            if (hasCam()) {
                return;
            }
            askCam(false);
            return;
        }
        if (str.equals("filmperm")) {
            if (hasCam() && hasMic()) {
                return;
            }
            this.asking = true;
            requestPermissions(new String[]{"android.permission.CAMERA", "android.permission.RECORD_AUDIO"}, FILM_GRANT);
            return;
        }
        if (str.equals("filmstart")) {
            getWindow().addFlags(128);
            return;
        }
        if (str.equals("filmend")) {
            getWindow().clearFlags(128);
            return;
        }
        if (str.equals("nofilm")) {
            this.engine.filmDrop();
            return;
        }
        if (str.equals("qrpicture")) {
            try {
                startActivityForResult(new Intent("android.intent.action.GET_CONTENT").setType("image/*"), QR_PICTURE);
                return;
            } catch (Exception e) {
                say("Brak galerii.");
                return;
            }
        }
        if (str.equals("qrdone")) {
            this.qrImg = "";
            return;
        }
        if (str.equals("camera")) {
            if (hasCam()) {
                takePhoto();
                return;
            } else {
                askCam(true);
                return;
            }
        }
        if (str.equals("gallery")) {
            try {
                startActivityForResult(new Intent("android.intent.action.GET_CONTENT").setType("image/*"), GALLERY);
            } catch (Exception e2) {
                say("Brak galerii.");
            }
        } else if (str.equals("update")) {
            String adres = Core.get(this).nowaWersja();
            if (adres != null) {
                try {
                    startActivity(new Intent("android.intent.action.VIEW", Uri.parse(adres)));
                } catch (Exception e3) {
                    say("Brak przeglądarki. Otwórz na telefonie: " + adres);
                }
            }
        } else if (str.equals("dial")) {
            startActivity(new Intent("android.intent.action.DIAL", Uri.parse("tel:112")));
        }
    }

    private void askCam(boolean z) {
        this.photoAfterGrant = z;
        requestPermissions(new String[]{"android.permission.CAMERA"}, CAMERA_GRANT);
    }

    /* JADX INFO: Access modifiers changed from: private */
    public void goBack() {
        this.web.evaluateJavascript("window.back?back():false", new ValueCallback<String>() { // from class: pl.cctvg.sokol.MainActivity.6
            @Override // android.webkit.ValueCallback
            public void onReceiveValue(String str) {
                if ("true".equals(str)) {
                    return;
                }
                MainActivity.this.moveTaskToBack(true);
            }
        });
    }

    /* JADX INFO: Access modifiers changed from: private */
    public boolean hasCam() {
        return checkSelfPermission("android.permission.CAMERA") == 0;
    }

    /* JADX INFO: Access modifiers changed from: private */
    public boolean hasGps() {
        return checkSelfPermission("android.permission.ACCESS_FINE_LOCATION") == 0;
    }

    /* JADX INFO: Access modifiers changed from: private */
    public boolean hasMic() {
        return checkSelfPermission("android.permission.RECORD_AUDIO") == 0;
    }

    /* JADX INFO: Access modifiers changed from: private */
    public byte[] prepare(File file) throws Exception {
        BitmapFactory.Options options = new BitmapFactory.Options();
        options.inJustDecodeBounds = true;
        BitmapFactory.decodeFile(file.getPath(), options);
        options.inSampleSize = CAMERA;
        while (Math.max(options.outWidth, options.outHeight) / (options.inSampleSize * GALLERY) >= 1280) {
            options.inSampleSize *= GALLERY;
        }
        options.inJustDecodeBounds = false;
        Bitmap decodeFile = BitmapFactory.decodeFile(file.getPath(), options);
        int attributeInt = new ExifInterface(file.getPath()).getAttributeInt("Orientation", CAMERA);
        Matrix matrix = new Matrix();
        float min = Math.min(1.0f, 1280.0f / Math.max(decodeFile.getWidth(), decodeFile.getHeight()));
        matrix.postScale(min, min);
        if (attributeInt == FILM_GRANT) {
            matrix.postRotate(90.0f);
        } else if (attributeInt == LOCATION) {
            matrix.postRotate(180.0f);
        } else if (attributeInt == 8) {
            matrix.postRotate(270.0f);
        }
        Bitmap createBitmap = Bitmap.createBitmap(decodeFile, 0, 0, decodeFile.getWidth(), decodeFile.getHeight(), matrix, true);
        ByteArrayOutputStream byteArrayOutputStream = new ByteArrayOutputStream();
        createBitmap.compress(Bitmap.CompressFormat.JPEG, 75, byteArrayOutputStream);
        return byteArrayOutputStream.toByteArray();
    }

    private void read(Intent intent) {
        Uri data = intent == null ? null : intent.getData();
        if (data == null || !"sokol".equals(data.getScheme())) {
            return;
        }
        this.link = data.toString();
        this.linkId += CAMERA;
    }

    private void refreshFix() {
        if (!hasGps() || this.engine.sharing()) {
            return;
        }
        LocationManager lm = (LocationManager) getSystemService("location");
        Location best = null;
        for (String provider : new String[]{"gps", "fused", "network"}) { // gdy GPS nie złapał, lepsza pozycja z sieci niż żadna
            try {
                Location l = lm.getAllProviders().contains(provider) ? lm.getLastKnownLocation(provider) : null;
                if (l != null && System.currentTimeMillis() - l.getTime() < 120000) {
                    best = l;
                    break;
                }
            } catch (RuntimeException e) {
            }
        }
        if (best != null) {
            this.engine.addPoint(best.getTime(), best.getLatitude(), best.getLongitude(), best.hasAccuracy() ? best.getAccuracy() : 999.0d, 0.0d, null);
        }
    }

    private void registerBack() {
        if (Build.VERSION.SDK_INT < 33) {
            return;
        }
        try {
            Class<?> cls = Class.forName("android.window.OnBackInvokedCallback");
            Object newProxyInstance = Proxy.newProxyInstance(cls.getClassLoader(), new Class[]{cls}, new InvocationHandler() { // from class: pl.cctvg.sokol.MainActivity.5
                @Override // java.lang.reflect.InvocationHandler
                public Object invoke(Object obj, Method method, Object[] objArr) {
                    String name = method.getName();
                    if (name.equals("onBackInvoked")) {
                        MainActivity.this.goBack();
                    } else {
                        if (name.equals("hashCode")) {
                            return Integer.valueOf(System.identityHashCode(obj));
                        }
                        if (name.equals("equals")) {
                            return Boolean.valueOf(obj == objArr[0]);
                        }
                        if (name.equals("toString")) {
                            return "SokolBack";
                        }
                    }
                    return null;
                }
            });
            Class.forName("android.window.OnBackInvokedDispatcher").getMethod("registerOnBackInvokedCallback", Integer.TYPE, cls).invoke(Activity.class.getMethod("getOnBackInvokedDispatcher", new Class[0]).invoke(this, new Object[0]), 0, newProxyInstance);
        } catch (Exception e) {
        }
    }

    /* JADX INFO: Access modifiers changed from: private */
    public void say(String str) {
        this.toast = str;
        this.toastId += CAMERA;
    }

    private void startSharing() {
        Intent intent = new Intent(this, (Class<?>) TrackService.class);
        if (Build.VERSION.SDK_INT >= 26) {
            try {
                Context.class.getMethod("startForegroundService", Intent.class).invoke(this, intent);
            } catch (Exception e) {
                say("Nie udało się włączyć udostępniania.");
                return;
            }
        } else {
            startService(intent);
        }
        if (!((LocationManager) getSystemService("location")).isProviderEnabled("gps")) {
            say("Włącz lokalizację w telefonie.");
        } else {
            if (Build.VERSION.SDK_INT < 33 || checkSelfPermission(NOTIFY) == 0) {
                return;
            }
            say("Pozycja jest wysyłana, ale bez zgody na powiadomienia nie zobaczysz tego na pasku.");
        }
    }

    private void syncNow() {
        Core.net.execute(new Runnable() { // from class: pl.cctvg.sokol.MainActivity.8
            @Override // java.lang.Runnable
            public void run() {
                try {
                    MainActivity.this.engine.sync();
                } catch (Throwable th) {
                }
            }
        });
    }

    private void takePhoto() {
        new File(getCacheDir(), "aparat.jpg").delete();
        Intent addFlags = new Intent("android.media.action.IMAGE_CAPTURE").putExtra("output", PhotoProvider.URI).addFlags(LOCATION);
        addFlags.setClipData(ClipData.newRawUri("", PhotoProvider.URI));
        try {
            startActivityForResult(addFlags, CAMERA);
        } catch (Exception e) {
            say("Brak aplikacji aparatu.");
        }
    }

    @Override // android.app.Activity
    protected void onActivityResult(int i, int i2, final Intent intent) {
        if (i2 != -1) {
            return;
        }
        final File file = new File(getCacheDir(), "aparat.jpg");
        final boolean z = i == GALLERY || i == QR_PICTURE;
        final boolean z2 = i == QR_PICTURE;
        if (z && (intent == null || intent.getData() == null)) {
            return;
        }
        Core.net.execute(new Runnable() { // from class: pl.cctvg.sokol.MainActivity.9
            @Override // java.lang.Runnable
            public void run() {
                try {
                    if (z) {
                        InputStream openInputStream = MainActivity.this.getContentResolver().openInputStream(intent.getData());
                        FileOutputStream fileOutputStream = new FileOutputStream(file);
                        byte[] bArr = new byte[8192];
                        while (true) {
                            int read = openInputStream.read(bArr);
                            if (read <= 0) {
                                break;
                            } else {
                                fileOutputStream.write(bArr, 0, read);
                            }
                        }
                        openInputStream.close();
                        fileOutputStream.close();
                    }
                    byte[] prepare = MainActivity.this.prepare(file);
                    String str = "data:image/jpeg;base64," + Base64.encodeToString(prepare, MainActivity.GALLERY);
                    if (z2) {
                        MainActivity.this.qrImg = str;
                    } else {
                        MainActivity.this.photo = prepare;
                        MainActivity.this.photoPreview = str;
                    }
                } catch (Throwable th) {
                    MainActivity.this.say("Nie udało się odczytać zdjęcia.");
                } finally {
                    file.delete();
                }
            }
        });
    }

    @Override // android.app.Activity
    public void onBackPressed() {
        goBack();
    }

    @Override // android.app.Activity
    protected void onCreate(Bundle bundle) {
        super.onCreate(bundle);
        this.engine = Core.get(this);
        this.web = new WebView(this);
        WebSettings settings = this.web.getSettings();
        settings.setJavaScriptEnabled(true);
        settings.setDomStorageEnabled(true);
        settings.setAllowContentAccess(false);
        this.web.setWebViewClient(new WebViewClient() { // from class: pl.cctvg.sokol.MainActivity.1
            @Override // android.webkit.WebViewClient
            public WebResourceResponse shouldInterceptRequest(WebView webView, WebResourceRequest webResourceRequest) {
                Uri url = webResourceRequest.getUrl();
                if (!MainActivity.HOST.equals(url.getHost())) {
                    return null;
                }
                String lastPathSegment = url.getLastPathSegment();
                String str = lastPathSegment == null ? "" : lastPathSegment.endsWith(".js") ? "text/javascript" : lastPathSegment.endsWith(".css") ? "text/css" : lastPathSegment.endsWith(".html") ? "text/html" : lastPathSegment.endsWith(".woff2") ? "font/woff2" : lastPathSegment.endsWith(".webp") ? "image/webp" : "";
                try {
                    if (str.length() > 0) {
                        return new WebResourceResponse(str, str.startsWith("text/") ? "utf-8" : null, MainActivity.this.getAssets().open(lastPathSegment));
                    }
                } catch (IOException e) {
                }
                return new WebResourceResponse("text/plain", "utf-8", new ByteArrayInputStream(new byte[0]));
            }

            @Override // android.webkit.WebViewClient
            public boolean shouldOverrideUrlLoading(WebView webView, String str) {
                return true;
            }
        });
        settings.setMediaPlaybackRequiresUserGesture(false);
        this.web.setWebChromeClient(new WebChromeClient() { // from class: pl.cctvg.sokol.MainActivity.2
            @Override // android.webkit.WebChromeClient
            public void onPermissionRequest(final PermissionRequest permissionRequest) {
                MainActivity.this.runOnUiThread(new Runnable() { // from class: pl.cctvg.sokol.MainActivity.2.1
                    @Override // java.lang.Runnable
                    public void run() {
                        boolean z = permissionRequest.getResources().length > 0;
                        String[] resources = permissionRequest.getResources();
                        int length = resources.length;
                        for (int i = 0; i < length; i += MainActivity.CAMERA) {
                            String str = resources[i];
                            if (!"android.webkit.resource.VIDEO_CAPTURE".equals(str) && (!"android.webkit.resource.AUDIO_CAPTURE".equals(str) || !MainActivity.this.hasMic())) {
                                z = false;
                            }
                        }
                        if (z && MainActivity.HOST.equals(permissionRequest.getOrigin().getHost()) && MainActivity.this.hasCam()) {
                            permissionRequest.grant(permissionRequest.getResources());
                        } else {
                            permissionRequest.deny();
                        }
                    }
                });
            }
        });
        settings.setAllowFileAccess(false);
        settings.setUserAgentString(settings.getUserAgentString() + " SokolCCTVG/1.0");
        this.web.addJavascriptInterface(new Bridge(), "Sokol");
        FrameLayout frameLayout = new FrameLayout(this);
        frameLayout.setBackgroundColor(-15394288);
        frameLayout.addView(this.web);
        frameLayout.setOnApplyWindowInsetsListener(new View.OnApplyWindowInsetsListener() { // from class: pl.cctvg.sokol.MainActivity.3
            @Override // android.view.View.OnApplyWindowInsetsListener
            public WindowInsets onApplyWindowInsets(View view, WindowInsets windowInsets) {
                int[] iArr = new int[MainActivity.QR_PICTURE];
                iArr[0] = windowInsets.getSystemWindowInsetLeft();
                iArr[MainActivity.CAMERA] = windowInsets.getSystemWindowInsetTop();
                iArr[MainActivity.GALLERY] = windowInsets.getSystemWindowInsetRight();
                iArr[MainActivity.LOCATION] = windowInsets.getSystemWindowInsetBottom();
                if (Build.VERSION.SDK_INT >= 30) {
                    try {
                        Object invoke = WindowInsets.class.getMethod("getInsets", Integer.TYPE).invoke(windowInsets, 143);
                        String[] strArr = {"left", "top", "right", "bottom"};
                        for (int i = 0; i < MainActivity.QR_PICTURE; i += MainActivity.CAMERA) {
                            iArr[i] = invoke.getClass().getField(strArr[i]).getInt(invoke);
                        }
                    } catch (Exception e) {
                    }
                }
                view.setPadding(iArr[0], iArr[MainActivity.CAMERA], iArr[MainActivity.GALLERY], iArr[MainActivity.LOCATION]);
                return windowInsets.consumeSystemWindowInsets();
            }
        });
        setContentView(frameLayout);
        registerBack();
        this.web.loadUrl("https://appassets.androidplatform.net/index.html");
        read(getIntent());
    }

    @Override // android.app.Activity
    protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        read(intent);
    }

    @Override // android.app.Activity
    protected void onPause() {
        super.onPause();
        Core.visible = false;
        this.web.evaluateJavascript("window.pauseScan&&pauseScan()", null);
        this.web.onPause();
        if (this.engine.hasPending()) {
            SendJob.schedule(this);
        }
    }

    @Override // android.app.Activity
    public void onRequestPermissionsResult(int i, String[] strArr, int[] iArr) {
        if (i == FILM_GRANT) {
            this.asking = false;
        }
        if (i != CAMERA_GRANT && i != FILM_GRANT) {
            if (i == LOCATION) {
                if (hasGps()) {
                    startSharing();
                    return;
                }
                boolean z = checkSelfPermission("android.permission.ACCESS_COARSE_LOCATION") == 0;
                boolean z2 = !shouldShowRequestPermissionRationale("android.permission.ACCESS_FINE_LOCATION");
                say(z ? "Potrzebna jest dokładna lokalizacja. Naciśnij jeszcze raz i wybierz „Dokładna”." : "Bez zgody na lokalizację pozycja nie będzie wysyłana.");
                if (!z2 || z) {
                    return;
                }
                startActivity(new Intent("android.settings.APPLICATION_DETAILS_SETTINGS", Uri.parse("package:" + getPackageName())));
                return;
            }
            return;
        }
        if (i == FILM_GRANT && hasCam()) {
            return;
        }
        if (hasCam()) {
            if (this.photoAfterGrant) {
                takePhoto();
            }
        } else {
            say("Bez zgody na aparat nie zeskanuję kodu, nie zrobię zdjęcia ani filmu. Kod możesz też wkleić lub wczytać z galerii.");
            if (strArr.length <= 0 || hasCam() || shouldShowRequestPermissionRationale("android.permission.CAMERA")) {
                return;
            }
            startActivity(new Intent("android.settings.APPLICATION_DETAILS_SETTINGS", Uri.parse("package:" + getPackageName())));
        }
    }

    @Override // android.app.Activity
    protected void onResume() {
        super.onResume();
        Core.visible = true;
        this.web.onResume();
        if (this.engine.needsCheck()) {
            CheckJob.schedule(this, true);
        }
        if (this.engine.sosState() != 0 && !Core.sosRunning) {
            SosService.start(this);
        }
        if (Core.broken && !Core.serviceRunning) {
            Core.broken = false;
            say("Telefon przerwał udostępnianie pozycji. Włącz je ponownie.");
        }
        Core.net.execute(new Runnable() { // from class: pl.cctvg.sokol.MainActivity.4
            @Override // java.lang.Runnable
            public void run() {
                MainActivity.this.engine.takeEvents();
            }
        });
    }
}
