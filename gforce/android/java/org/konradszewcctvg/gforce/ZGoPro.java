package org.konradszewcctvg.gforce;

import android.annotation.TargetApi;
import android.bluetooth.BluetoothAdapter;
import android.bluetooth.BluetoothDevice;
import android.bluetooth.BluetoothGatt;
import android.bluetooth.BluetoothGattCallback;
import android.bluetooth.BluetoothGattCharacteristic;
import android.bluetooth.BluetoothGattService;
import android.bluetooth.BluetoothManager;
import android.bluetooth.le.BluetoothLeScanner;
import android.bluetooth.le.ScanCallback;
import android.bluetooth.le.ScanFilter;
import android.bluetooth.le.ScanResult;
import android.bluetooth.le.ScanSettings;
import android.content.Context;
import android.graphics.Rect;
import android.graphics.YuvImage;
import android.media.Image;
import android.media.MediaCodec;
import android.media.MediaCrypto;
import android.media.MediaFormat;
import android.net.ConnectivityManager;
import android.net.Network;
import android.net.NetworkRequest;
import android.net.wifi.WifiNetworkSpecifier;
import android.os.ParcelUuid;
import android.view.Surface;
import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.net.DatagramPacket;
import java.net.DatagramSocket;
import java.net.InetAddress;
import java.net.InetSocketAddress;
import java.net.Socket;
import java.net.SocketAddress;
import java.net.SocketTimeoutException;
import java.nio.ByteBuffer;
import java.util.Collections;
import java.util.UUID;
import java.util.concurrent.LinkedBlockingQueue;
import java.util.concurrent.TimeUnit;
import org.konradszewcctvg.gforce.TsOdbior;

@TargetApi(29)
/* loaded from: classes2.dex */
final class ZGoPro extends Zrodlo {
    private static final String IP = "10.5.5.9";
    private static final UUID USLUGA = UUID.fromString("0000fea6-0000-1000-8000-00805f9b34fb");
    private final Context c;
    private ConnectivityManager.NetworkCallback cb;
    private volatile boolean dziala;
    private volatile BluetoothGatt gatt;
    private volatile int h;
    private volatile MediaCodec kod;
    private volatile Network net;
    private volatile byte[] nv21;
    private volatile long ostatnia;
    private volatile DatagramSocket udp;
    private volatile int w;
    private final Runnable zmiana;

    private static final class Stop extends IOException {
        Stop(String str) {
            super(str);
        }
    }

    ZGoPro(Context context, Runnable runnable) {
        this.c = context;
        this.zmiana = runnable;
    }

    /* JADX INFO: Access modifiers changed from: private */
    public String[] bluetooth() throws Exception {
        BluetoothAdapter adapter = ((BluetoothManager) this.c.getSystemService("bluetooth")).getAdapter();
        if (adapter == null) {
            throw new Stop("Ten telefon nie ma Bluetooth.");
        }
        if (!adapter.isEnabled()) {
            throw new Stop("Włącz Bluetooth w telefonie.");
        }
        st("Szukam kamery GoPro…");
        final LinkedBlockingQueue linkedBlockingQueue = new LinkedBlockingQueue();
        BluetoothLeScanner bluetoothLeScanner = adapter.getBluetoothLeScanner();
        if (bluetoothLeScanner == null) {
            throw new Stop("Włącz Bluetooth w telefonie.");
        }
        ScanCallback scanCallback = new ScanCallback() { // from class: org.konradszewcctvg.gforce.ZGoPro.2
            @Override // android.bluetooth.le.ScanCallback
            public void onScanResult(int i, ScanResult scanResult) {
                linkedBlockingQueue.offer(scanResult.getDevice());
            }
        };
        bluetoothLeScanner.startScan(Collections.singletonList(new ScanFilter.Builder().setServiceUuid(new ParcelUuid(USLUGA)).build()), new ScanSettings.Builder().setScanMode(2).build(), scanCallback);
        try {
            BluetoothDevice bluetoothDevice = (BluetoothDevice) linkedBlockingQueue.poll(25L, TimeUnit.SECONDS);
            czyDziala();
            if (bluetoothDevice == null) {
                throw new Stop("Nie widzę kamery GoPro. Włącz ją i wybierz w niej Połączenia, Połącz urządzenie.");
            }
            st("Łączę z kamerą przez Bluetooth…");
            if (bluetoothDevice.getBondState() != 12) {
                st("Paruję z kamerą. Potwierdź na telefonie.");
                bluetoothDevice.createBond();
                for (int i = 0; i < 100 && bluetoothDevice.getBondState() != 12; i++) {
                    czyDziala();
                    spij(300L);
                }
                if (bluetoothDevice.getBondState() != 12) {
                    throw new Stop("Parowanie nie powiodło się. W kamerze wybierz Połączenia, Połącz urządzenie.");
                }
            }
            final LinkedBlockingQueue<Object> linkedBlockingQueue2 = new LinkedBlockingQueue<>();
            this.gatt = bluetoothDevice.connectGatt(this.c, false, new BluetoothGattCallback() { // from class: org.konradszewcctvg.gforce.ZGoPro.3
                @Override // android.bluetooth.BluetoothGattCallback
                public void onCharacteristicRead(BluetoothGatt bluetoothGatt, BluetoothGattCharacteristic bluetoothGattCharacteristic, int i2) {
                    linkedBlockingQueue2.offer((i2 != 0 || bluetoothGattCharacteristic.getValue() == null) ? "blad" : bluetoothGattCharacteristic.getValue());
                }

                @Override // android.bluetooth.BluetoothGattCallback
                public void onCharacteristicWrite(BluetoothGatt bluetoothGatt, BluetoothGattCharacteristic bluetoothGattCharacteristic, int i2) {
                    linkedBlockingQueue2.offer(i2 == 0 ? "zapis" : "blad");
                }

                @Override // android.bluetooth.BluetoothGattCallback
                public void onConnectionStateChange(BluetoothGatt bluetoothGatt, int i2, int i3) {
                    linkedBlockingQueue2.offer((i3 == 2 && i2 == 0) ? "polaczono" : "rozlaczono");
                }

                @Override // android.bluetooth.BluetoothGattCallback
                public void onServicesDiscovered(BluetoothGatt bluetoothGatt, int i2) {
                    linkedBlockingQueue2.offer(i2 == 0 ? "uslugi" : "blad");
                }
            }, 2);
            czekaj(linkedBlockingQueue2, "polaczono");
            spij(500L);
            this.gatt.discoverServices();
            czekaj(linkedBlockingQueue2, "uslugi");
            BluetoothGattService service = this.gatt.getService(gp("0001"));
            BluetoothGattService service2 = this.gatt.getService(USLUGA);
            if (service == null || service2 == null) {
                throw new Stop("Ta kamera nie obsługuje podglądu. Potrzebna jest GoPro HERO9 lub nowsza.");
            }
            String czytaj = czytaj(linkedBlockingQueue2, service.getCharacteristic(gp("0002")));
            String czytaj2 = czytaj(linkedBlockingQueue2, service.getCharacteristic(gp("0003")));
            BluetoothGattCharacteristic characteristic = service2.getCharacteristic(gp("0072"));
            if (characteristic == null) {
                throw new Stop("Ta kamera nie obsługuje podglądu. Potrzebna jest GoPro HERO9 lub nowsza.");
            }
            characteristic.setValue(new byte[]{3, 23, 1, 1});
            if (!this.gatt.writeCharacteristic(characteristic)) {
                throw new Stop("Kamera nie włączyła Wi-Fi. Spróbuj ponownie.");
            }
            czekaj(linkedBlockingQueue2, "zapis");
            spij(1500L);
            return new String[]{czytaj, czytaj2};
        } finally {
            try {
                bluetoothLeScanner.stopScan(scanCallback);
            } catch (RuntimeException e) {
            }
        }
    }

    private Object czekaj(LinkedBlockingQueue<Object> linkedBlockingQueue, String str) throws Exception {
        Object poll = linkedBlockingQueue.poll(15L, TimeUnit.SECONDS);
        czyDziala();
        if (poll == null || (!(str == null || str.equals(poll)) || "blad".equals(poll) || "rozlaczono".equals(poll))) {
            throw new Stop("Kamera przerwała połączenie Bluetooth. Podejdź bliżej i spróbuj ponownie.");
        }
        return poll;
    }

    private void czyDziala() throws Stop {
        if (!this.dziala) {
            throw new Stop("");
        }
    }

    private String czytaj(LinkedBlockingQueue<Object> linkedBlockingQueue, BluetoothGattCharacteristic bluetoothGattCharacteristic) throws Exception {
        if (bluetoothGattCharacteristic == null || !this.gatt.readCharacteristic(bluetoothGattCharacteristic)) {
            throw new Stop("Kamera nie podała danych Wi-Fi. Spróbuj ponownie.");
        }
        return new String((byte[]) czekaj(linkedBlockingQueue, null), "UTF-8").trim();
    }

    /* JADX INFO: Access modifiers changed from: private */
    public void dekoduj(byte[] bArr, boolean z) {
        Image outputImage;
        try {
            if (this.kod == null) {
                MediaFormat createVideoFormat = MediaFormat.createVideoFormat(z ? "video/hevc" : "video/avc", 1280, 720);
                createVideoFormat.setInteger("color-format", 2135033992);
                createVideoFormat.setInteger("max-input-size", 2097152);
                MediaCodec createDecoderByType = MediaCodec.createDecoderByType(z ? "video/hevc" : "video/avc");
                createDecoderByType.configure(createVideoFormat, (Surface) null, (MediaCrypto) null, 0);
                createDecoderByType.start();
                this.kod = createDecoderByType;
            }
            int dequeueInputBuffer = this.kod.dequeueInputBuffer(20000L);
            if (dequeueInputBuffer >= 0) {
                ByteBuffer inputBuffer = this.kod.getInputBuffer(dequeueInputBuffer);
                inputBuffer.clear();
                int min = Math.min(bArr.length, inputBuffer.remaining());
                inputBuffer.put(bArr, 0, min);
                this.kod.queueInputBuffer(dequeueInputBuffer, 0, min, System.nanoTime() / 1000, 0);
            }
            MediaCodec.BufferInfo bufferInfo = new MediaCodec.BufferInfo();
            while (true) {
                int dequeueOutputBuffer = this.kod.dequeueOutputBuffer(bufferInfo, 0L);
                if (dequeueOutputBuffer == -1) {
                    return;
                }
                if (dequeueOutputBuffer >= 0) {
                    if (this.nv21 == null && bufferInfo.size > 0 && (outputImage = this.kod.getOutputImage(dequeueOutputBuffer)) != null) {
                        Rect cropRect = outputImage.getCropRect();
                        byte[] naNv21 = naNv21(outputImage, cropRect);
                        this.w = cropRect.width() & (-2);
                        this.h = cropRect.height() & (-2);
                        this.nv21 = naNv21;
                        outputImage.close();
                        if (this.ostatnia == 0) {
                            st("");
                        }
                        this.ostatnia = System.currentTimeMillis();
                    }
                    this.kod.releaseOutputBuffer(dequeueOutputBuffer, false);
                }
            }
        } catch (IOException | IllegalStateException e) {
            MediaCodec mediaCodec = this.kod;
            this.kod = null;
            if (mediaCodec != null) {
                mediaCodec.release();
            }
            if (this.dziala) {
                this.blad = "Telefon nie potrafi odczytać obrazu z tej kamery.";
            }
        }
    }

    private static UUID gp(String str) {
        return UUID.fromString("b5f9" + str + "-aa8d-11e3-9046-0002a5d5c51b");
    }

    /* JADX INFO: Access modifiers changed from: private */
    public int http(String str) {
        Network network = this.net;
        if (network == null) {
            return -1;
        }
        try {
            Socket createSocket = network.getSocketFactory().createSocket();
            try {
                createSocket.connect(new InetSocketAddress(IP, str.startsWith("/gopro") ? 8080 : 80), 4000);
                createSocket.setSoTimeout(4000);
                createSocket.getOutputStream().write(("GET " + str + " HTTP/1.0\r\nHost: " + IP + "\r\n\r\n").getBytes("US-ASCII"));
                byte[] bArr = new byte[16];
                int i = 0;
                while (i < 12) {
                    int read = createSocket.getInputStream().read(bArr, i, bArr.length - i);
                    if (read <= 0) {
                        break;
                    }
                    i += read;
                }
                int parseInt = i >= 12 ? Integer.parseInt(new String(bArr, 9, 3, "US-ASCII")) : -1;
                createSocket.close();
                return parseInt;
            } catch (Throwable th) {
                createSocket.close();
                throw th;
            }
        } catch (IOException e) {
            return -1;
        } catch (NumberFormatException e2) {
            return -1;
        }
    }

    private static byte[] naNv21(Image image, Rect rect) {
        int i;
        int width = rect.width() & (-2);
        int height = rect.height() & (-2);
        byte[] bArr = new byte[((width * height) * 3) / 2];
        int i2 = 0;
        while (true) {
            int i3 = i2;
            if (i3 >= 3) {
                return bArr;
            }
            Image.Plane plane = image.getPlanes()[i3];
            ByteBuffer duplicate = plane.getBuffer().duplicate();
            int rowStride = plane.getRowStride();
            int pixelStride = plane.getPixelStride();
            int i4 = i3 == 0 ? 1 : 2;
            int i5 = width / i4;
            int i6 = height / i4;
            byte[] bArr2 = new byte[((i5 - 1) * pixelStride) + 1];
            for (int i7 = 0; i7 < i6; i7++) {
                duplicate.position((((rect.top / i4) + i7) * rowStride) + ((rect.left / i4) * pixelStride));
                duplicate.get(bArr2, 0, bArr2.length);
                if (i3 == 0 && pixelStride == 1) {
                    System.arraycopy(bArr2, 0, bArr, i7 * width, width);
                } else {
                    if (i3 == 0) {
                        i = i7 * width;
                    } else {
                        i = (i3 == 1 ? 1 : 0) + (i7 * width) + (width * height);
                    }
                    int i8 = i3 == 0 ? 1 : 2;
                    for (int i9 = 0; i9 < i5; i9++) {
                        bArr[(i9 * i8) + i] = bArr2[i9 * pixelStride];
                    }
                }
            }
            i2 = i3 + 1;
        }
    }

    /* JADX INFO: Access modifiers changed from: private */
    public void obraz() throws Exception {
        st("Uruchamiam podgląd z kamery…");
        final DatagramSocket datagramSocket = new DatagramSocket((SocketAddress) null);
        this.udp = datagramSocket;
        datagramSocket.setReuseAddress(true);
        datagramSocket.bind(new InetSocketAddress(8554));
        this.net.bindSocket(datagramSocket);
        datagramSocket.setReceiveBufferSize(2097152);
        datagramSocket.setSoTimeout(6000);
        http("/gopro/camera/stream/stop");
        if (http("/gopro/camera/stream/start") != 200) {
            spij(1000L);
            if (http("/gopro/camera/stream/start") != 200 && http("/gp/gpControl/execute?p1=gpStream&a1=proto_v2&c1=restart") != 200) {
                throw new Stop("Kamera nie uruchomiła podglądu. Zatrzymaj w niej nagrywanie i spróbuj ponownie.");
            }
        }
        new Thread(new Runnable() { // from class: org.konradszewcctvg.gforce.ZGoPro.5
            @Override // java.lang.Runnable
            public void run() {
                try {
                    byte[] bytes = "_GPHD_:1:0:2:0.000000".getBytes("US-ASCII");
                    while (ZGoPro.this.dziala && ZGoPro.this.udp == datagramSocket && !datagramSocket.isClosed()) {
                        datagramSocket.send(new DatagramPacket(bytes, bytes.length, InetAddress.getByName(ZGoPro.IP), 8554));
                        ZGoPro.this.http("/gopro/camera/keep_alive");
                        Zrodlo.spij(2500L);
                    }
                } catch (IOException e) {
                }
            }
        }, "gf-gopro-czuwa").start();
        TsOdbior tsOdbior = new TsOdbior(new TsOdbior.Odbiorca() { // from class: org.konradszewcctvg.gforce.ZGoPro.6
            @Override // org.konradszewcctvg.gforce.TsOdbior.Odbiorca
            public void obraz(byte[] bArr, boolean z) {
                ZGoPro.this.dekoduj(bArr, z);
            }
        });
        byte[] bArr = new byte[65536];
        DatagramPacket datagramPacket = new DatagramPacket(bArr, bArr.length);
        int i = 0;
        while (this.dziala) {
            datagramPacket.setLength(bArr.length);
            try {
                datagramSocket.receive(datagramPacket);
                tsOdbior.dane(bArr, datagramPacket.getLength());
                i = 0;
            } catch (SocketTimeoutException e) {
                i++;
                if (i > 1) {
                    throw new Stop("Kamera przestała nadawać. Sprawdź, czy jest włączona i ma baterię.");
                }
                http("/gopro/camera/stream/start");
            }
        }
    }

    /* JADX INFO: Access modifiers changed from: private */
    public void polacz(String str, String str2) throws Exception {
        st("Łączę z Wi-Fi kamery. Potwierdź na telefonie.");
        final LinkedBlockingQueue linkedBlockingQueue = new LinkedBlockingQueue();
        ConnectivityManager connectivityManager = (ConnectivityManager) this.c.getSystemService("connectivity");
        this.cb = new ConnectivityManager.NetworkCallback() { // from class: org.konradszewcctvg.gforce.ZGoPro.4
            @Override // android.net.ConnectivityManager.NetworkCallback
            public void onAvailable(Network network) {
                ZGoPro.this.net = network;
                linkedBlockingQueue.offer("jest");
            }

            @Override // android.net.ConnectivityManager.NetworkCallback
            public void onLost(Network network) {
                ZGoPro.this.net = null;
                DatagramSocket datagramSocket = ZGoPro.this.udp;
                if (datagramSocket != null) {
                    datagramSocket.close();
                }
            }

            @Override // android.net.ConnectivityManager.NetworkCallback
            public void onUnavailable() {
                linkedBlockingQueue.offer("nie");
            }
        };
        connectivityManager.requestNetwork(new NetworkRequest.Builder().addTransportType(1).removeCapability(12).setNetworkSpecifier(new WifiNetworkSpecifier.Builder().setSsid(str).setWpa2Passphrase(str2).build()).build(), this.cb, 45000);
        Object poll = linkedBlockingQueue.poll(50L, TimeUnit.SECONDS);
        czyDziala();
        if (!"jest".equals(poll)) {
            throw new Stop("Telefon nie połączył się z Wi-Fi kamery. Potwierdź połączenie, gdy zapyta o nie telefon.");
        }
        spij(500L);
    }

    /* JADX INFO: Access modifiers changed from: private */
    public void sprzatnij() {
        DatagramSocket datagramSocket = this.udp;
        this.udp = null;
        if (datagramSocket != null) {
            datagramSocket.close();
        }
        if (this.cb != null) {
            try {
                ((ConnectivityManager) this.c.getSystemService("connectivity")).unregisterNetworkCallback(this.cb);
            } catch (IllegalArgumentException e) {
            }
        }
        this.cb = null;
        this.net = null;
        BluetoothGatt bluetoothGatt = this.gatt;
        this.gatt = null;
        if (bluetoothGatt != null) {
            try {
                bluetoothGatt.disconnect();
                bluetoothGatt.close();
            } catch (SecurityException e2) {
            }
        }
        this.ostatnia = 0L;
    }

    private void st(String str) {
        this.stan = str;
        this.blad = "";
        this.zmiana.run();
    }

    @Override // org.konradszewcctvg.gforce.Zrodlo
    byte[] jpeg(int i) {
        byte[] bArr = this.nv21;
        if (bArr == null) {
            return null;
        }
        ByteArrayOutputStream byteArrayOutputStream = new ByteArrayOutputStream(120000);
        new YuvImage(bArr, 17, this.w, this.h, null).compressToJpeg(new Rect(0, 0, this.w, this.h), i, byteArrayOutputStream);
        this.nv21 = null;
        return byteArrayOutputStream.toByteArray();
    }

    @Override // org.konradszewcctvg.gforce.Zrodlo
    void start() {
        this.dziala = true;
        new Thread(new Runnable() { // from class: org.konradszewcctvg.gforce.ZGoPro.1
            @Override // java.lang.Runnable
            public void run() {
                String str = null;
                String str2 = null;
                while (ZGoPro.this.dziala) {
                    if (str2 == null) {
                        try {
                            String[] bluetooth = ZGoPro.this.bluetooth();
                            str2 = bluetooth[0];
                            str = bluetooth[1];
                        } catch (SecurityException e) {
                            ZGoPro.this.blad = "Zgódź się na Bluetooth i włącz GoPro ponownie.";
                            ZGoPro.this.zmiana.run();
                            return;
                        } catch (Stop e2) {
                            if (!ZGoPro.this.dziala) {
                                return;
                            }
                            ZGoPro.this.blad = e2.getMessage();
                            str2 = null;
                        } catch (Exception e3) {
                            if (!ZGoPro.this.dziala) {
                                return;
                            }
                            ZGoPro.this.blad = "Połączenie z GoPro zostało przerwane. Łączę ponownie.";
                            str2 = null;
                        }
                    }
                    ZGoPro.this.polacz(str2, str);
                    ZGoPro.this.obraz();
                    ZGoPro.this.sprzatnij();
                    ZGoPro.this.zmiana.run();
                    for (int i = 0; i < 20 && ZGoPro.this.dziala; i++) {
                        Zrodlo.spij(200L);
                    }
                }
            }
        }, "gf-gopro").start();
    }

    @Override // org.konradszewcctvg.gforce.Zrodlo
    void stop() {
        if (this.dziala) {
            this.dziala = false;
            new Thread(new Runnable() { // from class: org.konradszewcctvg.gforce.ZGoPro.7
                @Override // java.lang.Runnable
                public void run() {
                    if (ZGoPro.this.net != null) {
                        ZGoPro.this.http("/gopro/camera/stream/stop");
                    }
                    DatagramSocket datagramSocket = ZGoPro.this.udp;
                    if (datagramSocket != null) {
                        datagramSocket.close();
                    }
                    Zrodlo.spij(300L);
                    ZGoPro.this.sprzatnij();
                    MediaCodec mediaCodec = ZGoPro.this.kod;
                    ZGoPro.this.kod = null;
                    if (mediaCodec != null) {
                        try {
                            mediaCodec.release();
                        } catch (RuntimeException e) {
                        }
                    }
                }
            }, "gf-gopro-stop").start();
        }
    }
}
