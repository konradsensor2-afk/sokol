package org.konradszewcctvg.gforce;

/** Lokalne nadzorowanie długiego odbioru. Bez dodatkowych żądań i bez zmiany protokołu. */
final class StraznikPolaczenia {
    static final long OKRES_MS = 10000L;
    // Odbiór ma timeout odczytu 75 s, plus czas ustanawiania połączenia.
    static final long LIMIT_MS = 110000L;
    enum Decyzja { NIC, WZNOW, ODSWIEZ }

    static Decyzja ocen(boolean aktywny, boolean polaczony, boolean odbiorZyje, long wiekMs) {
        if (!aktywny) return Decyzja.NIC;
        if (!odbiorZyje) return Decyzja.WZNOW;
        if (polaczony && wiekMs >= LIMIT_MS) return Decyzja.ODSWIEZ;
        // Offline: istniejący odbiornik stosuje ograniczone próby i przełącza adresy.
        return Decyzja.NIC;
    }

    private StraznikPolaczenia() {}
}
