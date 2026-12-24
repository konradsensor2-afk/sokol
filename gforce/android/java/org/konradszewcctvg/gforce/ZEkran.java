package org.konradszewcctvg.gforce;

import android.content.Context;
import android.content.Intent;
import android.graphics.Bitmap;
import android.hardware.display.VirtualDisplay;
import android.media.Image;
import android.media.ImageReader;
import android.media.projection.MediaProjection;
import android.media.projection.MediaProjectionManager;
import android.os.Handler;
import android.os.Looper;
import android.util.DisplayMetrics;
import android.view.WindowManager;
import java.io.ByteArrayOutputStream;
import java.nio.ByteBuffer;

/* loaded from: classes2.dex */
final class ZEkran extends Zrodlo {
    private final Context c;
    private int h;
    private ImageReader ir;
    private final Runnable koniec;
    private MediaProjection m;
    private VirtualDisplay vd;
    private int w;
    private final Intent zgoda;

    ZEkran(Context context, Intent intent, Runnable runnable) {
        this.c = context;
        this.zgoda = intent;
        this.koniec = runnable;
    }

    private int[] rozmiar() {
        DisplayMetrics m = new DisplayMetrics();
        ((WindowManager) this.c.getSystemService("window")).getDefaultDisplay().getRealMetrics(m);
        float skala = Math.min(1.0f, 1280.0f / Math.max(m.widthPixels, m.heightPixels));
        return new int[]{Math.round(m.widthPixels * skala) & (-2), Math.round(m.heightPixels * skala) & (-2), Math.max(120, Math.round(skala * m.densityDpi))};
    }

    @Override // org.konradszewcctvg.gforce.Zrodlo
    synchronized byte[] jpeg(int i) {
        byte[] bArr = null;
        synchronized (this) {
            if (this.ir != null) {
                int[] rozmiar = rozmiar();
                if (rozmiar[0] == this.w && rozmiar[1] == this.h) {
                    Image acquireLatestImage = this.ir.acquireLatestImage();
                    if (acquireLatestImage != null) {
                        try {
                            Image.Plane plane = acquireLatestImage.getPlanes()[0];
                            ByteBuffer buffer = plane.getBuffer();
                            int rowStride = plane.getRowStride() / plane.getPixelStride();
                            Bitmap createBitmap = Bitmap.createBitmap(rowStride, this.h, Bitmap.Config.ARGB_8888);
                            createBitmap.copyPixelsFromBuffer(buffer);
                            Bitmap createBitmap2 = rowStride == this.w ? createBitmap : Bitmap.createBitmap(createBitmap, 0, 0, this.w, this.h);
                            ByteArrayOutputStream byteArrayOutputStream = new ByteArrayOutputStream(150000);
                            createBitmap2.compress(Bitmap.CompressFormat.JPEG, i, byteArrayOutputStream);
                            if (createBitmap2 != createBitmap) {
                                createBitmap2.recycle();
                            }
                            createBitmap.recycle();
                            bArr = byteArrayOutputStream.toByteArray();
                        } finally {
                            acquireLatestImage.close();
                        }
                    }
                } else {
                    this.w = rozmiar[0];
                    this.h = rozmiar[1];
                    ImageReader imageReader = this.ir;
                    this.ir = ImageReader.newInstance(this.w, this.h, 1, 3);
                    this.vd.resize(this.w, this.h, rozmiar[2]);
                    this.vd.setSurface(this.ir.getSurface());
                    imageReader.close();
                }
            }
        }
        return bArr;
    }

    @Override // org.konradszewcctvg.gforce.Zrodlo
    synchronized void start() throws Exception {
        try {
            Handler handler = new Handler(Looper.getMainLooper());
            this.m = ((MediaProjectionManager) this.c.getSystemService("media_projection")).getMediaProjection(-1, this.zgoda);
            this.m.registerCallback(new MediaProjection.Callback() { // from class: org.konradszewcctvg.gforce.ZEkran.1
                @Override // android.media.projection.MediaProjection.Callback
                public void onStop() {
                    ZEkran.this.koniec.run();
                }
            }, handler);
            int[] rozmiar = rozmiar();
            this.w = rozmiar[0];
            this.h = rozmiar[1];
            this.ir = ImageReader.newInstance(this.w, this.h, 1, 3);
            this.vd = this.m.createVirtualDisplay("sokol", this.w, this.h, rozmiar[2], 16, this.ir.getSurface(), null, handler);
        } catch (Exception e) {
            this.blad = "Telefon nie pozwolił udostępnić ekranu. Spróbuj ponownie.";
            throw e;
        }
    }

    @Override // org.konradszewcctvg.gforce.Zrodlo
    synchronized void stop() {
        if (this.vd != null) {
            this.vd.release();
        }
        this.vd = null;
        if (this.ir != null) {
            this.ir.close();
        }
        this.ir = null;
        if (this.m != null) {
            this.m.stop();
        }
        this.m = null;
    }
}
