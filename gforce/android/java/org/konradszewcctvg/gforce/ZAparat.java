package org.konradszewcctvg.gforce;

import android.content.Context;
import android.graphics.Rect;
import android.graphics.SurfaceTexture;
import android.graphics.YuvImage;
import android.hardware.Camera;
import android.net.ConnectivityManager;
import android.net.NetworkInfo;
import android.view.OrientationEventListener;
import java.io.ByteArrayOutputStream;

/* loaded from: classes2.dex */
final class ZAparat extends Zrodlo implements Camera.PreviewCallback {
    private final Context c;
    private int h;
    private Camera k;
    private int montaz;
    private volatile int obrot;
    private OrientationEventListener or;
    private SurfaceTexture tx;
    private int w;
    private volatile byte[] yuv;

    ZAparat(Context context) {
        this.c = context;
    }

    @Override // org.konradszewcctvg.gforce.Zrodlo
    byte[] jpeg(int i) {
        byte[] bArr = this.yuv;
        if (bArr == null) {
            return null;
        }
        ByteArrayOutputStream byteArrayOutputStream = new ByteArrayOutputStream(120000);
        new YuvImage(bArr, 17, this.w, this.h, null).compressToJpeg(new Rect(0, 0, this.w, this.h), i, byteArrayOutputStream);
        this.yuv = null;
        return byteArrayOutputStream.toByteArray();
    }

    @Override // org.konradszewcctvg.gforce.Zrodlo
    int obrot() {
        return this.obrot;
    }

    @Override // android.hardware.Camera.PreviewCallback
    public void onPreviewFrame(byte[] bArr, Camera camera) {
        if (bArr == null) {
            return;
        }
        if (this.yuv == null) {
            this.yuv = (byte[]) bArr.clone();
        }
        camera.addCallbackBuffer(bArr);
    }

    @Override // org.konradszewcctvg.gforce.Zrodlo
    void start() throws Exception {
        try {
            Camera.CameraInfo cameraInfo = new Camera.CameraInfo();
            int i = 0;
            while (true) {
                if (i >= Camera.getNumberOfCameras()) {
                    i = 0;
                    break;
                }
                Camera.getCameraInfo(i, cameraInfo);
                if (cameraInfo.facing == 0) {
                    break;
                } else {
                    i++;
                }
            }
            Camera.getCameraInfo(i, cameraInfo);
            int i2 = cameraInfo.orientation;
            this.obrot = i2;
            this.montaz = i2;
            this.k = Camera.open(i);
            Camera.Parameters parameters = this.k.getParameters();
            NetworkInfo activeNetworkInfo = ((ConnectivityManager) this.c.getSystemService("connectivity")).getActiveNetworkInfo();
            boolean z = activeNetworkInfo != null && activeNetworkInfo.getType() == 1;
            int i3 = z ? 1920 : 1280;
            int i4 = z ? 1080 : 720;
            Camera.Size size = null;
            for (Camera.Size size2 : parameters.getSupportedPreviewSizes()) {
                if (size2.width > i3 || size2.height > i4 || (size != null && size2.width * size2.height <= size.width * size.height)) {
                    size2 = size;
                }
                size = size2;
            }
            if (size != null) {
                parameters.setPreviewSize(size.width, size.height);
            }
            parameters.setPreviewFormat(17);
            if (parameters.getSupportedFocusModes().contains("continuous-video")) {
                parameters.setFocusMode("continuous-video");
            }
            this.k.setParameters(parameters);
            this.w = parameters.getPreviewSize().width;
            this.h = parameters.getPreviewSize().height;
            this.tx = new SurfaceTexture(17);
            this.k.setPreviewTexture(this.tx);
            for (int i5 = 0; i5 < 3; i5++) {
                this.k.addCallbackBuffer(new byte[((this.w * this.h) * 3) / 2]);
            }
            this.k.setPreviewCallbackWithBuffer(this);
            this.k.startPreview();
            this.or = new OrientationEventListener(this.c) { // from class: org.konradszewcctvg.gforce.ZAparat.1
                @Override // android.view.OrientationEventListener
                public void onOrientationChanged(int i6) {
                    if (i6 != -1) {
                        ZAparat.this.obrot = (ZAparat.this.montaz + (((i6 + 45) / 90) * 90)) % 360;
                    }
                }
            };
            if (this.or.canDetectOrientation()) {
                this.or.enable();
            }
        } catch (Exception e) {
            this.blad = "Kamera jest zajęta albo niedostępna.";
            throw e;
        }
    }

    @Override // org.konradszewcctvg.gforce.Zrodlo
    void stop() {
        if (this.or != null) {
            this.or.disable();
        }
        if (this.k != null) {
            try {
                this.k.setPreviewCallbackWithBuffer(null);
                this.k.stopPreview();
            } catch (RuntimeException e) {
            }
            this.k.release();
            this.k = null;
        }
        if (this.tx != null) {
            this.tx.release();
        }
        this.tx = null;
    }
}
