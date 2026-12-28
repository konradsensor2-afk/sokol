package org.konradszewcctvg.gforce;

/** Decyzje strażnika połączenia. Sprawdza co 10 s; sztab odpowiada na długi odbiór najpóźniej co 45 s. */
final class StraznikPolaczenia {
    static final long OKRES_MS = 10000L;
    /** Tyle ciszy wystarczy, żeby zapytać sztab, czy żyje. */
    static final long CISZA_MS = 20000L;
    /** Limit jednej próby; próby są dwie. */
    static final int PROBA_MS = 6000;
    /** Ostateczny limit odbioru bez żadnej porcji danych, dłuższy niż jego własny timeout (60 s). */
    static final long LIMIT_MS = 110000L;
    enum Decyzja { NIC, WZNOW, SPRAWDZ, ODSWIEZ }

    static Decyzja ocen(boolean aktywny, boolean polaczony, boolean odbiorZyje, long odbiorMs, long ciszaMs) {
        if (!aktywny) return Decyzja.NIC;
        if (!odbiorZyje) return Decyzja.WZNOW;
        // Bez łączności odbiornik sam ponawia próby i przełącza adresy.
        if (!polaczony) return Decyzja.NIC;
        if (odbiorMs >= LIMIT_MS) return Decyzja.ODSWIEZ;
        return ciszaMs >= CISZA_MS ? Decyzja.SPRAWDZ : Decyzja.NIC;
    }

    private StraznikPolaczenia() {}
}
