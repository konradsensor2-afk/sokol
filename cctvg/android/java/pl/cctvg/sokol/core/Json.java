package pl.cctvg.sokol.core;

import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

/* loaded from: classes.dex */
public final class Json {
    private int i;
    private final String s;

    private Json(String str) {
        this.s = str;
    }

    public static List<Object> arr(Object obj) {
        return obj instanceof List ? (List) obj : new ArrayList();
    }

    private void expect(char c) {
        String str = this.s;
        int i = this.i;
        this.i = i + 1;
        if (str.charAt(i) != c) {
            throw new IllegalArgumentException("JSON");
        }
    }

    public static boolean flag(Object obj) {
        return Boolean.TRUE.equals(obj);
    }

    public static Map<String, Object> map(Object... objArr) {
        LinkedHashMap linkedHashMap = new LinkedHashMap();
        int i = 0;
        while (true) {
            int i2 = i;
            if (i2 + 1 >= objArr.length) {
                return linkedHashMap;
            }
            linkedHashMap.put((String) objArr[i2], objArr[i2 + 1]);
            i = i2 + 2;
        }
    }

    public static double num(Object obj) {
        if (obj instanceof Number) {
            return ((Number) obj).doubleValue();
        }
        return 0.0d;
    }

    public static Map<String, Object> obj(Object obj) {
        return obj instanceof Map ? (Map) obj : new LinkedHashMap();
    }

    public static Object parse(String str) {
        Json json = new Json(str);
        Object value = json.value();
        json.ws();
        if (json.i != str.length()) {
            throw new IllegalArgumentException("JSON");
        }
        return value;
    }

    private static void quote(StringBuilder sb, String str) {
        sb.append('\"');
        for (int i = 0; i < str.length(); i++) {
            char charAt = str.charAt(i);
            if (charAt == '\"' || charAt == '\\') {
                sb.append('\\').append(charAt);
            } else if (charAt == '\n') {
                sb.append("\\n");
            } else if (charAt < ' ' || charAt == 8232 || charAt == 8233) {
                String hexString = Integer.toHexString(charAt);
                sb.append("\\u");
                for (int length = hexString.length(); length < 4; length++) {
                    sb.append('0');
                }
                sb.append(hexString);
            } else {
                sb.append(charAt);
            }
        }
        sb.append('\"');
    }

    public static String str(Object obj) {
        return obj instanceof String ? (String) obj : "";
    }

    private String string() {
        expect('\"');
        StringBuilder sb = new StringBuilder();
        while (true) {
            String str = this.s;
            int i = this.i;
            this.i = i + 1;
            char charAt = str.charAt(i);
            if (charAt == '\"') {
                return sb.toString();
            }
            if (charAt != '\\') {
                sb.append(charAt);
            } else {
                String str2 = this.s;
                int i2 = this.i;
                this.i = i2 + 1;
                char charAt2 = str2.charAt(i2);
                if (charAt2 == 'n') {
                    sb.append('\n');
                } else if (charAt2 == 't') {
                    sb.append('\t');
                } else if (charAt2 == 'r') {
                    sb.append('\r');
                } else if (charAt2 == 'b') {
                    sb.append('\b');
                } else if (charAt2 == 'f') {
                    sb.append('\f');
                } else if (charAt2 == 'u') {
                    sb.append((char) Integer.parseInt(this.s.substring(this.i, this.i + 4), 16));
                    this.i += 4;
                } else {
                    sb.append(charAt2);
                }
            }
        }
    }

    private Object value() {
        ws();
        char charAt = this.s.charAt(this.i);
        if (charAt == '{') {
            this.i++;
            LinkedHashMap linkedHashMap = new LinkedHashMap();
            ws();
            if (this.s.charAt(this.i) == '}') {
                this.i++;
                return linkedHashMap;
            }
            while (true) {
                ws();
                String string = string();
                ws();
                expect(':');
                linkedHashMap.put(string, value());
                ws();
                if (this.s.charAt(this.i) != ',') {
                    expect('}');
                    return linkedHashMap;
                }
                this.i++;
            }
        } else {
            if (charAt != '[') {
                if (charAt == '\"') {
                    return string();
                }
                if (this.s.startsWith("true", this.i)) {
                    this.i += 4;
                    return Boolean.TRUE;
                }
                if (this.s.startsWith("false", this.i)) {
                    this.i += 5;
                    return Boolean.FALSE;
                }
                if (this.s.startsWith("null", this.i)) {
                    this.i += 4;
                    return null;
                }
                int i = this.i;
                while (this.i < this.s.length() && "+-0123456789.eE".indexOf(this.s.charAt(this.i)) >= 0) {
                    this.i++;
                }
                String substring = this.s.substring(i, this.i);
                return (substring.indexOf(46) >= 0 || substring.indexOf(101) >= 0 || substring.indexOf(69) >= 0) ? Double.valueOf(substring) : Long.valueOf(substring);
            }
            this.i++;
            ArrayList arrayList = new ArrayList();
            ws();
            if (this.s.charAt(this.i) == ']') {
                this.i++;
                return arrayList;
            }
            while (true) {
                arrayList.add(value());
                ws();
                if (this.s.charAt(this.i) != ',') {
                    expect(']');
                    return arrayList;
                }
                this.i++;
            }
        }
    }

    public static String write(Object obj) {
        StringBuilder sb = new StringBuilder();
        write(sb, obj);
        return sb.toString();
    }

    private static void write(StringBuilder sb, Object obj) {
        boolean z = true;
        if (obj == null) {
            sb.append("null");
            return;
        }
        if (obj instanceof String) {
            quote(sb, (String) obj);
            return;
        }
        if ((obj instanceof Double) || (obj instanceof Float)) {
            double doubleValue = ((Number) obj).doubleValue();
            if (Double.isNaN(doubleValue) || Double.isInfinite(doubleValue)) {
                sb.append("null");
                return;
            } else if (doubleValue != Math.rint(doubleValue) || Math.abs(doubleValue) >= 1.0E15d) {
                sb.append(doubleValue);
                return;
            } else {
                sb.append((long) doubleValue);
                return;
            }
        }
        if ((obj instanceof Number) || (obj instanceof Boolean)) {
            sb.append(obj);
            return;
        }
        if (obj instanceof Map) {
            sb.append('{');
            boolean z2 = true;
            for (Map.Entry<?, ?> entry : ((Map<?, ?>) obj).entrySet()) {
                if (!z2) {
                    sb.append(',');
                }
                quote(sb, String.valueOf(entry.getKey()));
                sb.append(':');
                write(sb, entry.getValue());
                z2 = false;
            }
            sb.append('}');
            return;
        }
        if (!(obj instanceof Iterable)) {
            quote(sb, obj.toString());
            return;
        }
        sb.append('[');
        for (Object obj2 : (Iterable) obj) {
            if (!z) {
                sb.append(',');
            }
            write(sb, obj2);
            z = false;
        }
        sb.append(']');
    }

    private void ws() {
        while (this.i < this.s.length() && Character.isWhitespace(this.s.charAt(this.i))) {
            this.i++;
        }
    }
}
