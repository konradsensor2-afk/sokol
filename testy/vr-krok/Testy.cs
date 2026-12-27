// Tabela stanów z punktu 3 zlecenia VR: jeden główny przycisk w każdym stanie. dotnet run --project testy/vr-krok
using System;
using GForce.Wspolne;
int zle = 0;
VrKrok.We G() => new() { Modul = true, AdminTu = true, Sparowany = true, Wazny = true, Online = true, Sprzet = true, Profil = true, AkcjaTrwa = true, Akcja = "Próba", Telefon = "SOKÓŁ-01" };
void S(string opis, Action<VrKrok.We> z, string przycisk, string klucz, bool czynny = true) { var w = G(); z(w); var k = VrKrok.Dla(w); bool ok = k.Przycisk == przycisk && k.Klucz == klucz && k.Czynny == czynny && k.Status != "" && k.Opis != ""; if (!ok) zle++; Console.WriteLine($"{(ok ? "OK    " : "BŁĄD  ")}{opis}: [{k.Przycisk}] {k.Status}"); }
S("brak rozszerzenia", w => w.Modul = false, "Zainstaluj moduł VR", "instaluj");
S("brak rozszerzenia, nie administrator", w => { w.Modul = false; w.AdminTu = false; }, "Zainstaluj moduł VR", "instaluj", false);
S("brak zgodnej aktualizacji", w => w.SerwerZna = false, "Sprawdź wymagania", "wymagania");
S("moduł wyłączony", w => w.Wylaczony = true, "Włącz moduł VR", "wlacz");
S("brak telefonu", w => w.Sparowany = false, "Połącz telefon", "paruj");
S("telefon odłączony od sztabu", w => w.Wazny = false, "Połącz telefon", "paruj");
S("telefon połączony", w => w.Sprzet = false, "Sprawdź sprzęt", "sprzet");
S("brak profilu", w => w.Profil = false, "Skonfiguruj gogle", "gogle");
S("telefon bez żyroskopu: zwykły ekran nie wymaga profilu", w => { w.Profil = false; w.Mono = true; }, "PRZEJDŹ DO VR", "otworz");
S("brak akcji LIVE", w => w.AkcjaTrwa = false, "Wybierz akcję", "akcja");
S("LIVE wyłączone przez administratora", w => w.Live = false, "VR na żywo wyłączone", "live", false);
S("gotowość", w => { }, "PRZEJDŹ DO VR", "otworz");
S("czeka na telefon: drugiego kliknięcia nie ma", w => w.Sesja = "czeka", "Anuluj", "anuluj");
S("telefon otwiera", w => w.Sesja = "otwiera", "Anuluj", "anuluj");
S("sesja otwarta", w => w.Sesja = "aktywna", "Zakończ VR", "zakoncz");
S("utrata łączności", w => { w.Sesja = "aktywna"; w.Utracona = true; }, "Połącz ponownie", "ponow");
foreach (var (st, p) in new[] { ("odmowa", "Odmowa na telefonie."), ("wygasla", "Telefon nie odpowiedział na prośbę."), ("koniec", "Zamknięto na telefonie.") }) { S("po: " + st, w => { w.Sesja = st; w.Powod = p; }, "PRZEJDŹ DO VR", "otworz"); var w2 = G(); w2.Sesja = st; w2.Powod = p; if (!VrKrok.Dla(w2).Opis.Contains(p)) { zle++; Console.WriteLine("BŁĄD  brak powodu"); } }
Console.WriteLine((zle == 0 ? "ZALICZONY" : "NIEZALICZONY") + " kroki VR, błędów: " + zle); return zle;
