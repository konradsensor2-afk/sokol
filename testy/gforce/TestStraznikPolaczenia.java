package org.konradszewcctvg.gforce;

public final class TestStraznikPolaczenia {
    private static void sprawdz(String opis, StraznikPolaczenia.Decyzja oczek, boolean aktywny, boolean ok, boolean zyje, long ms) {
        StraznikPolaczenia.Decyzja d = StraznikPolaczenia.ocen(aktywny, ok, zyje, ms);
        if (d != oczek) throw new AssertionError(opis + ": " + d + " != " + oczek);
        System.out.println("OK: " + opis);
    }
    public static void main(String[] args) {
        var nic = StraznikPolaczenia.Decyzja.NIC;
        var wznow = StraznikPolaczenia.Decyzja.WZNOW;
        var odswiez = StraznikPolaczenia.Decyzja.ODSWIEZ;
        sprawdz("brak aktywnego konta", nic, false, false, false, 200000);
        sprawdz("zdrowe połączenie", nic, true, true, true, 0);
        sprawdz("zwykły długi odbiór 75 s", nic, true, true, true, 75000);
        sprawdz("tuż przed limitem", nic, true, true, true, 109999);
        sprawdz("brak odpowiedzi przez 110 s", odswiez, true, true, true, 110000);
        sprawdz("offline: nie przerywa normalnej pętli ponawiania", nic, true, false, true, 500000);
        sprawdz("zakończony wątek odbioru", wznow, true, true, false, 0);
        sprawdz("zakończony wątek bez sieci", wznow, true, false, false, 0);
        sprawdz("nowa odpowiedź zeruje wiek", nic, true, true, true, 1000);
        System.out.println("9/9 przypadków zaliczonych");
    }
}
