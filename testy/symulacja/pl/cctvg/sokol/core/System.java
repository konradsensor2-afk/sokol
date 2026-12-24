package pl.cctvg.sokol.core;

/** Tylko do testów: przesłania java.lang.System w pakiecie Engine, żeby dało się udawać zły zegar w telefonie. */
public final class System {
    public static final InheritableThreadLocal<Long> PRZESUNIECIE = new InheritableThreadLocal<>();
    public static long currentTimeMillis() {
        Long o = PRZESUNIECIE.get();
        return java.lang.System.currentTimeMillis() + (o == null ? 0 : o);
    }
    public static void arraycopy(Object a, int b, Object c, int d, int e) { java.lang.System.arraycopy(a, b, c, d, e); }
    public static long nanoTime() { return java.lang.System.nanoTime(); }
}
