package org.konradszewcctvg.gforce;

import android.app.Activity;
import android.content.Context;
import android.content.Intent;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.hardware.Camera;
import android.os.Bundle;
import android.view.SurfaceHolder;
import android.view.SurfaceView;
import android.view.View;
import android.view.WindowInsets;
import android.widget.FrameLayout;
import android.widget.TextView;
import com.google.zxing.BinaryBitmap;
import com.google.zxing.DecodeHintType;
import com.google.zxing.PlanarYUVLuminanceSource;
import com.google.zxing.ReaderException;
import com.google.zxing.common.HybridBinarizer;
import com.google.zxing.qrcode.QRCodeReader;
import java.util.EnumMap;

/* loaded from: classes.dex */
public final class Skaner extends Activity implements SurfaceHolder.Callback, Camera.PreviewCallback {
    private Camera k;
    private volatile boolean liczy;
    private SurfaceView ob;
    private int ph;
    private int pw;

    private static final class Celownik extends View {
        private final Paint p;

        Celownik(Context context) {
            super(context);
            this.p = new Paint(3);
            this.p.setStyle(Paint.Style.STROKE);
        }

        @Override // android.view.View
        protected void onDraw(Canvas canvas) {
            float f = getResources().getDisplayMetrics().density;
            float min = Math.min(getWidth(), getHeight()) * 0.36f;
            float width = getWidth() / 2.0f;
            float height = (getHeight() / 2.0f) - (30.0f * f);
            float f2 = 34.0f * f;
            this.p.setStrokeWidth(f * 5.0f);
            this.p.setColor(-674517);
            for (int i = -1; i < 2; i += 2) {
                for (int i2 = -1; i2 < 2; i2 += 2) {
                    canvas.drawLine(width + (i * min), height + (i2 * min), width + (i * (min - f2)), height + (i2 * min), this.p);
                    canvas.drawLine(width + (i * min), height + (i2 * min), width + (i * min), height + (i2 * (min - f2)), this.p);
                }
            }
        }
    }

    static String czytaj(byte[] bArr, int i, int i2) {
        EnumMap enumMap = new EnumMap(DecodeHintType.class);
        enumMap.put((EnumMap) DecodeHintType.TRY_HARDER, (DecodeHintType) Boolean.TRUE);
        try {
            return new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(new PlanarYUVLuminanceSource(bArr, i, i2, 0, 0, i, i2, false))), enumMap).getText();
        } catch (ReaderException e) {
            return null;
        }
    }

    /* JADX INFO: Access modifiers changed from: private */
    public void dopasuj() {
        View view = (View) this.ob.getParent();
        int width = view.getWidth();
        int height = view.getHeight();
        if (width == 0 || this.pw == 0) {
            return;
        }
        float max = Math.max(width / this.ph, height / this.pw);
        this.ob.setLayoutParams(new FrameLayout.LayoutParams(Math.round(this.ph * max), Math.round(max * this.pw), 17));
    }

    @Override // android.app.Activity
    protected void onCreate(Bundle bundle) {
        super.onCreate(bundle);
        FrameLayout frameLayout = new FrameLayout(this);
        frameLayout.setBackgroundColor(-16777216);
        this.ob = new SurfaceView(this);
        this.ob.getHolder().addCallback(this);
        frameLayout.addView(this.ob, new FrameLayout.LayoutParams(-1, -1, 17));
        frameLayout.addView(new Celownik(this), new FrameLayout.LayoutParams(-1, -1));
        final TextView textView = new TextView(this);
        textView.setText("Skieruj aparat na kod QR ze sztabu");
        textView.setTextColor(-854812);
        textView.setTextSize(20.0f);
        textView.setGravity(17);
        textView.setPadding(24, 48, 24, 72);
        textView.setBackgroundColor(-1341123576);
        frameLayout.addView(textView, new FrameLayout.LayoutParams(-1, -2, 80));
        frameLayout.setOnApplyWindowInsetsListener(new View.OnApplyWindowInsetsListener() { // from class: org.konradszewcctvg.gforce.Skaner.1
            @Override // android.view.View.OnApplyWindowInsetsListener
            public WindowInsets onApplyWindowInsets(View view, WindowInsets windowInsets) {
                textView.setPadding(24, 48, 24, windowInsets.getSystemWindowInsetBottom() + 48);
                return windowInsets;
            }
        });
        setContentView(frameLayout);
    }

    @Override // android.hardware.Camera.PreviewCallback
    public void onPreviewFrame(final byte[] bArr, Camera camera) {
        if (this.liczy || bArr == null) {
            return;
        }
        this.liczy = true;
        final int i = this.pw;
        final int i2 = this.ph;
        new Thread(new Runnable() { // from class: org.konradszewcctvg.gforce.Skaner.3
            @Override // java.lang.Runnable
            public void run() {
                final String czytaj = Skaner.czytaj(bArr, i, i2);
                Skaner.this.runOnUiThread(new Runnable() { // from class: org.konradszewcctvg.gforce.Skaner.3.1
                    @Override // java.lang.Runnable
                    public void run() {
                        Skaner.this.liczy = false;
                        if (czytaj == null || !czytaj.startsWith("SGF1.") || Skaner.this.isFinishing()) {
                            return;
                        }
                        Skaner.this.setResult(-1, new Intent().putExtra("kod", czytaj));
                        Skaner.this.finish();
                    }
                });
            }
        }).start();
    }

    @Override // android.view.SurfaceHolder.Callback
    public void surfaceChanged(SurfaceHolder surfaceHolder, int i, int i2, int i3) {
    }

    @Override // android.view.SurfaceHolder.Callback
    public void surfaceCreated(SurfaceHolder surfaceHolder) {
        try {
            this.k = Camera.open();
            if (this.k == null) {
                throw new RuntimeException();
            }
            Camera.Parameters parameters = this.k.getParameters();
            Camera.Size size = null;
            for (Camera.Size size2 : parameters.getSupportedPreviewSizes()) {
                if (size2.width > 1920 || (size != null && size2.width * size2.height <= size.width * size.height)) {
                    size2 = size;
                }
                size = size2;
            }
            if (size != null) {
                parameters.setPreviewSize(size.width, size.height);
            }
            if (parameters.getSupportedFocusModes().contains("continuous-picture")) {
                parameters.setFocusMode("continuous-picture");
            }
            this.k.setParameters(parameters);
            Camera.CameraInfo cameraInfo = new Camera.CameraInfo();
            Camera.getCameraInfo(0, cameraInfo);
            this.k.setDisplayOrientation(cameraInfo.orientation);
            this.pw = parameters.getPreviewSize().width;
            this.ph = parameters.getPreviewSize().height;
            this.ob.post(new Runnable() { // from class: org.konradszewcctvg.gforce.Skaner.2
                @Override // java.lang.Runnable
                public void run() {
                    Skaner.this.dopasuj();
                }
            });
            this.k.setPreviewDisplay(surfaceHolder);
            this.k.setPreviewCallback(this);
            this.k.startPreview();
        } catch (Exception e) {
            setResult(0, new Intent().putExtra("blad", "Aparat jest niedostępny."));
            finish();
        }
    }

    @Override // android.view.SurfaceHolder.Callback
    public void surfaceDestroyed(SurfaceHolder surfaceHolder) {
        if (this.k == null) {
            return;
        }
        this.k.setPreviewCallback(null);
        this.k.stopPreview();
        this.k.release();
        this.k = null;
    }
}
