using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace GForce;

public sealed class KameryW : Widok
{
	public static readonly (string, string)[] Rodzaje = new (string, string)[7]
	{
		("dron", "Dron"),
		("gopro", "Kamera GoPro"),
		("termowizja", "Kamera termowizyjna"),
		("noktowizor", "Noktowizor"),
		("kamera", "Kamera sieciowa (IP)"),
		("bluetooth", "Kamera Bluetooth"),
		("inne", "Inne urządzenie")
	};

	private readonly StackPanel l = new StackPanel();

	private readonly UniformGrid g = new UniformGrid();

	private readonly Dictionary<string, Kafel> kafle = new Dictionary<string, Kafel>();

	private readonly HashSet<string> otwarte = new HashSet<string>();

	private readonly HashSet<string> znane = new HashSet<string>();

	private readonly Grid pusto = new Grid();

	private string duzy;

	private string slad;

	public KameryW()
	{
		Margin = new Thickness(8.0);
		Grid grid = new Grid
		{
			Children = 
			{
				(UIElement)pusto,
				(UIElement)g
			}
		};
		Children.Add(U.Siatka("330,8,*", null, U.Panel("Drony i kamery", "dron", l, null, przewijaj: true, 10.0), null, grid));
		SizeChanged += (object _, SizeChangedEventArgs _) =>
		{
			((Grid)Children[0]).ColumnDefinitions[0].Width = new GridLength((ActualWidth < 1050.0) ? 270 : 330);
		};
	}

	public static string Ikon(string r)
	{
		return r switch
		{
			"dron" => "dron", 
			"gopro" => "foto", 
			"termowizja" => "termo", 
			"noktowizor" => "noc", 
			_ => "kamera", 
		};
	}

	private static bool Nadaje(TelD t)
	{
		return t.kamera == "wlaczona";
	}

	public override void Odswiez()
	{
		string text = string.Join("|", Widok.D.zrodla.Select((ZrodloD z) => z.id + z.zywe + z.opis)) + string.Join("|", Widok.D.telefony.Select((TelD t) => t.id + t.kamera + t.woperacji + t.znak + TelefonyW.Online(t))) + string.Join(",", otwarte) + duzy + Motyw.Nocny;
		if (text == slad)
		{
			return;
		}
		slad = text;
		foreach (string item in (from z in Widok.D.zrodla
			where z.zywe
			select z.id).Concat(from t in Widok.D.telefony.Where(Nadaje)
			select t.id))
		{
			if (znane.Add(item))
			{
				otwarte.Add(item);
			}
		}
		foreach (string item2 in znane.Where((string i) => !Widok.D.zrodla.Any((ZrodloD z) => z.id == i && z.zywe) && !Widok.D.telefony.Any((TelD t) => t.id == i && Nadaje(t))).ToList())
		{
			znane.Remove(item2);
		}
		otwarte.RemoveWhere((string i) => !Widok.D.zrodla.Any((ZrodloD z) => z.id == i) && !Widok.D.telefony.Any((TelD t) => t.id == i && Nadaje(t)));
		Lista();
		Kafle();
	}

	private void Lista()
	{
		l.Children.Clear();
		l.Children.Add(U.Zawin(U.P("Dodaj urządzenie", "plus", Dodaj, Rodzaj.Glowny), U.P("Ekran / aparat telefonu", "telefon", TelefonObraz)).M(0.0, 0.0, 0.0, 12.0));
		if (Widok.D.zrodla.Count > 0)
		{
			l.Children.Add(U.T("Urządzenia", 14.0, "Mut", gruby: true).M(4.0, 0.0, 0.0, 4.0));
		}
		foreach (ZrodloD z in Widok.D.zrodla)
		{
			l.Children.Add(Wiersz(z.id, Ikon(z.rodzaj), z.nazwa, z.zywe ? "na żywo" : U.Naz(Rodzaje, z.rodzaj), z.zywe, U.P("", "kropki", () =>
			{
				Szczegoly(z);
			}, Rodzaj.Duch).Dymek("Połączenie i usuwanie"), () =>
			{
				Przelacz(z.id);
			}));
		}
		List<TelD> list = Widok.D.telefony.Where((TelD telD) => telD.zgoda != 0 && !telD.odlaczono.HasValue && (telD.woperacji == 1 || Nadaje(telD))).ToList();
		l.Children.Add(U.T("Telefony w operacji", 14.0, "Mut", gruby: true).M(4.0, 12.0, 0.0, 4.0));
		if (list.Count == 0)
		{
			l.Children.Add(U.T("Nikt jeszcze nie dołączył do operacji.", 15.0, "Mut").M(4.0, 2.0));
		}
		foreach (TelD t in list)
		{
			UIElementCollection children = l.Children;
			string id = t.id;
			string znak = t.znak;
			string op;
			if (Nadaje(t))
			{
				op = "na żywo";
			}
			else if (t.kamera == "prosba")
			{
				op = "czeka na zgodę osoby";
			}
			else if (t.kamera == "odmowa")
			{
				op = "osoba odmówiła";
			}
			else
			{
				op = (TelefonyW.Online(t) ? "obraz wyłączony" : "brak łączności");
			}
			children.Add(Wiersz(id, "telefon", znak, op, Nadaje(t), (Nadaje(t) || t.kamera == "prosba") ? null : U.Pa("Poproś", "kamera", () => Widok.Rob(() => Widok.Api("kamera/" + t.id + "/prosba", new { }))).Dymek("Poproś o obraz z kamery"), Nadaje(t) ? ((Action)(() =>
			{
				Przelacz(t.id);
			})) : null));
		}
	}

	private Przycisk Wiersz(string id, string ik, string n, string op, bool zywe, UIElement akcja, Action klik)
	{
		Przycisk p = new Przycisk(Rodzaj.Wiersz)
		{
			Aktywny = otwarte.Contains(id),
			Pasek = (zywe ? "Zielony" : "Czarny"),
			HorizontalContentAlignment = HorizontalAlignment.Stretch,
			Padding = new Thickness(10.0, 5.0, 6.0, 6.0)
		};
		p.Content = U.Siatka("auto,*,auto", null, new Ikona(ik, 25.0).Kol(zywe ? "Zielony" : "Mut").M(0.0, 0.0, 10.0), U.Pion(U.T(n, 16.0, "Tekst", gruby: true, zawin: false), U.T(op, 14.0, zywe ? "Zielony" : "Mut", gruby: false, zawin: false)).Srodek(), akcja);
		if (klik != null)
		{
			p.Click += (object _, RoutedEventArgs e) =>
			{
				if (e.OriginalSource == p)
				{
					klik();
				}
			};
		}
		return p;
	}

	private void Przelacz(string id)
	{
		if (!otwarte.Remove(id))
		{
			otwarte.Add(id);
		}
		if (duzy == id)
		{
			duzy = null;
		}
		slad = null;
		Odswiez();
	}

	public void Otworz(string id)
	{
		otwarte.Add(id);
		znane.Add(id);
		duzy = id;
		slad = null;
		Odswiez();
	}

	private void Kafle()
	{
		List<string> list = otwarte.Where((string i) => duzy == null || !otwarte.Contains(duzy) || i == duzy).ToList();
		foreach (string item in kafle.Keys.Where((string k) => !otwarte.Contains(k)).ToList())
		{
			kafle[item].Zamknij();
			kafle.Remove(item);
		}
		foreach (string x in otwarte.Where((string i) => !kafle.ContainsKey(i)))
		{
			ZrodloD zrodloD = Widok.D.zrodla.Find((ZrodloD q) => q.id == x);
			TelD t = Widok.D.telefony.Find((TelD q) => q.id == x);
			kafle[x] = new Kafel(x, zrodloD?.nazwa ?? t?.znak ?? "?", (zrodloD != null) ? Ikon(zrodloD.rodzaj) : "telefon", () =>
			{
				duzy = ((duzy == x) ? null : x);
				slad = null;
				Odswiez();
			}, () =>
			{
				Przelacz(x);
			}, (t != null) ? ((Action)(() =>
			{
				Widok.Rob(() => Widok.Api("kamera/" + t.id + "/koniec", new { }));
			})) : null);
		}
		int columns = ((list.Count <= 1) ? 1 : ((list.Count <= 4) ? 2 : ((list.Count <= 9) ? 3 : 4)));
		g.Columns = columns;
		if (!(from kafel in g.Children.OfType<Kafel>()
			select kafel.Id).SequenceEqual(list))
		{
			g.Children.Clear();
			foreach (string item2 in list)
			{
				g.Children.Add(kafle[item2]);
			}
		}
		pusto.Children.Clear();
		if (list.Count == 0)
		{
			pusto.Children.Add(U.Ramka(U.Pion(U.N("BRAK OBRAZU NA ŻYWO", 22.0, "Bursztyn"), U.T("Obraz pojawi się tu sam, gdy zacznie nadawać dron, kamera albo telefon.").M(0.0, 8.0)), "Tlo1", "Linia", 22.0, "Bursztyn").Poz(HorizontalAlignment.Center, VerticalAlignment.Center).Wmax(480.0));
		}
	}

	public override void Ukryto()
	{
		foreach (Kafel item in kafle.Values.Where((Kafel k) => !k.Nagrywa).ToList())
		{
			item.Zamknij();
			kafle.Remove(item.Id);
		}
		g.Children.Clear();
		slad = null;
	}

	private static (string s, string t)[] Sposoby(string r)
	{
		switch (r)
		{
		case "dron":
			return new (string, string)[3]
			{
				("rtmp", "Aplikacja drona nadaje do sztabu (RTMP)"),
				("telefon", "Telefon operatora udostępnia ekran"),
				("usb", "Kabel HDMI z kontrolera przez kartę USB")
			};
		case "gopro":
			return new (string, string)[3]
			{
				("telefon", "Przez telefon osoby z kamerą (Bluetooth i Wi-Fi)"),
				("rtmp", "Aplikacja GoPro Quik nadaje do sztabu (RTMP)"),
				("usb", "Kabel USB lub HDMI do tego komputera")
			};
		case "termowizja":
		case "noktowizor":
			return new (string, string)[3]
			{
				("telefon", "Telefon z aplikacją urządzenia udostępnia ekran"),
				("usb", "Kabel USB lub HDMI do tego komputera"),
				("adres", "Kamera w sieci (RTSP lub HTTP)")
			};
		case "bluetooth":
			return new (string, string)[3]
			{
				("usb", "Sparowane urządzenie wideo rozpoznane przez Windows"),
				("telefon", "Aplikacja producenta na telefonie (udostępnianie ekranu)"),
				("adres", "Strumień kamery przez Wi-Fi (RTSP lub HTTP)")
			};
		case "kamera":
			return new (string, string)[2]
			{
				("adres", "Kamera w sieci (RTSP lub HTTP)"),
				("usb", "Kamera USB w tym komputerze")
			};
		default:
			return new (string, string)[4]
			{
				("telefon", "Przez telefon"),
				("rtmp", "Urządzenie nadaje do sztabu (RTMP)"),
				("adres", "Adres w sieci (RTSP lub HTTP)"),
				("usb", "Kabel USB lub HDMI do tego komputera")
			};
		}
	}

	private void Dodaj()
	{
		ComboBox r = U.Lista(Rodzaje, "dron");
		ComboBox sp = new ComboBox
		{
			FontFamily = Czcionki.Tekst
		};
		TextBox n = U.Tx("Dron 1", "", 40);
		TextBox a = U.Tx("", "np. rtsp://login:haslo@192.168.1.50:554/stream1", 300);
		ComboBox ur = new ComboBox
		{
			FontFamily = Czcionki.Tekst
		};
		StackPanel pola = new StackPanel();
		Przycisk zap = null;
		r.SelectionChanged += (object _, SelectionChangedEventArgs _) =>
		{
			Spos();
		};
		sp.SelectionChanged += (object _, SelectionChangedEventArgs _) =>
		{
			Pola();
		};
		zap = U.Pa("Dodaj", "ok", async () =>
		{
			string s = sp.Wyb();
			string id = (await Klient.Api("zrodla", new
			{
				nazwa = n.Text,
				rodzaj = r.Wyb(),
				sposob = s,
				adres = ((s == "adres") ? a.Text.Trim() : ((s == "usb") ? (ur.Wyb() ?? "") : ""))
			})).GetProperty("id").GetString();
			if (s == "usb")
			{
				Ustawienia.Zapisz("usb." + id, "1");
			}
			otwarte.Add(id);
			Okno.Ja.ZamknijDialog();
			await Widok.S.Pobierz();
			if (s == "rtmp")
			{
				ZrodloD zrodloD = Widok.D.zrodla.Find((ZrodloD z) => z.id == id);
				if (zrodloD != null)
				{
					Szczegoly(zrodloD);
				}
			}
		}, Rodzaj.Glowny);
		Spos();
		Okno.Ja.Dialog("Dodaj urządzenie", "dron", U.Pion(U.Pole("Co podłączasz", r), U.Pole("Jak", sp), pola, U.Zawin(zap, U.P("Zamknij", null, Okno.Ja.ZamknijDialog))), 540.0);
		void Pola()
		{
			(a.Parent as Panel)?.Children.Remove(a);
			(ur.Parent as Panel)?.Children.Remove(ur);
			(n.Parent as Panel)?.Children.Remove(n);
			pola.Children.Clear();
			string text = sp.Wyb();
			if (text != null)
			{
				zap?.Wid(text != "telefon");
				if (text == "telefon")
				{
					pola.Children.Add(U.T(Telefon(r.Wyb())).M(0.0, 0.0, 0.0, 14.0));
				}
				else
				{
					pola.Children.Add(U.Pole("Nazwa", n));
					if (text == "adres")
					{
						pola.Children.Add(U.Pole("Adres obrazu", a, "Znajdziesz go w instrukcji lub aplikacji kamery."));
					}
					if (text == "usb")
					{
						if (r.Wyb() == "bluetooth")
						{
							pola.Children.Add(U.T("Sparuj kamerę w Windows. Obraz działa tylko wtedy, gdy sterownik udostępnia urządzenie wideo; samo parowanie Bluetooth nie przesyła obrazu.",14,"Mut"));
							pola.Children.Add(U.Zawin(U.P("Ustawienia Bluetooth","telefon",()=>{try{Process.Start(new ProcessStartInfo("ms-settings:bluetooth"){UseShellExecute=true});}catch(Exception){Okno.Ja.Komunikat("Otwórz ustawienia Bluetooth w Windows.",blad:true);}}), U.Pa("Odśwież kamery","ponow",Usb)).M(0,6,0,6));
						}
						pola.Children.Add(U.Pole("Urządzenie w tym komputerze", ur, "Program na tym komputerze musi być włączony, żeby obraz szedł do sztabu."));
						Usb();
					}
				}
			}
		}
		void Spos()
		{
			sp.Items.Clear();
			(string, string)[] array = Sposoby(r.Wyb());
			for (int i = 0; i < array.Length; i++)
			{
				var (tag, content) = array[i];
				sp.Items.Add(new ComboBoxItem
				{
					Tag = tag,
					Content = content,
					FontFamily = Czcionki.Tekst
				});
			}
			sp.SelectedIndex = 0;
			if (!n.IsKeyboardFocused)
			{
				n.Text = U.Naz(Rodzaje, r.Wyb()).Replace(" (IP)", "") + " " + (Enumerable.Count(Widok.D.zrodla, (ZrodloD z) => z.rodzaj == r.Wyb()) + 1);
			}
		}
		async Task Usb()
		{
			ur.Items.Clear();
			ur.Items.Add(new ComboBoxItem
			{
				Content = "Szukam…"
			});
			ur.SelectedIndex = 0;
			List<string> list = await Obraz.Urzadzenia();
			ur.Items.Clear();
			foreach (string item in list)
			{
				ur.Items.Add(new ComboBoxItem
				{
					Tag = item,
					Content = item,
					FontFamily = Czcionki.Tekst
				});
			}
			if (list.Count == 0)
			{
				ur.Items.Add(new ComboBoxItem
				{
					Content = "Windows nie udostępnia żadnej kamery wideo"
				});
			}
			ur.SelectedIndex = 0;
		}
	}

	private static void TelefonObraz()
	{
		var p=U.Pion(U.T("Poproś o obraz. Użytkownik telefonu sam wybiera aparat albo udostępnianie ekranu i wyraża zgodę. Może zakończyć udostępnianie w dowolnym momencie.",15,"Mut").M(0,0,0,10));
		if(Widok.D.operacja==null) p.Children.Add(U.T("Najpierw utwórz operację, żeby wysyłać prośby do telefonów.",15,"Bursztyn"));
		foreach(var t in Widok.D.telefony.Where(x=>Widok.D.operacja!=null&&x.zgoda!=0&&!x.odlaczono.HasValue))
		{
			p.Children.Add(U.Siatka("*,auto",null,U.T(t.znak,16),U.Pa("Poproś o obraz","kamera",async()=>{await Klient.Api("kamera/"+t.id+"/prosba",new{});Okno.Ja.Komunikat("Wysłano prośbę. Czekaj na zgodę użytkownika.");})).M(0,4,0,4));
		}
		p.Children.Add(U.T("Na Androidzie: Profil → Kamera → Kamera telefonu lub Ekran telefonu.",14,"Mut").M(0,8,0,0));
		Okno.Ja.Dialog("Udostępnianie ekranu i aparatu telefonu","kamera",new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=520},560);
	}

	private static string Telefon(string r)
	{
		if (!(r == "gopro"))
		{
			return "Nic tu nie dodawaj. Na telefonie z aplikacją " + ((r == "dron") ? "drona" : "urządzenia") + " trzeba otworzyć SOKÓŁ G-FORCE, zakładkę Profil, potem Kamera, i wybrać „Ekran telefonu”. Potem wystarczy przejść do tamtej aplikacji. Obraz pojawi się tu sam.";
		}
		return "Nic tu nie dodawaj. Osoba z kamerą otwiera w telefonie SOKÓŁ G-FORCE zakładkę Profil, potem Kamera i wybiera „GoPro”. Obraz pojawi się tu sam.";
	}

	private void Szczegoly(ZrodloD z)
	{
		StackPanel stackPanel = U.Pion(U.Wiersz("Rodzaj", U.Naz(Rodzaje, z.rodzaj)), U.Wiersz("Stan", z.zywe ? "na żywo" : (string.IsNullOrEmpty(z.opis) ? "gotowe, połączy się po otwarciu podglądu" : z.opis), z.zywe ? "Zielony" : "Tekst"));
		List<string> nadawanie = z.nadawanie;
		ContentControl kod;
		TextBox t;
		ComboBox ad;
		if (nadawanie != null && nadawanie.Count > 0)
		{
			kod = new ContentControl();
			t = U.Tx("", "", 300);
			t.IsReadOnly = true;
			ad = U.Lista(z.nadawanie.Select((string x) => (x: x, Host: new Uri(x).Host)));
			ad.SelectionChanged += (object _, SelectionChangedEventArgs _) =>
			{
				Ust();
			};
			Ust();
			stackPanel.Children.Add(U.Kreska(8.0));
			UIElementCollection children = stackPanel.Children;
			string t2;
			if (z.rodzaj == "gopro")
			{
				t2 = "W aplikacji GoPro Quik wybierz transmisję na żywo, platformę „Inne” albo „RTMP” i wklej ten adres.";
			}
			else
			{
				t2 = ((z.rodzaj == "dron") ? "W aplikacji drona (na przykład DJI Fly) włącz transmisję na żywo, wybierz RTMP i wklej ten adres." : "Wpisz ten adres RTMP w urządzeniu.");
			}
			children.Add(U.T(t2).M(0.0, 0.0, 0.0, 10.0));
			stackPanel.Children.Add(kod.M(0.0, 0.0, 0.0, 10.0));
			if (z.nadawanie.Count > 1)
			{
				stackPanel.Children.Add(U.Pole("Adres serwera", ad));
			}
			stackPanel.Children.Add(t.M(0.0, 0.0, 0.0, 10.0));
			stackPanel.Children.Add(U.T("Telefon lub kontroler musi być w tej samej sieci co serwer albo w VPN.", 14.0, "Mut").M(0.0, 0.0, 0.0, 10.0));
			stackPanel.Children.Add(U.P("Kopiuj adres", "kopiuj", () =>
			{
				try
				{
					Clipboard.SetText(t.Text);
					Okno.Ja.Komunikat("Adres skopiowany.");
				}
				catch (ExternalException)
				{
				}
			}).Poz(HorizontalAlignment.Left));
		}
		else if (!string.IsNullOrEmpty(z.adres))
		{
			stackPanel.Children.Add(U.Wiersz((z.sposob == "usb") ? "Urządzenie" : "Adres", z.adres));
		}
		if (z.sposob == "usb")
		{
			CheckBox c = U.Ptak("Urządzenie jest podłączone do tego komputera", Ustawienia.Czytaj("usb." + z.id) == "1");
			c.Click += (object _, RoutedEventArgs _) =>
			{
				Ustawienia.Zapisz("usb." + z.id, (c.IsChecked == true) ? "1" : "0");
			};
			stackPanel.Children.Add(c.M(0.0, 10.0));
		}
		stackPanel.Children.Add(U.Kreska(12.0));
		stackPanel.Children.Add(U.Zawin(U.P("Zamknij", "ok", Okno.Ja.ZamknijDialog, Rodzaj.Glowny), U.P("Usuń urządzenie", "kosz", () =>
		{
			Okno.Ja.Zapytaj("Usunąć urządzenie?", z.nazwa + " straci połączenie ze sztabem.", "Usuń", (string _) => Widok.Api("zrodla/" + z.id + "/usun", new { }), grozne: true);
		}, Rodzaj.Grozny)));
		Okno.Ja.Dialog(z.nazwa, Ikon(z.rodzaj), stackPanel, 500.0);
		void Ust()
		{
			t.Text = ad.Wyb();
			kod.Content = new Qr(ad.Wyb(), 190.0).Poz(HorizontalAlignment.Center);
		}
	}
}
