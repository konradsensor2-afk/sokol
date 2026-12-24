import android.app.*; import android.app.job.*; import android.content.*; import android.content.pm.PackageManager; import android.location.*; import android.net.Uri; import android.os.*; import android.webkit.*;
import com.sun.net.httpserver.*; import java.io.*; import java.lang.reflect.Method; import java.net.*; import java.nio.charset.StandardCharsets; import java.util.*; import java.util.concurrent.*;
import org.json.*; import org.junit.*; import org.junit.runner.RunWith; import org.robolectric.*; import org.robolectric.android.controller.*; import org.robolectric.annotation.*; import org.robolectric.shadows.*;
import static org.robolectric.Shadows.shadowOf;

/**
 * Wirtualny telefon: cała prawdziwa aplikacja (ekran główny, usługi, baza, zadania w tle) na Androidzie z Robolectric.
 * Ekran WebView wyświetla Chromium (telefon.js), a most do Javy idzie przez HTTP. To NIE jest prawdziwy telefon.
 */
@RunWith(RobolectricTestRunner.class) @GraphicsMode(GraphicsMode.Mode.NATIVE) @Config(sdk = {28, 36}, shadows = {TelefonTest.Ekran.class, TelefonTest.Akt.class})
public class TelefonTest {
    /** WebView, który zamiast rysować oddaje skrypty do Chromium. */
    @Implements(WebView.class) public static class Ekran extends ShadowWebView {
        static final LinkedBlockingQueue<JSONObject> skrypty = new LinkedBlockingQueue<>(); static final Map<Integer, ValueCallback<String>> odpowiedzi = new ConcurrentHashMap<>(); static int nr;
        @Implementation protected void evaluateJavascript(String s, ValueCallback<String> c) { try { int n = ++nr; if (c != null) odpowiedzi.put(n, c); skrypty.add(new JSONObject().put("n", n).put("s", s)); } catch (JSONException e) { throw new RuntimeException(e); } }
    }
    /** Pytania o zgodę: odpowiada na nie dopiero test, jak człowiek. */
    @Implements(Activity.class) public static class Akt extends ShadowActivity {
        static final Queue<Object[]> pytania = new ConcurrentLinkedQueue<>();
        @Implementation protected void requestPermissions(String[] p, int kod) { pytania.add(new Object[]{p, kod}); }
        @Implementation(minSdk = 34) protected void requestPermissions(String[] p, int kod, int urzadzenie) { pytania.add(new Object[]{p, kod}); }
    }
    static class Zadanie implements WebResourceRequest { final Uri u; Zadanie(String u) { this.u = Uri.parse(u); } public Uri getUrl() { return u; } public boolean isForMainFrame() { return false; } public boolean isRedirect() { return false; } public boolean hasGesture() { return false; } public String getMethod() { return "GET"; } public Map<String, String> getRequestHeaders() { return new HashMap<>(); } }

    final BlockingQueue<FutureTask<Object>> glowny = new LinkedBlockingQueue<>(); final Map<String, ServiceController<?>> uslugi = new ConcurrentHashMap<>(); final Set<String> odmowy = new HashSet<>(); final List<String> zdarzenia = Collections.synchronizedList(new ArrayList<>());
    final Map<Integer, Siec> sieci = new ConcurrentHashMap<>(); ActivityController<? extends Activity> akt; Application app; volatile boolean koniec; byte[] aparat; String pakiet; final List<JobService> prace = new ArrayList<>();

    <T> T naGlownym(Callable<T> c) throws Exception { FutureTask<Object> f = new FutureTask<>((Callable) c); glowny.add(f); return (T) f.get(60, TimeUnit.SECONDS); }
    static byte[] bajty(InputStream i) throws IOException { return i.readAllBytes(); }
    void odp(HttpExchange x, int kod, String typ, byte[] b) throws IOException { x.getResponseHeaders().set("Content-Type", typ); x.getResponseHeaders().set("Access-Control-Allow-Origin", "*"); x.sendResponseHeaders(kod, b.length == 0 ? -1 : b.length); if (b.length > 0) x.getResponseBody().write(b); x.close(); }

    @Test public void telefon() throws Exception {
        String klasa = java.lang.System.getProperty("klasa"), most = java.lang.System.getProperty("most"); pakiet = klasa.substring(0, klasa.lastIndexOf('.')); app = RuntimeEnvironment.getApplication(); long t0 = java.lang.System.nanoTime(), u0 = SystemClock.uptimeMillis();
        ShadowLocationManager lm = shadowOf((LocationManager) app.getSystemService("location")); lm.setProviderEnabled("gps", true); if (pakiet.contains("gforce")) shadowOf((android.net.ConnectivityManager) app.getSystemService("connectivity")).clearAllNetworks();
        akt = Robolectric.buildActivity((Class<? extends Activity>) Class.forName(klasa)); akt.setup();
        HttpServer h = HttpServer.create(new InetSocketAddress("127.0.0.1", Integer.getInteger("port")), 50); h.setExecutor(Executors.newCachedThreadPool());
        h.createContext("/", x -> { try { obsluz(x, most); } catch (Throwable t) { StringWriter w = new StringWriter(); (t.getCause() != null ? t.getCause() : t).printStackTrace(new PrintWriter(w)); java.lang.System.out.println(w); odp(x, 500, "text/plain", w.toString().getBytes("UTF-8")); } }); h.start(); java.lang.System.out.println("GOTOWY");
        while (!koniec) { FutureTask<Object> f = glowny.poll(15, TimeUnit.MILLISECONDS); if (f != null) f.run(); long d = (java.lang.System.nanoTime() - t0) / 1000000 - (SystemClock.uptimeMillis() - u0); shadowOf(Looper.getMainLooper()).idleFor(Math.max(0, d), TimeUnit.MILLISECONDS); system(); }
        h.stop(0);
    }
    /** To, co w telefonie robi system: usługi, pytania o zgody, aparat. */
    void system() throws Exception {
        ShadowApplication sa = shadowOf(app); Intent i;
        while ((i = sa.getNextStartedService()) != null) usluga(i);
        while ((i = sa.getNextStoppedService()) != null) zniszcz(i.getComponent().getClassName(), "stopService");
        for (Map.Entry<String, ServiceController<?>> e : new ArrayList<>(uslugi.entrySet())) if (shadowOf((Service) e.getValue().get()).isStoppedBySelf()) zniszcz(e.getKey(), "stopSelf");
        Activity a = akt.get(); ShadowActivity s = shadowOf(a); Object[] p = Akt.pytania.poll();
        if (p != null) { String[] q = (String[]) p[0]; int[] w = new int[q.length]; for (int k = 0; k < w.length; k++) { boolean nie = odmowy.contains(q[k]); if (!nie) sa.grantPermissions(q[k]); w[k] = nie ? -1 : 0; zdarzenia.add((nie ? "odmowa " : "zgoda ") + q[k].replaceAll(".*\\.", "")); } a.onRequestPermissionsResult((Integer) p[1], q, w); }
        ShadowActivity.IntentForResult r; while ((r = s.getNextStartedActivityForResult()) != null) { zdarzenia.add("otwarto " + r.intent.getAction()); if ("android.media.action.IMAGE_CAPTURE".equals(r.intent.getAction()) && aparat != null) { try (OutputStream o = a.getContentResolver().openOutputStream((Uri) r.intent.getParcelableExtra("output"))) { o.write(aparat); } s.receiveResult(r.intent, -1, new Intent()); } }
    }
    void usluga(Intent i) throws Exception {
        String k = i.getComponent().getClassName(); ServiceController<?> c = uslugi.get(k); boolean nowa = c == null;
        if (nowa) { c = Robolectric.buildService((Class<? extends Service>) Class.forName(k), i).create(); uslugi.put(k, c); zdarzenia.add("usługa działa " + k.replaceAll(".*\\.", "")); }
        ((Service) c.get()).onStartCommand(i, 0, 1);
    }
    void zniszcz(String k, String jak) { ServiceController<?> c = uslugi.remove(k); if (c != null) { c.destroy(); zdarzenia.add("usługa stop " + k.replaceAll(".*\\.", "") + " " + jak); } }

    void obsluz(HttpExchange x, String most) throws Exception {
        String p = x.getRequestURI().getPath(); byte[] cialo = bajty(x.getRequestBody()); if (x.getRequestMethod().equals("OPTIONS")) { x.getResponseHeaders().set("Access-Control-Allow-Headers", "*"); odp(x, 204, "text/plain", new byte[0]); return; } ShadowWebView w = shadowOf(web());
        if (p.equals("/plik")) { WebResourceResponse r = w.getWebViewClient().shouldInterceptRequest(web(), new Zadanie(new String(cialo, "UTF-8"))); if (r == null) odp(x, 599, "text/plain", new byte[0]); else { byte[] b = bajty(r.getData()); odp(x, r.getStatusCode() == 0 ? 200 : r.getStatusCode(), r.getMimeType() + (r.getEncoding() != null ? "; charset=" + r.getEncoding() : ""), b); } }
        else if (p.startsWith("/most/")) { JSONArray arg = new JSONArray(new String(cialo, "UTF-8")); Object m = w.getJavascriptInterface(most); for (Method z : m.getClass().getMethods()) if (z.getName().equals(p.substring(6)) && z.getParameterCount() == arg.length() && z.isAnnotationPresent(JavascriptInterface.class)) { z.setAccessible(true); Object[] v = new Object[arg.length()]; for (int i = 0; i < v.length; i++) { Class<?> t = z.getParameterTypes()[i]; v[i] = t == int.class ? (Object) arg.getInt(i) : t == double.class ? (Object) arg.getDouble(i) : t == boolean.class ? (Object) arg.getBoolean(i) : arg.isNull(i) ? null : arg.getString(i); } Object o = z.invoke(m, v); odp(x, 200, "application/json", new JSONArray().put(o == null ? JSONObject.NULL : o).toString().getBytes("UTF-8")); return; } throw new NoSuchMethodException(p + " " + arg); }
        else if (p.equals("/js")) { JSONArray l = new JSONArray(); JSONObject o = Ekran.skrypty.poll(10, TimeUnit.SECONDS); while (o != null) { l.put(o); o = Ekran.skrypty.poll(); } odp(x, 200, "application/json", l.toString().getBytes("UTF-8")); }
        else if (p.equals("/jsodp")) { JSONObject o = new JSONObject(new String(cialo, "UTF-8")); ValueCallback<String> c = Ekran.odpowiedzi.remove(o.getInt("n")); if (c != null) naGlownym(() -> { c.onReceiveValue(o.getString("w")); return null; }); odp(x, 200, "text/plain", new byte[0]); }
        else if (p.equals("/gotowa")) { naGlownym(() -> { w.getWebViewClient().onPageFinished(web(), "x"); return null; }); odp(x, 200, "text/plain", new byte[0]); }
        else { JSONObject o = new JSONObject(new String(cialo, "UTF-8")); Object r = o.getString("co").startsWith("siec") ? steruj(o) : naGlownym(() -> steruj(o)); odp(x, 200, "application/json", new JSONArray().put(r).toString().getBytes("UTF-8")); }
    }
    static boolean klasaJest(String n) { try { Class.forName(n); return true; } catch (ClassNotFoundException e) { return false; } }
    WebView web() { android.view.ViewGroup g = akt.get().findViewById(android.R.id.content); return szukajWeb(g); }
    static WebView szukajWeb(android.view.ViewGroup g) { for (int i = 0; i < g.getChildCount(); i++) { android.view.View v = g.getChildAt(i); if (v instanceof WebView) return (WebView) v; if (v instanceof android.view.ViewGroup) { WebView w = szukajWeb((android.view.ViewGroup) v); if (w != null) return w; } } return null; }

    Object steruj(JSONObject o) throws Exception {
        switch (o.getString("co")) {
            case "gps": { Location l = new Location("gps"); l.setLatitude(o.getDouble("lat")); l.setLongitude(o.getDouble("lon")); l.setAccuracy((float) o.optDouble("acc", 6)); l.setSpeed((float) o.optDouble("v", 1.2)); l.setTime(java.lang.System.currentTimeMillis() - o.optLong("wiek", 0)); l.setElapsedRealtimeNanos(SystemClock.elapsedRealtimeNanos() + o.optLong("skok", 0) * 1000000L); l.setTime(l.getTime() + o.optLong("skok", 0)); shadowOf((LocationManager) app.getSystemService("location")).simulateLocation(l); return true; }
            case "gpswyl": shadowOf((LocationManager) app.getSystemService("location")).setProviderEnabled("gps", !o.getBoolean("on")); return true;
            case "zgoda": if (o.getBoolean("on")) { odmowy.remove(o.getString("p")); shadowOf(app).grantPermissions(o.getString("p")); } else { odmowy.add(o.getString("p")); shadowOf(app).denyPermissions(o.getString("p")); } return true;
            case "pytaj": if (o.getBoolean("on")) odmowy.remove(o.getString("p")); else odmowy.add(o.getString("p")); return true;
            case "schowaj": akt.pause().stop(); return true;
            case "pokaz": akt.restart().start().resume(); return true;
            case "wstecz": akt.get().onBackPressed(); return true;
            case "link": akt.newIntent(new Intent(Intent.ACTION_VIEW, Uri.parse(o.getString("uri")))); return true;
            case "aparat": aparat = Base64.getDecoder().decode(o.getString("d")); return true;
            case "sieciowy": return true;
            case "siec": { Siec s = new Siec(o.getInt("port"), o.optInt("los", 1)); sieci.put(s.port, s); return s.port; }
            case "siecust": { for (Siec s : sieci.values()) { if (o.has("brak")) s.brakZasiegu(o.getBoolean("brak")); s.opoznienie = o.optInt("opoznienie", s.opoznienie); s.rozrzut = o.optInt("rozrzut", s.rozrzut); s.odmowa = o.optDouble("odmowa", s.odmowa); s.zerwanie = o.optDouble("zerwanie", s.zerwanie); s.zgubOdpowiedz = o.optDouble("zgub", s.zgubOdpowiedz); s.bajtowNaSek = o.optInt("bajtow", s.bajtowNaSek); } return true; }
            case "stan": { JSONArray n = new JSONArray(), z = new JSONArray(), u = new JSONArray(); for (Notification q : shadowOf((NotificationManager) app.getSystemService("notification")).getAllNotifications()) n.put(q.extras.getString("android.title") + " | " + q.extras.getCharSequence("android.text")); for (JobInfo j : ((JobScheduler) app.getSystemService("jobscheduler")).getAllPendingJobs()) z.put(new JSONObject().put("id", j.getId()).put("siec", j.getNetworkType()).put("okres", j.isPeriodic() ? j.getIntervalMillis() : 0)); for (ServiceController<?> c : uslugi.values()) u.put(c.get().getClass().getSimpleName() + (shadowOf((Service) c.get()).getLastForegroundNotification() != null ? "+pasek" : "")); JSONArray pr = new JSONArray(); for (JobService q : prace) pr.put(!shadowOf(q).getIsJobFinished() ? "trwa" : shadowOf(q).getIsRescheduleNeeded() ? "ponow" : "gotowe"); return new JSONObject().put("prace", pr).put("powiadomienia", n).put("zadania", z).put("uslugi", u).put("zdarzenia", new JSONArray(zdarzenia)); }
            case "zadania": { int n = 0; for (JobInfo j : new ArrayList<>(((JobScheduler) app.getSystemService("jobscheduler")).getAllPendingJobs())) if (o.optInt("id", j.getId()) == j.getId()) { Class<?> k = Class.forName(j.getService().getClassName()); JobService js = (JobService) Robolectric.buildService((Class<? extends Service>) k).create().get(); JobParameters jp = org.robolectric.shadow.api.Shadow.newInstanceOf(JobParameters.class); js.onStartJob(jp); prace.add(js); n++; } return n; }
            case "ubij": { // system zabija proces: znika pamięć i usługi, zostają pliki i zaplanowane zadania
                uslugi.clear(); if (!klasaJest(pakiet + ".Core")) { Class<?> u = Class.forName(pakiet + ".Usluga"); java.lang.reflect.Field r = u.getDeclaredField("rdzen"); r.setAccessible(true); Method st = r.get(null).getClass().getMethod("stop"); st.setAccessible(true); st.invoke(r.get(null)); for (String f : new String[]{"rdzen", "ja", "ekran", "wifi"}) { java.lang.reflect.Field q = u.getDeclaredField(f); q.setAccessible(true); q.set(null, null); } ((NotificationManager) app.getSystemService("notification")).cancelAll(); return true; }
                Class<?> k = Class.forName(pakiet + ".Core"); for (String f : new String[]{"net", "sos"}) try { java.lang.reflect.Field q = k.getDeclaredField(f); q.setAccessible(true); ((ExecutorService) q.get(null)).shutdownNow(); q.set(null, null); } catch (NoSuchFieldException e) { }
                for (String f : new String[]{"visible", "serviceRunning", "sosRunning"}) try { java.lang.reflect.Field q = k.getDeclaredField(f); q.setAccessible(true); q.set(null, false); } catch (NoSuchFieldException e) { } java.lang.reflect.Field q = k.getDeclaredField("engine"); q.setAccessible(true); q.set(null, null); shadowOf((NotificationManager) app.getSystemService("notification")).getAllNotifications(); ((NotificationManager) app.getSystemService("notification")).cancelAll(); return true; }
            case "otworz": { akt = Robolectric.buildActivity((Class<? extends Activity>) Class.forName(java.lang.System.getProperty("klasa"))); akt.setup(); return true; }
            case "usluga": { ServiceController<?> c = Robolectric.buildService((Class<? extends Service>) Class.forName(pakiet + "." + o.getString("k"))).create(); uslugi.put(c.get().getClass().getName(), c); return ((Service) c.get()).onStartCommand(null, 0, 9); }
            case "koniec": koniec = true; return true;
        } throw new IllegalArgumentException(o.toString());
    }
}
