package pl.cctvg.sokol.core;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.URL;
import java.security.GeneralSecurityException;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.security.SecureRandom;
import java.security.cert.CertificateException;
import java.security.cert.X509Certificate;
import javax.net.ssl.HostnameVerifier;
import javax.net.ssl.HttpsURLConnection;
import javax.net.ssl.SSLContext;
import javax.net.ssl.SSLSession;
import javax.net.ssl.TrustManager;
import javax.net.ssl.X509TrustManager;

/* loaded from: classes.dex */
public class Net {

    public static class Reply {
        public final Object body;
        public final int code;

        Reply(int i, Object obj) {
            this.code = i;
            this.body = obj;
        }

        public String error() {
            String str = Json.str(Json.obj(this.body).get("error"));
            return str.length() > 0 ? str : "Błąd serwera " + this.code;
        }
    }

    public static byte[] all(InputStream inputStream) throws IOException {
        ByteArrayOutputStream byteArrayOutputStream = new ByteArrayOutputStream();
        byte[] bArr = new byte[8192];
        final int maxResponseBytes = 32 * 1024 * 1024;
        while (true) {
            int read = inputStream.read(bArr);
            if (read <= 0) {
                inputStream.close();
                return byteArrayOutputStream.toByteArray();
            }
            if (read > maxResponseBytes - byteArrayOutputStream.size()) {
                inputStream.close();
                throw new IOException("Odpowiedź serwera przekracza limit 32 MiB");
            }
            byteArrayOutputStream.write(bArr, 0, read);
        }
    }

    public static Reply call(String str, String str2, String str3, String str4) throws IOException {
        return send(str, str2, null, str3, str4 == null ? null : str4.getBytes("UTF-8"), "application/json", 8000, 20000);
    }

    static Reply look(String str, String[] strArr) throws IOException {
        return send(str, null, strArr, null, null, null, 1500, 3000);
    }

    static Reply put(String str, String str2, String str3, byte[] bArr) throws IOException {
        return send(str, str2, null, str3, bArr, "application/octet-stream", 8000, 30000);
    }

    private static Reply send(String str, final String str2, final String[] strArr, String str3, byte[] bArr, String str4, int i, int i2) throws IOException {
        Object obj;
        X509TrustManager x509TrustManager = new X509TrustManager() { // from class: pl.cctvg.sokol.core.Net.1
            @Override // javax.net.ssl.X509TrustManager
            public void checkClientTrusted(X509Certificate[] x509CertificateArr, String str5) throws CertificateException {
                throw new CertificateException();
            }

            @Override // javax.net.ssl.X509TrustManager
            public void checkServerTrusted(X509Certificate[] x509CertificateArr, String str5) throws CertificateException {
                try {
                    StringBuilder sb = new StringBuilder();
                    for (byte b : MessageDigest.getInstance("SHA-256").digest(x509CertificateArr[0].getEncoded())) {
                        sb.append(String.format("%02x", Integer.valueOf(b & 255)));
                    }
                    if (strArr != null) {
                        strArr[0] = sb.toString();
                    } else if (!sb.toString().equalsIgnoreCase(str2)) {
                        throw new CertificateException("Inny certyfikat serwera");
                    }
                } catch (NoSuchAlgorithmException e) {
                    throw new CertificateException(e);
                }
            }

            @Override // javax.net.ssl.X509TrustManager
            public X509Certificate[] getAcceptedIssuers() {
                return new X509Certificate[0];
            }
        };
        try {
            HttpsURLConnection httpsURLConnection = (HttpsURLConnection) new URL(str).openConnection();
            if (strArr != null || (str2 != null && str2.length() > 0)) {
                SSLContext sSLContext = SSLContext.getInstance("TLS");
                sSLContext.init(null, new TrustManager[]{x509TrustManager}, new SecureRandom());
                httpsURLConnection.setSSLSocketFactory(sSLContext.getSocketFactory());
                httpsURLConnection.setHostnameVerifier(new HostnameVerifier() { // from class: pl.cctvg.sokol.core.Net.2
                    @Override // javax.net.ssl.HostnameVerifier
                    public boolean verify(String str5, SSLSession sSLSession) {
                        return true;
                    }
                });
            }
            httpsURLConnection.setConnectTimeout(i);
            httpsURLConnection.setReadTimeout(i2);
            httpsURLConnection.setInstanceFollowRedirects(false);
            httpsURLConnection.setUseCaches(false);
            if (str3 != null) {
                httpsURLConnection.setRequestProperty("Authorization", "Bearer " + str3);
            }
            if (bArr != null) {
                httpsURLConnection.setDoOutput(true);
                httpsURLConnection.setRequestMethod("POST");
                httpsURLConnection.setRequestProperty("Content-Type", str4);
                OutputStream outputStream = httpsURLConnection.getOutputStream();
                outputStream.write(bArr);
                outputStream.close();
            }
            int responseCode = httpsURLConnection.getResponseCode();
            InputStream inputStream = responseCode < 400 ? httpsURLConnection.getInputStream() : httpsURLConnection.getErrorStream();
            String str5 = inputStream == null ? "" : new String(all(inputStream), "UTF-8");
            if (str5.length() > 0) {
                try {
                    obj = Json.parse(str5);
                } catch (RuntimeException e) {
                    obj = null;
                }
            } else {
                obj = null;
            }
            return new Reply(responseCode, obj);
        } catch (GeneralSecurityException e2) {
            throw new IOException(e2);
        }
    }
}
