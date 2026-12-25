using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace GForce;

public sealed class KartaW : Widok
{
	private readonly StackPanel l = new StackPanel();

	private readonly StackPanel h = new StackPanel();

	public KartaW()
	{
		Margin = new Thickness(8.0);
		Children.Add(U.Siatka("1.2*,8,1*", null, U.Panel("Moja karta", "osoba", l, null, przewijaj: true, 20.0), null, U.Przewin(U.Pion(U.Panel("Zmiana hasła", "klucz", h, null, przewijaj: false, 20.0), U.Panel("Wielkość programu", "pelny", U.Pion(U.T("Na dużych ekranach, także 4K, program powiększa się sam. Tutaj ustawisz własną wielkość.", 16.0, "Mut").M(0.0, 0.0, 0.0, 12.0), U.Zawin(U.P("Mniejszy", "minus", () =>
		{
			Okno.Ja.Powieksz(-10);
		}), U.P("Większy", "plus", () =>
		{
			Okno.Ja.Powieksz(10);
		}), U.P("Dopasuj do ekranu", "pelny", () =>
		{
			Okno.Ja.Powieksz(0);
		})), U.T("Skróty: Ctrl i plus, Ctrl i minus, Ctrl i 0. Pełny ekran: F11.", 14.0, "Mut").M(0.0, 10.0)), null, przewijaj: false, 20.0).M(0.0, 8.0)))));
		PasswordBox a = new PasswordBox
		{
			MaxLength = 128
		};
		PasswordBox b = new PasswordBox
		{
			MaxLength = 128
		};
		PasswordBox c = new PasswordBox
		{
			MaxLength = 128
		};
		UIElement[] array = new UIElement[4]
		{
			U.Pole("Obecne hasło", a),
			U.Pole("Nowe hasło (co najmniej 8 znaków)", b),
			U.Pole("Powtórz nowe hasło", c),
			U.Pa("Zmień hasło", "ok", async () =>
			{
				await Klient.Api("haslo", new
				{
					stare = a.Password,
					haslo = b.Password,
					haslo2 = c.Password
				});
				a.Clear();
				b.Clear();
				c.Clear();
				Okno.Ja.Komunikat("Hasło zmienione. Inne urządzenia zostały wylogowane.");
			}, Rodzaj.Glowny)
		};
		foreach (UIElement element in array)
		{
			h.Children.Add(element);
		}
	}

	public override void Odswiez()
	{
		l.Children.Clear();
		Osoba j = Widok.D.ja;
		UIElement[] array = new UIElement[12]
		{
			SztabW.Podpis(j, (j.super == 1) ? "Administrator główny" : U.Rola(j.rola), 150.0),
			U.Zawin(U.P("Zmień zdjęcie", "foto", () =>
			{
				ZmienFoto(j.id);
			}, Rodzaj.Glowny), (j.mafoto == 1) ? U.Pa("Usuń zdjęcie", "kosz", () => Widok.Rob(() => Widok.Api("foto", new
			{
				foto = ""
			}))) : null).M(0.0, 16.0),
			U.T("Zdjęcie pokazuje się przy Twoich rozkazach, komunikatach i meldunkach.", 15.0, "Mut").M(0.0, 8.0, 0.0, 12.0),
			U.Kreska(),
			U.Wiersz("Imię i nazwisko", j.imie + " " + j.nazwisko),
			null,
			null,
			null,
			null,
			null,
			null,
			null
		};
		string stopien = j.stopien;
		array[5] = U.Wiersz("Stopień", (stopien != null && stopien.Length > 0) ? j.stopien : "nie podano");
		stopien = j.stanowisko;
		array[6] = U.Wiersz("Stanowisko", (stopien != null && stopien.Length > 0) ? j.stanowisko : "nie podano");
		array[7] = U.Wiersz("Login", j.login);
		array[8] = U.Wiersz("Sztab", Widok.D.sztab.nazwa);
		array[9] = U.Wiersz("Przydział", Widok.D.Je(j.jednostka)?.nazwa ?? "Bez formacji");
		long? decyzjaczas = j.decyzjaczas;
		array[10] = U.Wiersz("Konto", "aktywne" + ((!decyzjaczas.HasValue) ? "" : string.Concat(", ", str3: Geo.Dhm(decyzjaczas.GetValueOrDefault()), str1: j.decyzjakto, str2: ", ")));
		decyzjaczas = Widok.D.sztab.wazne;
		object obj;
		if (decyzjaczas.HasValue)
		{
			long valueOrDefault = decyzjaczas.GetValueOrDefault();
			obj = U.Wiersz("Uprawnienia sztabu", "do " + Geo.Czas(valueOrDefault).ToString("dd.MM.yyyy"));
		}
		else
		{
			obj = null;
		}
		array[11] = (UIElement)obj;
		UIElement[] array2 = array;
		foreach (UIElement uIElement in array2)
		{
			if (uIElement != null)
			{
				l.Children.Add(uIElement);
			}
		}
	}

	public static async Task ZmienFoto(string id, string plik = null)
	{
		if (plik == null)
		{
			OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Filter = "Zdjęcia|*.jpg;*.jpeg;*.png;*.bmp",
				Title = "Wybierz zdjęcie"
			};
			if (openFileDialog.ShowDialog() != true)
			{
				return;
			}
			plik = openFileDialog.FileName;
		}
		try
		{
			byte[] b = Klient.Przytnij(plik);
			await Widok.Rob(() => Widok.Api("foto/" + id, new
			{
				foto = Convert.ToBase64String(b)
			}), "Zdjęcie zapisane.");
		}
		catch (Exception ex) when (((ex is IOException || ex is NotSupportedException || ex is FileFormatException || ex is ArgumentException) ? 1 : 0) != 0)
		{
			Okno.Ja.Komunikat("Nie udało się odczytać tego zdjęcia. Wybierz plik JPG lub PNG.", blad: true);
		}
	}
}
