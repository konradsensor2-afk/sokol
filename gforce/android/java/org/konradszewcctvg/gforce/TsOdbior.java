package org.konradszewcctvg.gforce;

import java.io.ByteArrayOutputStream;

/* loaded from: classes2.dex */
final class TsOdbior {
    private boolean dziura;
    private boolean hevc;
    private int ile;
    private final Odbiorca o;
    private int pmt = -1;
    private int wid = -1;
    private int licznik = -1;
    private final ByteArrayOutputStream pes = new ByteArrayOutputStream(200000);
    private final byte[] reszta = new byte[188];

    interface Odbiorca {
        void obraz(byte[] bArr, boolean z);
    }

    TsOdbior(Odbiorca odbiorca) {
        this.o = odbiorca;
    }

    private void oddaj() {
        if (this.pes.size() > 0 && !this.dziura) {
            this.o.obraz(this.pes.toByteArray(), this.hevc);
        }
        this.pes.reset();
    }

    /* JADX WARN: Code restructure failed: missing block: B:53:0x00dd, code lost:
    
        r10.wid = (r11[r0 + 2] & 255) | ((r11[r0 + 1] & 31) << 8);
     */
    /* JADX WARN: Code restructure failed: missing block: B:54:0x00f0, code lost:
    
        if (r4 != 36) goto L48;
     */
    /* JADX WARN: Code restructure failed: missing block: B:55:0x00f2, code lost:
    
        r10.hevc = r1;
     */
    /* JADX WARN: Code restructure failed: missing block: B:56:?, code lost:
    
        return;
     */
    /* JADX WARN: Code restructure failed: missing block: B:57:0x00f6, code lost:
    
        r1 = false;
     */
    /*
        Code decompiled incorrectly, please refer to instructions dump.
    */
    private void pakiet(byte[] bArr) {
        int i;
        boolean z = true;
        if ((bArr[1] & 128) != 0) {
            return;
        }
        boolean z2 = (bArr[1] & 64) != 0;
        int i2 = (bArr[2] & 255) | ((bArr[1] & 31) << 8);
        int i3 = (bArr[3] >> 4) & 3;
        int i4 = (i3 & 2) != 0 ? 4 + (bArr[4] & 255) + 1 : 4;
        if ((i3 & 1) == 0 || i4 >= 188) {
            return;
        }
        if (i2 == 0) {
            if (z2) {
                i4 += (bArr[i4] & 255) + 1;
            }
            if (i4 + 12 > 188 || bArr[i4] != 0) {
                return;
            }
            int i5 = ((i4 + 3) + (((bArr[i4 + 1] & 15) << 8) | (bArr[i4 + 2] & 255))) - 4;
            for (int i6 = i4 + 8; i6 + 4 <= Math.min(i5, 188); i6 += 4) {
                if (((bArr[i6] & 255) << 8) != 0 || bArr[i6 + 1] != 0) {
                    this.pmt = (bArr[i6 + 3] & 255) | ((bArr[i6 + 2] & 31) << 8);
                    return;
                }
            }
            return;
        }
        if (i2 != this.pmt) {
            if (i2 == this.wid) {
                int i7 = bArr[3] & 15;
                if (this.licznik >= 0 && i7 != ((this.licznik + 1) & 15)) {
                    this.dziura = true;
                }
                this.licznik = i7;
                if (z2) {
                    oddaj();
                    if (i4 + 9 >= 188 || bArr[i4] != 0 || bArr[i4 + 1] != 0 || bArr[i4 + 2] != 1) {
                        this.dziura = true;
                        return;
                    } else {
                        i = (bArr[i4 + 8] & 255) + 9 + i4;
                        this.dziura = false;
                    }
                } else {
                    i = i4;
                }
                if (i < 188) {
                    this.pes.write(bArr, i, 188 - i);
                }
                if (this.pes.size() > 4000000) {
                    this.pes.reset();
                    return;
                }
                return;
            }
            return;
        }
        if (!z2) {
            return;
        }
        int i8 = (bArr[i4] & 255) + 1 + i4;
        if (i8 + 12 > 188 || bArr[i8] != 2) {
            return;
        }
        int i9 = ((i8 + 3) + (((bArr[i8 + 1] & 15) << 8) | (bArr[i8 + 2] & 255))) - 4;
        int i10 = i8 + 12;
        int i11 = (bArr[i8 + 11] & 255) | ((bArr[i8 + 10] & 15) << 8);
        while (true) {
            i11 += i10;
            if (i11 + 5 > Math.min(i9, 188)) {
                return;
            }
            int i12 = bArr[i11] & 255;
            if (i12 == 27 || i12 == 36) {
                break;
            } else {
                i10 = (((bArr[i11 + 3] & 15) << 8) | (bArr[i11 + 4] & 255)) + 5;
            }
        }
    }

    void dane(byte[] bArr, int i) {
        int i2 = 0;
        while (i2 < i) {
            if (this.ile != 0 || bArr[i2] == 71) {
                int min = Math.min(188 - this.ile, i - i2);
                System.arraycopy(bArr, i2, this.reszta, this.ile, min);
                this.ile += min;
                i2 += min;
                if (this.ile == 188) {
                    this.ile = 0;
                    pakiet(this.reszta);
                }
            } else {
                i2++;
            }
        }
    }
}
