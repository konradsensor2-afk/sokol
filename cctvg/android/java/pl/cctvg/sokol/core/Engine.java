package pl.cctvg.sokol.core;

import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.RandomAccessFile;
import java.net.URLDecoder;
import java.net.URLEncoder;
import java.security.GeneralSecurityException;
import java.security.SecureRandom;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.HashMap;
import java.util.HashSet;
import java.util.Iterator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import javax.crypto.Mac;
import javax.crypto.spec.SecretKeySpec;
import pl.cctvg.sokol.core.Net;

/* loaded from: classes.dex */
public class Engine {
    public static final int BATCH = 200;
    private static final long FILM_MAX = 40000000;
    public static final int FILM_SECONDS = 60;
    static final int ITER = 600000;
    public static final int MAX_POINTS = 20000;
    static final String NET = "Brak połączenia z serwerem Sokół. Sprawdź internet albo sieć Wi‑Fi.";
    private Map<String, Object> acc;
    private final File accFile;
    private final Base64Coder coder;
    private volatile Map<String, Object> codes;
    private long denied;
    private final File dir;
    private boolean echo;
    private String late;
    private long lastPointSave;
    private int epoch;
    private final File file;
    private int filmSec;
    private long lastHome;
    private long lastMove;
    private long lastSearch;
    private long lastSubmit;
    private byte[] poster;
    private volatile boolean searched;
    private volatile boolean searching;
    private Map<String, Object> st;
    private final Object syncLock = new Object();
    private volatile boolean online = true;
    public Finder finder = new Finder();
    private volatile List<Map<String, Object>> found = new ArrayList();

    public interface Base64Coder {
        String encode(byte[] bArr);
    }

    public Engine(File file, Base64Coder base64Coder) {
        this.dir = file;
        this.coder = base64Coder;
        file.mkdirs();
        this.file = new File(file, "stan.json");
        this.accFile = new File(file, "konto.json");
        this.st = load(this.file);
        this.acc = load(this.accFile);
        if (s("deviceId").length() == 0) {
            this.st.put("deviceId", random(12));
            save();
        }
    }

    private String a(String str) {
        return Json.str(this.acc.get(str));
    }

    private void apply(Map<String, Object> map) {
        Map<String, Object> obj = Json.obj(map.get("op"));
        this.st.put("status", Json.str(map.get("status")));
        this.st.put("call", Json.str(map.get("call")));
        this.st.put("formation", map.get("formation"));
        this.st.put("rank", Json.str(map.get("rank")));
        if (Json.flag(map.get("member"))) {
            this.st.put("member", true);
        }
        this.st.put("opCode", Json.str(obj.get("code")));
        this.st.put("opStatus", Json.str(obj.get("status")));
        this.st.put("goal", Json.str(obj.get("goal")));
        this.st.put("chatAll", Boolean.valueOf(!Boolean.FALSE.equals(map.get("chatAll"))));
        if (map.get("formations") != null) {
            this.st.put("formations", map.get("formations"));
        }
        if (map.get("plan") != null) {
            this.st.put("plan", map.get("plan"));
        }
        this.st.put("planVer", map.get("planVer"));
        if (map.get("orders") instanceof List) {
            orders(Json.arr(map.get("orders")));
        }
        if (map.get("ordTag") != null) {
            this.st.put("ordTag", map.get("ordTag"));
        }
        this.st.remove("error");
        List<Object> list = list("messages");
        HashSet hashSet = new HashSet();
        Iterator<Object> it = list.iterator();
        while (it.hasNext()) {
            hashSet.add(Json.obj(it.next()).get("id"));
        }
        long n = n("since");
        Iterator<Object> it2 = Json.arr(map.get("messages")).iterator();
        while (it2.hasNext()) {
            Map<String, Object> obj2 = Json.obj(it2.next());
            if (!(list.size() >= 300 && Json.num(obj2.get("t")) <= Json.num(Json.obj(list.get(0)).get("t"))) && !hashSet.contains(obj2.get("id"))) {
                list.add(Json.map("id", obj2.get("id"), "n", Long.valueOf(next("msgN")), "from", obj2.get("from"), "fm", obj2.get("fm"), "text", obj2.get("text"), "prio", obj2.get("prio"), "t", obj2.get("t"), "mine", obj2.get("mine"), "ch", obj2.get("ch")));
            }
            n = Math.max(n, (long) Json.num(obj2.get("n")));
        }
        while (list.size() > 300) {
            list.remove(0);
        }
        this.st.put("since", Long.valueOf(n));
        if (!this.st.containsKey("notified")) {
            this.st.put("notified", Long.valueOf(n("msgN")));
        }
        for (Object obj3 : Json.arr(map.get("sos"))) {
            if (Json.flag(Json.obj(obj3).get("acked"))) {
                mark(Json.str(Json.obj(obj3).get("clientId")), "potwierdzone przez dowódcę");
            }
        }
        save();
    }

    /** Wersja tej aplikacji, ustawia ją Core. */
    public static volatile String wersja = "";
    private Map<String, Object> apk;

    private void nowaApka(String baza, Object o) {
        Map<String, Object> m = Json.obj(o);
        int port = (int) Json.num(m.get("port"));
        String w = Json.str(m.get("wersja"));
        this.apk = w.matches("\\d{1,4}(\\.\\d{1,4}){1,3}") && port > 0 && port < 65536 ? Json.map("wersja", w, "url", "http://" + java.net.URI.create(baza).getHost() + ":" + port + "/pobierz") : null;
    }

    /** Adres strony z nowszą aplikacją albo null. W trakcie akcji i przy SOS telefon nie zawraca tym głowy. */
    public synchronized String nowaWersja() {
        if (this.apk == null || !nowsza(Json.str(this.apk.get("wersja")), wersja) || sharing() || hasPending() || sosState() != 0 || (joined() && !"planowana".equals(s("opStatus")) && !"zakończona".equals(s("opStatus")))) {
            return null;
        }
        return Json.str(this.apk.get("url"));
    }

    static boolean nowsza(String a, String b) {
        String[] x = a.split("\\."), y = b.split("\\.");
        for (int i = 0; i < Math.max(x.length, y.length); i++) {
            int p = i < x.length ? Integer.parseInt(x[i]) : 0, q = i < y.length && y[i].matches("\\d{1,4}") ? Integer.parseInt(y[i]) : 0;
            if (p != q) {
                return p > q;
            }
        }
        return false;
    }

    private static boolean badPin(String str) {
        return (str == null || str.matches("[0-9a-fA-F]{64}")) ? false : true;
    }

    private static String base(String str) {
        while (str.endsWith("/")) {
            str = str.substring(0, str.length() - 1);
        }
        return str;
    }

    private volatile int filmPart = 65536;

    private File draft() {
        return new File(this.dir, "film-szkic.webm");
    }

    private void films(String str, String str2, String str3, int i) throws IOException {
        long currentTimeMillis = 8000 + System.currentTimeMillis();
        while (System.currentTimeMillis() < currentTimeMillis) {
            Map<String, Object> obj;
            String str4;
            File file;
            long num;
            long min;
            synchronized (this) {
                if (i != this.epoch || list("films").isEmpty() || !list("outbox").isEmpty()) {
                    return;
                }
                obj = Json.obj(list("films").get(0));
                str4 = Json.str(obj.get("id"));
                file = new File(this.dir, "film-" + str4 + ".webm");
                num = (long) Json.num(obj.get("size"));
                min = Math.min((long) Json.num(obj.get("sent")), num);
            }
            byte[] bArr;
            try {
                RandomAccessFile randomAccessFile = new RandomAccessFile(file, "r");
                try {
                    randomAccessFile.seek(min);
                    bArr = new byte[(int) Math.min(this.filmPart, randomAccessFile.length() - min)];
                    randomAccessFile.readFully(bArr);
                } finally {
                    randomAccessFile.close();
                }
            } catch (IOException | RuntimeException e) {
                // tylko błąd odczytu pliku; zerwana sieć (niżej) filmu nie kasuje
                synchronized (this) {
                    if (i != this.epoch) {
                        return;
                    }
                    list("films").remove(obj);
                    file.delete();
                    mark(str4, "dotarło, ale film utracony");
                    save();
                }
                continue;
            }
            long currentTimeMillis2 = System.currentTimeMillis();
            Net.Reply put;
            try {
                put = Net.put(str + "/api/film/" + str4 + "?at=" + min, str2, str3, bArr);
            } catch (IOException e) {
                this.filmPart = Math.max(this.filmPart / 2, 8192); // rwące się łącze: następnym razem mniejszy kawałek
                throw e;
            }
            long currentTimeMillis3 = System.currentTimeMillis() - currentTimeMillis2;
            if (currentTimeMillis3 < 700) {
                this.filmPart = Math.min(this.filmPart * 2, 1048576);
            } else if (currentTimeMillis3 > 2500) {
                this.filmPart = Math.max(this.filmPart / 2, 8192);
            }
            synchronized (this) {
                if (i != this.epoch || put.code == 401) {
                    return;
                }
                if (put.code == 410) {
                    wipe(put.error());
                    return;
                }
                if (put.code == 404) {
                    list("films").remove(obj);
                    list("films").add(obj);
                    save();
                    return;
                }
                boolean z = put.code == 400;
                boolean flag = Json.flag(Json.obj(put.body).get("done"));
                if (put.code != 200 && !z) {
                    this.st.put("error", put.error());
                    return;
                }
                if (z || flag) {
                    list("films").remove(obj);
                    file.delete();
                    mark(str4, z ? "dotarło, film odrzucony" : "dotarło z filmem");
                } else {
                    long num2 = (long) Json.num(Json.obj(put.body).get("at"));
                    obj.put("sent", Long.valueOf(num2));
                    mark(str4, "dotarło, wysyłam film: " + ((num2 * 100) / num) + "%");
                }
                save();
            }
        }
    }

    private boolean flush(String str, String str2, String str3, int i) throws IOException {
        while (true) {
            Map<String, Object> obj;
            LinkedHashMap linkedHashMap;
            synchronized (this) {
                if (i != this.epoch) {
                    return false;
                }
                if (list("outbox").isEmpty()) {
                    return true;
                }
                obj = Json.obj(list("outbox").get(0));
                linkedHashMap = new LinkedHashMap(Json.obj(obj.get("body")));
                String str4 = Json.str(obj.get("photo"));
                if (str4.length() > 0) {
                    try {
                        linkedHashMap.put("photo", this.coder.encode(Net.all(new FileInputStream(new File(this.dir, str4)))));
                    } catch (IOException e) {
                        linkedHashMap.put("note", linkedHashMap.get("note") + " (zdjęcie utracone)");
                    }
                }
                linkedHashMap.put("now", Long.valueOf(System.currentTimeMillis()));
            }
            Net.Reply call = Net.call(str + "/api/" + obj.get("kind"), str2, str3, Json.write(linkedHashMap));
            synchronized (this) {
                if (i != this.epoch) {
                    return false;
                }
                if (call.code == 401) {
                    return false;
                }
                if (call.code == 410) {
                    wipe(call.error());
                    return false;
                }
                boolean z = call.code == 400 || call.code == 413 || (call.code == 403 && "message".equals(obj.get("kind")))
                        || (call.code == 404 && "odpowiedz".equals(obj.get("kind")));
                if (call.code >= 500 && !"sos".equals(obj.get("kind"))) {
                    // jedno trudne zgłoszenie nie może zatrzymać całej kolejki
                    int tries = (int) Json.num(obj.get("tries")) + 1;
                    obj.put("tries", Integer.valueOf(tries));
                    if (tries % 3 == 0 && list("outbox").remove(obj)) {
                        list("outbox").add(obj);
                    }
                    save();
                }
                if (call.code != 200 && !z) {
                    this.st.put("error", call.error());
                    return false;
                }
                if (!list("outbox").remove(obj)) {
                    continue;
                }
                String str5 = Json.str(obj.get("photo"));
                if (str5.length() > 0) {
                    new File(this.dir, str5).delete();
                }
                Map<String, Object> obj2 = Json.obj(obj.get("body"));
                File file = new File(this.dir, "film-" + obj.get("clientId") + ".webm");
                if (obj2.containsKey("film")) {
                    if (z) {
                        file.delete();
                    } else {
                        list("films").add(Json.map("id", obj.get("clientId"), "size", obj2.get("film"), "sent", 0L));
                    }
                }
                mark(Json.str(obj.get("clientId")), z ? "odrzucone: " + call.error() : "sos".equals(obj.get("kind")) ? "dotarło, czeka na potwierdzenie" : "dotarło");
                if ("message".equals(obj.get("kind")) && !z) {
                    this.echo = true;
                }
                save();
            }
        }
    }

    private static void go(Map<String, Object> map, String str) {
        map.put("url", str);
        map.put("since", 0L);
        map.put("planVer", 0L);
        map.put("ordTag", "");
    }

    private List<Object> list(String str) {
        Object obj = this.st.get(str);
        if (!(obj instanceof List)) {
            obj = new ArrayList();
            this.st.put(str, obj);
        }
        return Json.arr(obj);
    }

    private static Map<String, Object> load(File file) {
        try {
            return Json.obj(Json.parse(new String(Net.all(new FileInputStream(file)), "UTF-8")));
        } catch (Exception e) {
            return new LinkedHashMap();
        }
    }

    private void localSync() {
        String a;
        String a2;
        boolean z;
        boolean z2;
        long currentTimeMillis = System.currentTimeMillis();
        synchronized (this) {
            a = a("url");
            a2 = a("fp");
            z = a.length() > 0;
            z2 = Json.str(Json.obj(this.acc.get("local")).get("error")).length() > 0;
        }
        if (!z) {
            if (!this.found.isEmpty() || currentTimeMillis - this.lastSearch <= 30000) {
                return;
            }
            search();
            return;
        }
        if (z2 || currentTimeMillis - this.lastSubmit < 15000) {
            return;
        }
        submitLocal();
        if (this.online) {
            return;
        }
        moved(a, a2);
    }

    private void mark(String str, String str2) {
        Iterator<Object> it = list("sent").iterator();
        while (it.hasNext()) {
            Map<String, Object> obj = Json.obj(it.next());
            if (str.equals(obj.get("clientId"))) {
                obj.put("state", str2);
            }
        }
    }

    private void moved(String str, String str2) {
        long currentTimeMillis = System.currentTimeMillis();
        if (str2 == null || str2.length() == 0 || !Finder.local(str) || currentTimeMillis - this.lastMove < 60000) {
            return;
        }
        this.lastMove = currentTimeMillis;
        for (Map<String, Object> map : this.finder.scan()) {
            if (str2.equalsIgnoreCase(Json.str(map.get("fp")))) {
                synchronized (this) {
                    if (str2.equalsIgnoreCase(a("fp"))) {
                        this.acc.put("url", map.get("url"));
                        this.acc.put("home", map.get("url"));
                        saveAcc();
                    }
                    if (str2.equalsIgnoreCase(s("fp"))) {
                        this.st.put("url", map.get("url"));
                        this.st.put("home", map.get("url"));
                        save();
                    }
                }
                this.lastMove = 0L;
                return;
            }
        }
    }

    private long n(String str) {
        return (long) Json.num(this.st.get(str));
    }

    private long next(String str) {
        long n = n(str) + 1;
        this.st.put(str, Long.valueOf(n));
        return n;
    }

    private static boolean onBackup(Map<String, Object> map) {
        String str = Json.str(map.get("home"));
        return str.length() > 0 && !str.equals(Json.str(map.get("url")));
    }

    private String openGroup(Map<String, String> map) {
        String str = map.get("u");
        String str2 = map.get("f");
        String str3 = map.get("g");
        if (str == null || str3 == null || !str.startsWith("https://") || badPin(str2) || str3.length() < 16) {
            return "To nie jest kod SOKÓŁ.";
        }
        String base = base(str);
        synchronized (this) {
            if (hasAccount() && (str2 != null ? !str2.equalsIgnoreCase(a("fp")) : a("fp").length() > 0)) {
                return "Jesteś zalogowany na innym serwerze. Najpierw się wyloguj.";
            }
        }
        try {
            Net.Reply call = Net.call(base + "/api/konto/sprawdz", str2, null, Json.write(Json.map("group", str3)));
            if (call.code != 200) {
                return call.error();
            }
            synchronized (this) {
                this.acc.put("url", base);
                this.acc.put("home", base);
                this.acc.remove("alts");
                this.acc.put("fp", str2);
                this.acc.put("group", str3);
                this.acc.put("ranks", Json.obj(call.body).get("ranks"));
                this.acc.remove("error");
                this.acc.remove("note");
                this.acc.put("name", "");
                this.online = true;
                saveAcc();
            }
            if (hasLocal()) {
                return submitLocal();
            }
            return null;
        } catch (IOException e) {
            return NET;
        }
    }

    private void orders(List<Object> list) {
        Iterator<Object> it = list.iterator();
        while (it.hasNext()) {
            Map<String, Object> obj = Json.obj(it.next());
            Iterator<Object> it2 = list("outbox").iterator();
            while (it2.hasNext()) {
                Map<String, Object> obj2 = Json.obj(it2.next());
                Map<String, Object> obj3 = Json.obj(obj2.get("body"));
                if ("odpowiedz".equals(obj2.get("kind")) && Json.str(obj.get("id")).equals(obj3.get("order"))) {
                    obj.put("state", obj3.get("state"));
                }
            }
        }
        this.st.put("orders", new ArrayList(list));
    }

    private static boolean other(Map<String, Object> map) {
        ArrayList arrayList = new ArrayList();
        String str = Json.str(map.get("url"));
        String str2 = Json.str(map.get("home"));
        if (str2.length() > 0) {
            arrayList.add(str2);
        }
        for (Object obj : Json.arr(map.get("alts"))) {
            if (!arrayList.contains(obj)) {
                arrayList.add(Json.str(obj));
            }
        }
        if (arrayList.size() < 2) {
            return false;
        }
        int indexOf = (arrayList.indexOf(str) + 1) % arrayList.size();
        go(map, (String) arrayList.get(indexOf));
        return indexOf != 0;
    }

    static Map<String, String> params(String str) {
        HashMap hashMap = new HashMap();
        String trim = str.trim();
        int indexOf = trim.indexOf(35);
        if (indexOf < 0) {
            indexOf = trim.indexOf(63);
        }
        if (indexOf >= 0) {
            trim = trim.substring(indexOf + 1);
        }
        String[] split = trim.split("&");
        for (String str2 : split) {
            int indexOf2 = str2.indexOf(61);
            if (indexOf2 > 0) {
                try {
                    hashMap.put(str2.substring(0, indexOf2), URLDecoder.decode(str2.substring(indexOf2 + 1), "UTF-8"));
                } catch (Exception e) {
                    hashMap.remove(str2.substring(0, indexOf2));
                }
            }
        }
        return hashMap;
    }

    private boolean patience(Map<String, Object> map) {
        if (Json.arr(map.get("alts")).isEmpty()) {
            return false;
        }
        long currentTimeMillis = System.currentTimeMillis();
        if (this.denied == 0) {
            this.denied = currentTimeMillis;
        }
        if (onBackup(map)) {
            go(map, Json.str(map.get("home")));
        }
        return currentTimeMillis - this.denied < 30000;
    }

    static byte[] pbkdf2(byte[] bArr, byte[] bArr2, int i) throws GeneralSecurityException {
        Mac mac = Mac.getInstance("HmacSHA256");
        mac.init(new SecretKeySpec(bArr, "HmacSHA256"));
        mac.update(bArr2);
        byte[] doFinal = mac.doFinal(new byte[]{0, 0, 0, 1});
        byte[] bArr3 = (byte[]) doFinal.clone();
        for (int i2 = 1; i2 < i; i2++) {
            mac.update(doFinal);
            mac.doFinal(doFinal, 0);
            for (int i3 = 0; i3 < bArr3.length; i3++) {
                bArr3[i3] = (byte) (bArr3[i3] ^ doFinal[i3]);
            }
        }
        return bArr3;
    }

    /** Wysyła zaległe pozycje paczkami po 200, najwyżej 20 paczek na raz. */
    private void points(String url, String fp, String secret, int myEpoch) throws IOException {
        for (int round = 0; round < 20; round++) {
            List<Object> batch;
            synchronized (this) {
                List<Object> all = list("points");
                if (myEpoch != this.epoch || all.isEmpty() || sosWaiting()) {
                    return;
                }
                batch = new ArrayList<>(all.subList(0, Math.min(BATCH, all.size())));
            }
            Net.Reply call = Net.call(url + "/api/positions", fp, secret, Json.write(Json.map("points", batch, "now", Long.valueOf(System.currentTimeMillis()))));
            synchronized (this) {
                if (myEpoch != this.epoch || call.code == 401) {
                    return;
                }
                if (call.code == 410) {
                    wipe(call.error());
                    return;
                }
                if (call.code != 200) {
                    this.st.put("error", call.error());
                    return;
                }
                long ack = (long) Json.num(Json.obj(call.body).get("ack"));
                List<Object> all = list("points");
                int before = all.size();
                Iterator<Object> it = all.iterator();
                while (it.hasNext()) {
                    if ((long) Json.num(Json.obj(it.next()).get("seq")) <= ack) {
                        it.remove();
                    }
                }
                this.st.put("sentPoints", Long.valueOf(n("sentPoints") + before - all.size()));
                save();
                if (before == all.size()) {
                    return;
                }
            }
        }
    }

    private Map<String, Object> position(Map<String, Object> map, boolean any) {
        Map<String, Object> obj = Json.obj(this.st.get("fix"));
        long age = System.currentTimeMillis() - (long) Json.num(obj.get("t"));
        if (obj.size() > 0 && (age < 300000 || any)) {
            map.put("lat", obj.get("lat"));
            map.put("lon", obj.get("lon"));
            map.put("acc", obj.get("acc"));
            map.put("fixAge", Long.valueOf(Math.max(0, age / 1000)));
        }
        return map;
    }

    /** 0 = nic do pilnowania, 1 = SOS czeka na zasięg, 2 = SOS dotarł, dowódca jeszcze nie potwierdził. */
    public synchronized int sosState() {
        int state = 0;
        if (!joined()) {
            return 0;
        }
        if (sosWaiting()) {
            return 1;
        }
        for (Object o : list("sent")) {
            Map<String, Object> m = Json.obj(o);
            if ("sos".equals(m.get("kind")) && Json.str(m.get("state")).startsWith("dotarło") && Math.abs(System.currentTimeMillis() - (long) Json.num(m.get("t"))) < 7200000) {
                state = 2;
            }
        }
        return state;
    }

    /** Czy w telefonie są dane, które jeszcze nie dotarły do centrum. */
    public synchronized boolean hasPending() {
        return joined() && pending();
    }

    /** Czy warto zaglądać do centrum przy zamkniętej aplikacji. */
    public synchronized boolean needsCheck() {
        return joined() || hasAccount() || hasLocal();
    }

    private boolean sosWaiting() {
        for (Object o : list("outbox")) {
            if ("sos".equals(Json.obj(o).get("kind"))) {
                return true;
            }
        }
        return false;
    }

    /** SOS omija kolejkę: idzie od razu, równolegle do zdjęć i filmów, na każdy znany adres centrum. */
    public void sosNow() {
        List<Map<String, Object>> waiting = new ArrayList<>();
        List<String> urls = new ArrayList<>();
        String fp;
        String secret;
        int myEpoch;
        synchronized (this) {
            for (Object o : list("outbox")) {
                if ("sos".equals(Json.obj(o).get("kind"))) {
                    waiting.add(Json.obj(o));
                }
            }
            if (waiting.isEmpty()) {
                return;
            }
            urls.add(s("url"));
            urls.add(s("home"));
            for (Object o : Json.arr(this.st.get("alts"))) {
                urls.add(Json.str(o));
            }
            fp = s("fp").length() == 0 ? null : s("fp");
            secret = s("secret");
            myEpoch = this.epoch;
        }
        HashSet<String> tried = new HashSet<>();
        for (Map<String, Object> sos : waiting) {
            tried.clear();
            for (String url : urls) {
                if (url.length() == 0 || !tried.add(url)) {
                    continue;
                }
                try {
                    LinkedHashMap<String, Object> body = new LinkedHashMap<>(Json.obj(sos.get("body")));
                    body.put("now", Long.valueOf(System.currentTimeMillis()));
                    Net.Reply r = Net.call(url + "/api/sos", fp, secret, Json.write(body));
                    if (r.code != 200) {
                        continue;
                    }
                    synchronized (this) {
                        if (myEpoch != this.epoch) {
                            return;
                        }
                        if (list("outbox").remove(sos)) {
                            mark(Json.str(sos.get("clientId")), "dotarło, czeka na potwierdzenie");
                            save();
                        }
                    }
                    break;
                } catch (IOException e) {
                    // następny adres, a potem kolejna próba za sekundę
                }
            }
        }
    }

    private void queue(String str, Map<String, Object> map, String str2, String str3, boolean z) {
        String str4 = (String) map.get("clientId");
        List<Object> list = list("outbox");
        Map<String, Object> map2 = Json.map("kind", str, "clientId", str4, "body", map, "photo", str3);
        if (z) {
            list.add(0, map2);
        } else {
            list.add(map2);
        }
        List<Object> list2 = list("sent");
        list2.add(Json.map("kind", str, "clientId", str4, "label", str2, "t", Long.valueOf(System.currentTimeMillis()), "state", "czeka", "to", map.get("to"), "text", map.get("text")));
        while (list2.size() > 100) {
            list2.remove(0);
        }
        save();
    }

    private static String random(int i) {
        byte[] bArr = new byte[i];
        new SecureRandom().nextBytes(bArr);
        StringBuilder sb = new StringBuilder();
        for (byte b : bArr) {
            sb.append(String.format("%02x", Integer.valueOf(b & 255)));
        }
        return sb.toString();
    }

    private boolean pending() {
        return !list("outbox").isEmpty() || !list("points").isEmpty() || !list("films").isEmpty();
    }

    private String s(String str) {
        return Json.str(this.st.get(str));
    }

    private void save() {
        write(this.file, this.st);
    }

    private void saveAcc() {
        write(this.accFile, this.acc);
    }

    private static void servers(Map<String, Object> map, String str, Object obj) {
        Map<String, Object> obj2 = Json.obj(obj);
        String str2 = Json.str(obj2.get("glowny"));
        List<Object> arr = Json.arr(obj2.get("zapas"));
        if (str2.length() > 0) {
            str = str2;
        }
        map.put("home", str);
        if (arr.isEmpty()) {
            return;
        }
        map.put("alts", arr);
    }

    private boolean session(String str, String str2, String str3, int i) throws IOException {
        long n;
        long n2;
        String s;
        synchronized (this) {
            n = n("since");
            n2 = n("planVer");
            s = s("ordTag");
        }
        Net.Reply call = Net.call(str + "/api/session?since=" + n + "&plan=" + n2 + "&rozkazy=" + URLEncoder.encode(s, "UTF-8"), str2, str3, null);
        this.online = true;
        synchronized (this) {
            if (i != this.epoch) {
                return false;
            }
            if (call.code == 401 && patience(this.st)) {
                save();
                return false;
            }
            if (call.code == 410 && Json.flag(Json.obj(call.body).get("late")) && pending()) {
                this.late = call.error();
                this.st.put("opStatus", "zakończona");
                this.st.put("sharing", false);
                this.st.put("error", "Akcja zakończona. Wysyłam zaległe dane, nie wyłączaj telefonu.");
                save();
                return true;
            }
            if (call.code == 401 || call.code == 403 || call.code == 410) {
                wipe(call.error());
                return false;
            }
            this.late = null;
            this.denied = 0L;
            if (call.code != 200) {
                this.st.put("error", call.error());
                return false;
            }
            servers(this.st, str, Json.obj(call.body).get("serwery"));
            nowaApka(str, Json.obj(call.body).get("apk"));
            apply(Json.obj(call.body));
            return true;
        }
    }

    private void signOut(String str) {
        this.acc.remove("token");
        this.acc.remove("profile");
        this.acc.remove("op");
        this.acc.remove("joined");
        this.acc.remove("number");
        this.acc.remove("newOp");
        this.acc.remove("seenOp");
        this.codes = null;
        this.denied = 0L;
        this.acc.put("note", str);
        saveAcc();
    }

    private String signedIn(Net.Reply reply, String str) {
        if (reply.code != 200) {
            return reply.error();
        }
        synchronized (this) {
            Map<String, Object> obj = Json.obj(reply.body);
            Map<String, Object> obj2 = Json.obj(obj.get("profile"));
            this.acc.put("token", Json.str(obj.get("token")));
            this.acc.put("profile", obj2);
            this.acc.put("number", Json.str(obj2.get("number")));
            this.acc.put("lastNumber", Json.str(obj2.get("number")));
            this.acc.remove("error");
            this.acc.remove("seenOp");
            this.acc.remove("group");
            this.acc.remove("local");
            this.found = new ArrayList();
            this.acc.put("note", str == null ? "Twój numer członka: " + Json.str(obj2.get("number")) + ". Zapisz go – służy do logowania." : "");
            saveAcc();
        }
        accountSync();
        return null;
    }

    private void syncOp() {
        String s;
        String s2;
        String s3;
        int i;
        boolean z;
        tryHome(true);
        synchronized (this) {
            s = s("url");
            s2 = s("fp");
            if (s2.length() == 0) {
                s2 = null;
            }
            s3 = s("secret");
            i = this.epoch;
            this.echo = false;
        }
        try {
            if (session(s, s2, s3, i)) {
                if ("aktywny".equals(status()) && flush(s, s2, s3, i)) {
                    points(s, s2, s3, i);
                    films(s, s2, s3, i);
                }
                synchronized (this) {
                    if (this.late != null && i == this.epoch) {
                        if (!pending()) {
                            wipe(this.late + " Wszystkie zaległe dane dotarły.");
                        }
                        return;
                    }
                }
                synchronized (this) {
                    z = this.echo && i == this.epoch;
                }
                if (z) {
                    session(s, s2, s3, i);
                }
            }
        } catch (IOException e) {
            this.online = false;
            synchronized (this) {
                if (i != this.epoch) {
                    return;
                }
                boolean other = other(this.st);
                save();
                if (other) {
                    return;
                }
            }
            moved(s, s2); // przeszukuje sieć do 12 s, więc nigdy pod blokadą
        }
    }

    private void tryHome(boolean z) {
        long currentTimeMillis = System.currentTimeMillis();
        String str;
        String str2;
        String[] strArr;
        synchronized (this) {
            Map<String, Object> map = z ? this.st : this.acc;
            if (!onBackup(map) || currentTimeMillis - this.lastHome < 20000) {
                return;
            }
            this.lastHome = currentTimeMillis;
            str = Json.str(map.get("home"));
            str2 = Json.str(map.get("fp"));
            strArr = new String[1];
        }
        try {
            Net.look(str + "/centrum", strArr);
            if (str2.equalsIgnoreCase(strArr[0])) {
                synchronized (this) {
                    if (z) {
                        go(this.st, str);
                        save();
                    } else {
                        go(this.acc, str);
                        saveAcc();
                    }
                }
            }
        } catch (IOException e) {
        }
    }

    private void write(File file, Map<String, Object> map) {
        try {
            File file2 = new File(this.dir, file.getName() + ".tmp");
            FileOutputStream fileOutputStream = new FileOutputStream(file2);
            fileOutputStream.write(Json.write(map).getBytes("UTF-8"));
            fileOutputStream.getFD().sync();
            fileOutputStream.close();
            if (file2.renameTo(file)) {
                return;
            }
            file.delete();
            file2.renameTo(file);
        } catch (IOException e) {
        }
    }

    public void accountSync() {
        tryHome(false);
        String a;
        String a2;
        String a3;
        synchronized (this) {
            if (!hasAccount()) {
                return;
            }
            a = a("url");
            a2 = a("fp");
            a3 = a("token");
        }
        try {
            Net.Reply call = Net.call(a + "/api/konto", a2, a3, null);
            this.online = true;
            synchronized (this) {
                if (a3.equals(a("token"))) {
                    if (call.code == 401 && patience(this.acc)) {
                        saveAcc();
                        return;
                    }
                    if (call.code == 401 || call.code == 403) {
                        signOut(call.error());
                        return;
                    }
                    this.denied = 0L;
                    if (call.code != 200) {
                        this.acc.put("error", call.error());
                        return;
                    }
                    Map<String, Object> obj = Json.obj(call.body);
                    servers(this.acc, a, obj.get("serwery"));
                    nowaApka(a, obj.get("apk"));
                    this.acc.put("profile", obj.get("profile"));
                    this.acc.put("op", obj.get("op"));
                    this.acc.put("joined", obj.get("joined"));
                    this.acc.put("funcs", obj.get("funcs"));
                    this.acc.put("ranks", obj.get("ranks"));
                    this.acc.remove("error");
                    String str = Json.str(Json.obj(obj.get("op")).get("code"));
                    if (str.length() > 0 && !str.equals(a("seenOp"))) {
                        this.acc.put("seenOp", str);
                        if (!joined()) {
                            this.acc.put("newOp", str);
                        }
                    }
                    saveAcc();
                }
            }
        } catch (IOException e) {
            this.online = false;
            synchronized (this) {
                boolean other = other(this.acc);
                saveAcc();
                if (other) {
                    return;
                }
            }
            moved(a, a2);
        }
    }

    public synchronized void addPoint(long j, double d, double d2, double d3, double d4, Double d5) {
        this.st.put("fix", Json.map("t", Long.valueOf(j), "lat", Double.valueOf(d), "lon", Double.valueOf(d2), "acc", Double.valueOf(d3)));
        if (sharing() && "aktywny".equals(s("status"))) {
            long n = n("seq") + 1;
            this.st.put("seq", Long.valueOf(n));
            List<Object> list = list("points");
            list.add(Json.map("seq", Long.valueOf(n), "t", Long.valueOf(j), "lat", Double.valueOf(d), "lon", Double.valueOf(d2), "acc", Double.valueOf(d3), "spd", Double.valueOf(d4), "hdg", d5));
            while (list.size() > MAX_POINTS) {
                list.remove(0);
            }
            List<Object> list2 = list("track");
            list2.add(Arrays.asList(Double.valueOf(d), Double.valueOf(d2)));
            while (list2.size() > 800) {
                list2.remove(0);
            }
            long now = System.currentTimeMillis();
            if (list.size() < 500 || now - this.lastPointSave > 15000 || now < this.lastPointSave) {
                this.lastPointSave = now;
                save();
            }
        }
    }

    public synchronized String answer(String id, String state, String note) {
        if (!"aktywny".equals(s("status"))) {
            return "Odpowiadać można po przyjęciu przez dowódcę.";
        }
        String label = "przyjety".equals(state) ? "Przyjąłem" : "wykonany".equals(state) ? "Wykonane" : "odmowa".equals(state) ? "Nie mogę" : null;
        if (label == null) {
            return "Nieznana odpowiedź.";
        }
        for (Object o : list("orders")) {
            Map<String, Object> order = Json.obj(o);
            if (!id.equals(order.get("id"))) {
                continue;
            }
            if (state.equals(order.get("state")) && !"odmowa".equals(state)) {
                return null;
            }
            order.put("state", state);
            String why = note.trim();
            queue("odpowiedz", Json.map("clientId", random(12), "order", id, "state", state, "note", why),
                    label + (why.length() > 0 ? " (" + why + ")" : "") + ": " + Json.str(order.get("text")), null, false);
            return null;
        }
        return "Tego rozkazu już nie ma.";
    }

    public synchronized void dismiss() {
        this.st.remove("closed");
        this.st.remove("error");
        if (!joined()) {
            this.st.remove("invite");
            this.st.remove("token");
            this.st.remove("url");
            this.st.remove("fp");
            this.st.remove("secret");
            this.st.remove("member");
        }
        this.acc.remove("note");
        save();
        saveAcc();
    }

    public synchronized void dropLocal() {
        this.acc.remove("local");
        this.found = new ArrayList();
        saveAcc();
    }

    public synchronized Map<String, Object> film() {
        return this.filmSec == 0 ? null : Json.map("size", Long.valueOf(draft().length()), "sec", Integer.valueOf(this.filmSec));
    }

    public synchronized String filmData(byte[] bArr) {
        String str;
        if (draft().length() + bArr.length > FILM_MAX) {
            str = "Film jest za długi.";
        } else {
            try {
                FileOutputStream fileOutputStream = new FileOutputStream(draft(), true);
                fileOutputStream.write(bArr);
                fileOutputStream.close();
                str = null;
            } catch (IOException e) {
                str = "Nie udało się zapisać filmu.";
            }
        }
        return str;
    }

    public synchronized void filmDrop() {
        draft().delete();
        this.filmSec = 0;
        this.poster = null;
    }

    public synchronized void filmEnd(int i, byte[] bArr) {
        if (draft().length() != 0) {
            this.filmSec = Math.max(1, i);
            this.poster = bArr;
        }
    }

    public synchronized String filmStart() {
        String str = null;
        synchronized (this) {
            draft().delete();
            this.filmSec = 0;
            this.poster = null;
            if (this.dir.getUsableSpace() < 80000000) {
                str = "Za mało miejsca w telefonie na film.";
            } else if (!"aktywny".equals(s("status"))) {
                str = "Nagrywać można po przyjęciu przez dowódcę.";
            }
        }
        return str;
    }

    public synchronized void forgetCentre() {
        if (!hasAccount()) {
            this.acc.remove("url");
            this.acc.remove("fp");
            this.acc.remove("name");
            this.acc.remove("group");
            if (hasLocal()) {
                Json.obj(this.acc.get("local")).remove("error");
            }
            saveAcc();
        }
    }

    public synchronized boolean hasAccount() {
        return a("token").length() > 0;
    }

    public synchronized boolean hasLocal() {
        return this.acc.get("local") instanceof Map;
    }

    public void hideCodes() {
        this.codes = null;
    }

    public String join(String str, String str2, String str3, String str4) {
        return join(str, str2, str3, str4, "");
    }

    public String join(String str, String str2, String str3, String str4, String str5) {
        String s;
        String s2;
        String write;
        synchronized (this) {
            if (joined()) {
                return null;
            }
            if (str.trim().length() == 0 || str2.trim().length() == 0) {
                return "Podaj imię i nazwisko.";
            }
            if (s("token").length() == 0) {
                return "Najpierw wczytaj zaproszenie.";
            }
            if (s("secret").length() == 0) {
                this.st.put("secret", random(32));
                save();
            }
            s = s("url");
            s2 = s("fp");
            String s3 = s("secret");
            this.st.put("first", str.trim());
            this.st.put("last", str2.trim());
            write = Json.write(Json.map("token", s("token"), "secret", s3, "deviceId", s("deviceId"), "first", str.trim(), "last", str2.trim(), "formation", str3, "func", str4, "rank", str5));
        }
        try {
            Net.Reply call = Net.call(s + "/api/join", s2, null, write);
            if (call.code != 200) {
                return call.error();
            }
            synchronized (this) {
                Map<String, Object> obj = Json.obj(call.body);
                this.st.put("participantId", Json.str(obj.get("participantId")));
                this.st.put("status", Json.str(obj.get("status")));
                this.st.remove("token");
                save();
            }
            sync();
            return null;
        } catch (IOException e) {
            return "Brak połączenia z centrum. Spróbuj ponownie.";
        }
    }

    public String joinAsMember(String str) {
        String a;
        String a2;
        String a3;
        String write;
        synchronized (this) {
            if (!hasAccount()) {
                return "Zaloguj się.";
            }
            if (joined()) {
                return null;
            }
            if (!"zatwierdzony".equals(memberStatus())) {
                return "Konto czeka na zatwierdzenie przez dowódcę.";
            }
            if (!Json.flag(this.st.get("member")) || s("secret").length() == 0) {
                this.st.put("secret", random(32));
                this.st.put("member", true);
            }
            this.st.put("url", a("url"));
            this.st.put("fp", this.acc.get("fp"));
            this.st.put("home", this.acc.get("home"));
            this.st.put("alts", this.acc.get("alts"));
            this.st.remove("closed");
            this.st.remove("error");
            this.st.remove("invite");
            this.st.remove("token");
            save();
            a = a("url");
            a2 = a("fp");
            a3 = a("token");
            write = Json.write(Json.map("secret", s("secret"), "deviceId", s("deviceId"), "func", str));
        }
        try {
            String str2 = a + "/api/konto/dolacz";
            if (a2.length() == 0) {
                a2 = null;
            }
            Net.Reply call = Net.call(str2, a2, a3, write);
            if (call.code != 200) {
                return call.error();
            }
            synchronized (this) {
                Map<String, Object> obj = Json.obj(call.body);
                Map<String, Object> obj2 = Json.obj(this.acc.get("profile"));
                this.st.put("participantId", Json.str(obj.get("participantId")));
                this.st.put("status", Json.str(obj.get("status")));
                this.st.put("first", obj2.get("first"));
                this.st.put("last", obj2.get("last"));
                this.acc.remove("newOp");
                save();
                saveAcc();
            }
            sync();
            return null;
        } catch (IOException e) {
            return NET;
        }
    }

    public synchronized boolean joined() {
        return s("participantId").length() > 0;
    }

    public void leave() {
        String s;
        String s2;
        String s3;
        synchronized (this) {
            s = s("url");
            s2 = s("fp");
            s3 = s("secret");
        }
        if (joined()) {
            try {
                String str = s + "/api/leave";
                if (s2.length() == 0) {
                    s2 = null;
                }
                Net.call(str, s2, s3, "{}");
            } catch (IOException e) {
            }
        }
        wipe("Opuściłeś akcję. Dane akcji usunięte z telefonu.");
    }

    public String loadCodes() {
        String str;
        String a;
        String a2;
        String a3;
        synchronized (this) {
            if (!hasAccount()) {
                return "Zaloguj się.";
            }
            a = a("url");
            a2 = a("fp");
            a3 = a("token");
        }
        try {
            Net.Reply call = Net.call(a + "/api/konto/kody", a2, a3, "{}");
            if (call.code != 200) {
                str = call.error();
            } else {
                this.codes = Json.obj(call.body);
                str = null;
            }
            return str;
        } catch (IOException e) {
            return NET;
        }
    }

    public String login(String str, String str2) {
        String a;
        String a2;
        String write;
        synchronized (this) {
            if (a("url").length() == 0) {
                return "Najpierw wybierz centrum albo zeskanuj kod dla członków.";
            }
            if (str.trim().length() == 0 || str2.length() == 0) {
                return "Podaj numer członka i hasło.";
            }
            a = a("url");
            a2 = a("fp");
            write = Json.write(Json.map("number", str.trim(), "password", str2, "deviceId", s("deviceId")));
        }
        try {
            return signedIn(Net.call(a + "/api/konto/logowanie", a2, null, write), str);
        } catch (IOException e) {
            return NET;
        }
    }

    public void logout() {
        String a;
        String a2;
        String a3;
        if (joined()) {
            leave();
        }
        synchronized (this) {
            a = a("url");
            a2 = a("fp");
            a3 = a("token");
        }
        if (a3.length() > 0) {
            try {
                String str = a + "/api/konto/wyloguj";
                if (a2.length() == 0) {
                    a2 = null;
                }
                Net.call(str, a2, a3, "{}");
            } catch (IOException e) {
            }
        }
        synchronized (this) {
            signOut("Wylogowano.");
        }
    }

    public synchronized String memberStatus() {
        return Json.str(Json.obj(this.acc.get("profile")).get("status"));
    }

    public synchronized String message(String str) {
        return message(str, "dowodca");
    }

    public synchronized String message(String str, String str2) {
        String str3;
        if (!"aktywny".equals(s("status"))) {
            str3 = "Pisać można po przyjęciu przez dowódcę.";
        } else if (str.trim().length() == 0) {
            str3 = null;
        } else {
            if (!"all".equals(str2) && !"f".equals(str2)) {
                str2 = "dowodca";
            }
            if ("all".equals(str2) && Boolean.FALSE.equals(this.st.get("chatAll"))) {
                str3 = "Dowódca wyłączył pisanie do wszystkich. Napisz do dowódcy.";
            } else {
                queue("message", Json.map("clientId", random(12), "text", str.trim(), "to", str2), ("all".equals(str2) ? "Do wszystkich: " : "f".equals(str2) ? "Do formacji: " : "Do dowódcy: ") + str.trim(), null, false);
                str3 = null;
            }
        }
        return str3;
    }

    public synchronized boolean observer() {
        return "obserwator".equals(s("role"));
    }

    public String openAny(String str) {
        String trim = str.trim();
        if (trim.endsWith("/pobierz")) {
            return "To kod do pobrania aplikacji, a Ty już ją masz. Zeskanuj kod „Dołącz do akcji” albo „Kod dla członków”.";
        }
        if (trim.startsWith("sokol://centrum")) {
            return "To kod dla programu na komputerze, nie dla telefonu.";
        }
        Map<String, String> params = params(str);
        return params.containsKey("g") ? openGroup(params) : openLink(str);
    }

    public String openLink(String str) {
        Map<String, String> params = params(str);
        String str2 = params.get("u");
        String str3 = params.get("f");
        String str4 = params.get("t");
        if (str2 == null || str4 == null || !str2.startsWith("https://") || badPin(str3) || str4.length() < 16) {
            return "To nie jest kod SOKÓŁ.";
        }
        String base = base(str2);
        synchronized (this) {
            if (joined()) {
                if (str3 != null ? !str3.equalsIgnoreCase(s("fp")) : s("fp").length() > 0) {
                    return "Najpierw opuść bieżącą akcję.";
                }
                this.st.put("url", base);
                this.st.put("home", base);
                this.st.remove("alts");
                save();
                return null;
            }
        }
        try {
            Net.Reply call = Net.call(base + "/api/invite/check", str3, null, Json.write(Json.map("token", str4)));
            if (call.code != 200) {
                return call.error();
            }
            synchronized (this) {
                Map<String, Object> obj = Json.obj(call.body);
                this.st.put("url", base);
                this.st.put("home", base);
                this.st.remove("alts");
                this.st.put("fp", str3);
                this.st.put("token", str4);
                this.st.put("invite", obj);
                this.st.put("role", Json.str(obj.get("role")));
                this.st.remove("closed");
                this.st.remove("error");
                this.st.remove("secret");
                this.st.remove("member");
                this.online = true;
                save();
            }
            return null;
        } catch (IOException e) {
            return NET;
        }
    }

    public synchronized int queued() {
        return list("points").size() + list("outbox").size();
    }

    public String register(String str, String str2, String str3, String str4, String str5) {
        return register(str, str2, str3, str4, str5, false);
    }

    public String register(String str, String str2, String str3, String str4, String str5, boolean z) {
        String str6;
        if (str2.trim().length() == 0 || str3.trim().length() == 0) {
            return "Podaj imię i nazwisko.";
        }
        if (str4.length() < 8) {
            return "Hasło musi mieć co najmniej 8 znaków.";
        }
        if (str4.length() > 100) {
            return "Hasło jest za długie.";
        }
        if (!str4.equals(str5)) {
            return "Hasła nie są takie same.";
        }
        byte[] bArr = new byte[16];
        new SecureRandom().nextBytes(bArr);
        try {
            String encode = this.coder.encode(pbkdf2(str4.getBytes("UTF-8"), bArr, ITER));
            boolean wyslij = false;
            boolean jestCentrum;
            synchronized (this) {
                if (hasAccount()) {
                    str6 = "Jesteś już zalogowany.";
                } else {
                    this.acc.put("local", Json.map("regId", random(12), "rank", str, "first", str2.trim(), "last", str3.trim(), "leader", Boolean.valueOf(z), "hash", encode, "salt", this.coder.encode(bArr)));
                    this.acc.remove("note");
                    saveAcc();
                    str6 = null;
                    wyslij = true;
                }
                jestCentrum = a("url").length() > 0;
            }
            if (wyslij) {
                if (jestCentrum) {
                    str6 = submitLocal();
                } else {
                    search();
                }
            }
            return str6;
        } catch (Exception e) {
            return "Nie udało się zabezpieczyć hasła: " + e.getMessage();
        }
    }

    public synchronized String report(String str, String str2, String str3, byte[] bArr) {
        String str4;
        String str5;
        if ("aktywny".equals(s("status"))) {
            String random = random(12);
            Map<String, Object> map = Json.map("clientId", random, "type", str, "note", str3, "t", Long.valueOf(System.currentTimeMillis()));
            if (this.filmSec > 0) {
                if (bArr == null) {
                    bArr = this.poster;
                }
                File file = new File(this.dir, "film-" + random + ".webm");
                long length = draft().length();
                if (draft().renameTo(file)) {
                    map.put("film", Long.valueOf(length));
                    map.put("filmSec", Integer.valueOf(this.filmSec));
                    this.filmSec = 0;
                    this.poster = null;
                } else {
                    return "Nie udało się zapisać filmu.";
                }
            }
            if (bArr != null) {
                str4 = "foto-" + random + ".jpg";
                try {
                    FileOutputStream fileOutputStream = new FileOutputStream(new File(this.dir, str4));
                    fileOutputStream.write(bArr);
                    fileOutputStream.close();
                } catch (IOException e) {
                    if (!map.containsKey("film")) {
                        return "Nie udało się zapisać zdjęcia. Sprawdź, czy w telefonie jest wolne miejsce.";
                    }
                    str4 = null; // film jest zapisany, zgłoszenie idzie bez miniatury
                }
            } else {
                str4 = null;
            }
            queue("report", position(map, false), str2, str4, false);
            str5 = null;
        } else {
            str5 = "Zgłaszać można po przyjęciu przez dowódcę.";
        }
        return str5;
    }

    public String resetPassword(String str, String str2, String str3, String str4) {
        String a;
        String a2;
        String write;
        synchronized (this) {
            if (a("url").length() == 0) {
                return "Najpierw wybierz centrum albo zeskanuj kod dla członków.";
            }
            if (str3.length() < 8) {
                return "Hasło musi mieć co najmniej 8 znaków.";
            }
            if (!str3.equals(str4)) {
                return "Hasła nie są takie same.";
            }
            a = a("url");
            a2 = a("fp");
            write = Json.write(Json.map("number", str.trim(), "code", str2.trim(), "password", str3, "deviceId", s("deviceId")));
        }
        try {
            return signedIn(Net.call(a + "/api/konto/haslo", a2, null, write), str);
        } catch (IOException e) {
            return NET;
        }
    }

    public void search() {
        synchronized (this) {
            if (this.searching) {
                return;
            }
            this.searching = true;
            this.lastSearch = System.currentTimeMillis();
        }
        try {
            this.found = this.finder.scan();
        } finally {
            this.searched = true;
            this.searching = false;
        }
    }

    public synchronized void setSharing(boolean z) {
        this.st.put("sharing", Boolean.valueOf(z && joined() && !observer()));
        save();
    }

    public synchronized boolean sharing() {
        return Json.flag(this.st.get("sharing"));
    }

    public synchronized String sos() {
        String str;
        if ("aktywny".equals(s("status"))) {
            queue("sos", position(Json.map("clientId", random(12), "t", Long.valueOf(System.currentTimeMillis())), true), "ALARM SOS", null, true);
            str = null;
        } else {
            str = "SOS działa po przyjęciu przez dowódcę. W nagłej sytuacji dzwoń 112.";
        }
        return str;
    }

    public synchronized String status() {
        return s("status");
    }

    public String submitLocal() {
        Map<String, Object> obj;
        String a;
        String a2;
        String write;
        synchronized (this) {
            obj = Json.obj(this.acc.get("local"));
            if (!hasLocal() || a("url").length() == 0) {
                return null;
            }
            this.lastSubmit = System.currentTimeMillis();
            a = a("url");
            a2 = a("fp");
            obj.remove("error");
            write = Json.write(Json.map("group", a("group"), "regId", obj.get("regId"), "rank", obj.get("rank"), "first", obj.get("first"), "last", obj.get("last"), "leader", Boolean.valueOf(Json.flag(obj.get("leader"))), "passHash", obj.get("hash"), "passSalt", obj.get("salt"), "passIter", Integer.valueOf(ITER), "deviceId", s("deviceId")));
        }
        try {
            Net.Reply call = Net.call(a + "/api/konto/rejestracja", a2, null, write);
            this.online = true;
            if (call.code == 200) {
                return signedIn(call, null);
            }
            synchronized (this) {
                Json.obj(this.acc.get("local")).put("error", call.error());
                if (call.code == 403) {
                    this.acc.remove("group");
                }
                saveAcc();
            }
            return call.error();
        } catch (IOException e) {
            this.online = false;
            return "Konto jest zapisane w telefonie. Wyślę je, gdy telefon połączy się z centrum.";
        }
    }

    public void sync() {
        synchronized (this.syncLock) {
            if (joined()) {
                syncOp();
            } else if (hasAccount()) {
                accountSync();
            } else if (hasLocal()) {
                localSync();
            }
        }
    }

    public synchronized List<Map<String, Object>> takeEvents() {
        ArrayList arrayList;
        arrayList = new ArrayList();
        long n = n("notified");
        Iterator<Object> it = list("messages").iterator();
        long j = n;
        while (it.hasNext()) {
            Map<String, Object> obj = Json.obj(it.next());
            long num = (long) Json.num(obj.get("n"));
            if (num > n) {
                j = Math.max(j, num);
                if (!Json.flag(obj.get("mine"))) {
                    arrayList.add(Json.map("title", ("DOWÓDCA".equals(obj.get("from")) ? "Dowódca" : Json.str(obj.get("from"))) + ("all".equals(obj.get("ch")) ? " (do wszystkich)" : "f".equals(obj.get("ch")) ? " (formacja)" : ""), "text", obj.get("text"), "prio", Boolean.valueOf(Json.flag(obj.get("prio")))));
                }
            }
        }
        if (j != n) {
            this.st.put("notified", Long.valueOf(j));
            save();
        }
        List<Object> list = list("toldOrders");
        Iterator<Object> it2 = list("orders").iterator();
        boolean z = false;
        while (it2.hasNext()) {
            Map<String, Object> obj2 = Json.obj(it2.next());
            boolean flag = Json.flag(obj2.get("cancelled"));
            String str = Json.str(obj2.get("id"));
            String str2 = flag ? str + "-" : str;
            if (!list.contains(str2)) {
                list.add(str2);
                if (flag) {
                    if (list.contains(str) && !"wykonany".equals(obj2.get("state"))) {
                        arrayList.add(Json.map("title", "Rozkaz odwołany", "text", obj2.get("text"), "prio", true));
                    }
                } else if (Json.str(obj2.get("state")).length() == 0) {
                    Object[] objArr = new Object[6];
                    objArr[0] = "title";
                    objArr[1] = "ROZKAZ";
                    objArr[2] = "text";
                    objArr[3] = Json.str(obj2.get("text")) + (obj2.get("ring") != null ? " (obszar na mapie)" : "");
                    objArr[4] = "prio";
                    objArr[5] = true;
                    arrayList.add(Json.map(objArr));
                }
                z = true;
            }
        }
        while (list.size() > 200) {
            list.remove(0);
        }
        if (z) {
            save();
        }
        Iterator<Object> it3 = list("sent").iterator();
        while (it3.hasNext()) {
            Map<String, Object> obj3 = Json.obj(it3.next());
            if ("sos".equals(obj3.get("kind")) && "potwierdzone przez dowódcę".equals(obj3.get("state")) && !Json.flag(obj3.get("told"))) {
                obj3.put("told", true);
                save();
                arrayList.add(Json.map("title", "Dowódca potwierdził Twój SOS", "text", "Pomoc wie o alarmie. Zostań na miejscu, jeśli możesz.", "prio", true));
            }
        }
        String a = a("newOp");
        if (a.length() > 0) {
            this.acc.remove("newOp");
            saveAcc();
            arrayList.add(Json.map("title", "Trwa akcja " + a, "text", "Otwórz SOKÓŁ i dołącz do poszukiwań.", "prio", true));
        }
        return arrayList;
    }

    public String useCentre(String str) {
        synchronized (this) {
            if (hasAccount()) {
                return "Najpierw się wyloguj.";
            }
            Map<String, Object> map = null;
            for (Map<String, Object> map2 : this.found) {
                if (!str.equals(map2.get("fp"))) {
                    map2 = map;
                }
                map = map2;
            }
            if (map == null) {
                return "Nie widzę już tego centrum. Szukaj ponownie.";
            }
            this.acc.put("url", map.get("url"));
            this.acc.put("home", map.get("url"));
            this.acc.remove("alts");
            this.acc.put("fp", str);
            this.acc.put("name", map.get("name"));
            this.acc.remove("group");
            this.acc.remove("error");
            this.found = new ArrayList();
            saveAcc();
        }
        return submitLocal();
    }

    public synchronized String view() {
        String write;
        synchronized (this) {
            Map<String, Object> map = hasAccount() ? Json.map("number", a("number"), "profile", this.acc.get("profile"), "op", this.acc.get("op"), "joined", this.acc.get("joined"), "funcs", this.acc.get("funcs"), "error", a("error")) : null;
            Map<String, Object> obj = Json.obj(this.acc.get("local"));
            Map<String, Object> map2 = hasLocal() ? Json.map("id", obj.get("regId"), "rank", obj.get("rank"), "first", obj.get("first"), "last", obj.get("last"), "leader", obj.get("leader"), "error", obj.get("error")) : null;
            Object[] objArr = new Object[86];
            objArr[0] = "local";
            objArr[1] = map2;
            objArr[2] = "codes";
            objArr[3] = this.codes;
            objArr[4] = "backup";
            objArr[5] = Boolean.valueOf(onBackup(joined() ? this.st : this.acc));
            objArr[6] = "found";
            objArr[7] = this.found;
            objArr[8] = "searching";
            objArr[9] = Boolean.valueOf(this.searching);
            objArr[10] = "searched";
            objArr[11] = Boolean.valueOf(this.searched);
            objArr[12] = "centre";
            objArr[13] = a("url").length() > 0 ? a("name") : null;
            objArr[14] = "joined";
            objArr[15] = Boolean.valueOf(joined());
            objArr[16] = "invite";
            objArr[17] = this.st.get("invite");
            objArr[18] = "status";
            objArr[19] = s("status");
            objArr[20] = "call";
            objArr[21] = s("call");
            objArr[22] = "first";
            objArr[23] = s("first");
            objArr[24] = "last";
            objArr[25] = s("last");
            objArr[26] = "rank";
            objArr[27] = s("rank");
            objArr[28] = "formation";
            objArr[29] = this.st.get("formation");
            objArr[30] = "formations";
            objArr[31] = this.st.get("formations");
            objArr[32] = "chatAll";
            objArr[33] = Boolean.valueOf(!Boolean.FALSE.equals(this.st.get("chatAll")));
            objArr[34] = "member";
            objArr[35] = Boolean.valueOf(Json.flag(this.st.get("member")));
            objArr[36] = "opCode";
            objArr[37] = s("opCode");
            objArr[38] = "opStatus";
            objArr[39] = s("opStatus");
            objArr[40] = "goal";
            objArr[41] = s("goal");
            objArr[42] = "observer";
            objArr[43] = Boolean.valueOf(observer());
            objArr[44] = "sharing";
            objArr[45] = Boolean.valueOf(sharing());
            objArr[46] = "online";
            objArr[47] = Boolean.valueOf(this.online);
            objArr[48] = "queuedPoints";
            objArr[49] = Integer.valueOf(list("points").size());
            objArr[50] = "queuedItems";
            objArr[51] = Integer.valueOf(list("outbox").size() + list("films").size());
            objArr[52] = "film";
            objArr[53] = film();
            objArr[54] = "films";
            objArr[55] = list("films");
            objArr[56] = "sentPoints";
            objArr[57] = Long.valueOf(n("sentPoints"));
            objArr[58] = "fix";
            objArr[59] = this.st.get("fix");
            objArr[60] = "track";
            objArr[61] = list("track");
            objArr[62] = "plan";
            objArr[63] = this.st.get("plan");
            objArr[64] = "orders";
            objArr[65] = list("orders");
            objArr[66] = "messages";
            objArr[67] = list("messages");
            objArr[68] = "sent";
            objArr[69] = list("sent");
            objArr[70] = "closed";
            objArr[71] = s("closed");
            objArr[72] = "error";
            objArr[73] = s("error");
            objArr[74] = "account";
            objArr[75] = map;
            objArr[76] = "server";
            objArr[77] = Boolean.valueOf(a("url").length() > 0);
            objArr[78] = "ranks";
            objArr[79] = this.acc.get("ranks");
            objArr[80] = "lastNumber";
            objArr[81] = a("lastNumber");
            objArr[82] = "note";
            objArr[83] = a("note");
            objArr[84] = "update";
            objArr[85] = nowaWersja() != null ? this.apk.get("wersja") : null;
            write = Json.write(Json.map(objArr));
        }
        return write;
    }

    public synchronized void wipe(String str) {
        synchronized (this) {
            this.epoch++;
            this.late = null;
            File[] listFiles = this.dir.listFiles();
            if (listFiles != null) {
                for (File file : listFiles) {
                    if (file.getName().startsWith("foto-") || file.getName().startsWith("film-")) {
                        file.delete();
                    }
                }
            }
            this.st = Json.map("deviceId", s("deviceId"), "closed", str);
            save();
        }
    }
}
