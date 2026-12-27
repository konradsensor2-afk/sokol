namespace GForce.Wspolne;

/// <summary>Jeden główny przycisk zakładki „Gogle VR”: co jest następnym krokiem. Bez WPF, żeby dało się to sprawdzić testem.</summary>
public sealed record VrKrok(string Klucz, string Przycisk, string Status, string Opis, string Kolor, bool Czynny = true)
{
	public sealed class We
	{
		public bool SerwerZna = true, Modul, Wylaczony, AdminTu, Sparowany, Wazny, Online, Sprzet, Mono, Profil, AkcjaTrwa, Live = true;
		public string Sesja, Powod, Telefon = "telefon", Akcja;
		public bool Utracona;
		public int ZaIle;
	}

	public static VrKrok Dla(We w)
	{
		if (!w.SerwerZna) return new("wymagania", "Sprawdź wymagania", "BRAK ZGODNEJ WERSJI", "Komputer z serwerem ma starszy program. Zaktualizuj go do wersji 12.1.0 lub nowszej. Reszta programu działa bez zmian.", "Bursztyn");
		if (!w.Modul) return w.AdminTu ? new("instaluj", "Zainstaluj moduł VR", "MODUŁ NIEZAINSTALOWANY", "Dodatek nie jest potrzebny do pracy sztabu. Bez niego wszystko działa jak dotąd.", "Mut") : new("instaluj", "Zainstaluj moduł VR", "MODUŁ NIEZAINSTALOWANY", "Moduł instaluje administrator na komputerze z serwerem.", "Mut", false);
		if (w.Wylaczony) return new("wlacz", "Włącz moduł VR", "MODUŁ WYŁĄCZONY", w.AdminTu ? "Moduł jest zainstalowany, ale wyłączony." : "Moduł włącza administrator na komputerze z serwerem.", "Mut", w.AdminTu);
		switch (w.Sesja)
		{
		case "czeka": return new("anuluj", "Anuluj", "CZEKAM NA TELEFON", $"Potwierdź otwarcie na telefonie {w.Telefon}. Zostało {w.ZaIle} s.", "Bursztyn");
		case "otwiera": return new("anuluj", "Anuluj", "TELEFON OTWIERA VR", "Telefon pobiera stan akcji i przygotowuje obraz.", "Bursztyn");
		case "aktywna" when w.Utracona: return new("ponow", "Połącz ponownie", "UTRATA ŁĄCZNOŚCI", "Telefon się nie odzywa. Gogle pokazują ostrzeżenie i wiek danych, a łączność wznowią same. Możesz też otworzyć VR od nowa.", "Czerwony");
		case "aktywna": return new("zakoncz", "Zakończ VR", "VR AKTYWNE", $"Telefon {w.Telefon} pokazuje akcję {w.Akcja}. Zamknięcie VR nie kończy akcji.", "Zielony");
		}
		// po odmowie, wygaśnięciu i końcu: komunikat i z powrotem właściwy krok
		string dop = string.IsNullOrEmpty(w.Powod) || w.Sesja == null ? "" : "Ostatnio: " + w.Powod + " ";
		if (!w.Sparowany) return new("paruj", "Połącz telefon", "BRAK TELEFONU", dop + "Potrzebny jest telefon z aplikacją SOKÓŁ G-FORCE 12.1.0, zalogowany do tego sztabu.", "Mut");
		if (!w.Wazny) return new("paruj", "Połącz telefon", "TELEFON BEZ DOSTĘPU", "Ten telefon został odłączony od sztabu. Połącz inny.", "Czerwony");
		if (!w.Sprzet) return new("sprzet", "Sprawdź sprzęt", "TELEFON POŁĄCZONY", "Na telefonie otworzy się test czujników, obrazu i sterowania.", "Bursztyn", w.Online);
		if (!w.Profil && !w.Mono) return new("gogle", "Skonfiguruj gogle", "BRAK PROFILU GOGLI", "Na telefonie wybierz gogle z listy albo zeskanuj kod QR z gogli. Bez gogli wybierz zwykły ekran.", "Bursztyn", w.Online);
		if (!w.Live) return new("live", "VR na żywo wyłączone", "LIVE WYŁĄCZONE", "Administrator wyłączył podgląd akcji w VR. Ćwiczenia na telefonie działają.", "Mut", false);
		if (!w.AkcjaTrwa) return new("akcja", "Wybierz akcję", "BRAK TRWAJĄCEJ AKCJI", dop + "VR na żywo działa tylko w trwającej akcji. Ćwiczenia uruchomisz na telefonie.", "Mut");
		return new("otworz", "PRZEJDŹ DO VR", w.Online ? "GOTOWE" : "TELEFON NIEOBECNY", dop + (w.Online ? $"Akcja {w.Akcja}, telefon {w.Telefon}. {(w.Mono ? "Zwykły ekran, bez gogli." : "Telefon zgodny, profil ustawiony. Ostrość obrazu ocenia człowiek.")}" : "Otwórz aplikację na telefonie. Prośba dotrze, gdy telefon się połączy."), w.Online ? "Zielony" : "Bursztyn");
	}
}
