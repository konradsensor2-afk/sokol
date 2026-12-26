using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;

namespace GForce;

public sealed class Okno : Window
{
	private struct MONITORINFO
	{
		public int cb;

		public int l;

		public int t;

		public int r;

		public int b;

		public int wl;

		public int wt;

		public int wr;

		public int wb;

		public int f;
	}

	public static Okno Ja;

	private readonly Grid tresc = new Grid();

	private readonly Grid dialogi = new Grid();

	private readonly StackPanel kom = new StackPanel();

	private readonly Border rama = new Border();

	private readonly Przycisk maks;

	public Sztab Sztab;

	public Start Start;

	private readonly ScaleTransform skala = new ScaleTransform(1.0, 1.0);

	private readonly Grid uklad;

	private IInputElement przed;

	private readonly Grid belka;

	private bool pelny;

	private WindowState przedPelnym;

	public static double Skala => Ja?.skala.ScaleX ?? 1.0;

	public double Samoczynna => Math.Clamp(Math.Floor(Math.Min(rama.ActualWidth / 1920.0, rama.ActualHeight / 1080.0) * 20.0 + 0.02) / 20.0, 1.0, 2.5);

	public bool DialogOtwarty => dialogi.Children.Count > 0;

	public bool PelnyEkran
	{
		get
		{
			return pelny;
		}
		set
		{
			if (pelny != value)
			{
				pelny = value;
				belka.Wid(!value);
				if (value)
				{
					przedPelnym = WindowState;
					nint handle = new WindowInteropHelper(this).Handle;
					MONITORINFO i = new MONITORINFO
					{
						cb = 40
					};
					GetMonitorInfoW(MonitorFromWindow(handle, 2u), ref i);
					WindowState = WindowState.Normal;
					ResizeMode = ResizeMode.NoResize;
					SetWindowPos(handle, 0, i.l, i.t, i.r - i.l, i.b - i.t, 32u);
					Komunikat("Cały ekran. Wróć klawiszem Esc lub F11.");
				}
				else
				{
					ResizeMode = ResizeMode.CanResize;
					Width = 1440.0;
					Height = 860.0;
					Left = Math.Max(0.0, (SystemParameters.WorkArea.Width - 1440.0) / 2.0);
					Top = Math.Max(0.0, (SystemParameters.WorkArea.Height - 860.0) / 2.0);
					WindowState = przedPelnym;
				}
			}
		}
	}

	public Okno(Func<UIElement> tresc0 = null)
	{
		Ja = this;
		Title = "Sokół G-Force V12";
		Width = 1440.0;
		Height = 860.0;
		MinWidth = 900.0;
		MinHeight = 540.0;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		UseLayoutRounding = true;
		FontFamily = Czcionki.Tekst;
		TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
		RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
		Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Zasoby/ikona.png"));
		SetResourceReference(Control.BackgroundProperty, "Tlo0");
		WindowState = WindowState.Maximized;
		WindowStyle = WindowStyle.None;
		WindowChrome.SetWindowChrome(this, new WindowChrome
		{
			CaptionHeight = 34.0,
			ResizeBorderThickness = new Thickness(6.0),
			GlassFrameThickness = new Thickness(0.0),
			CornerRadius = new CornerRadius(0.0),
			UseAeroCaptionButtons = false
		});
		maks = B("pelny", "Maksymalizuj", () =>
		{
			WindowState = ((WindowState != WindowState.Maximized) ? WindowState.Maximized : WindowState.Normal);
		});
		Grid grid = U.Siatka("auto,*,auto", null, U.Poziom(new Sokol(28.0).Kol("Aktywny").M(12.0, 0.0, 10.0).Srodek(), U.T("SOKÓŁ G-Force V12", 15.0, "Tekst", gruby: true), U.T("  Sztab Dowodzenia", 15.0, "Mut")), null, U.Poziom((tresc0 != null) ? null : B("ponow", "Aktualizacje (masz wersję " + App.Wersja + ")", () => _ = Upgrader.Recznie()), B("minus", "Minimalizuj", () =>
		{
			WindowState = WindowState.Minimized;
		}), maks, B("x", "Zamknij", Close)));
		grid.Height = 34.0;
		grid.SetResourceReference(Panel.BackgroundProperty, "Tlo1");
		belka = grid;
		kom.Poz(HorizontalAlignment.Center, VerticalAlignment.Bottom).M(0.0, 0.0, 0.0, 26.0);
		Panel.SetZIndex(kom, 9);
		dialogi.Visibility = Visibility.Collapsed;
		Grid grid2 = new Grid
		{
			RowDefinitions = 
			{
				new RowDefinition
				{
					Height = GridLength.Auto
				},
				new RowDefinition()
			},
			Children = { (UIElement)grid }
		};
		Grid.SetRow(tresc, 1);
		Grid.SetRow(dialogi, 1);
		Grid.SetRow(kom, 1);
		grid2.LayoutTransform = skala;
		uklad = grid2;
		grid2.Children.Add(tresc);
		grid2.Children.Add(dialogi);
		grid2.Children.Add(kom);
		rama.Child = grid2;
		Content = rama;
		StateChanged += delegate
		{
			rama.Padding = ((WindowState == WindowState.Maximized) ? new Thickness(SystemParameters.WindowResizeBorderThickness.Left + 1.0) : new Thickness(0.0));
		};
		PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.F11)
			{
				PelnyEkran = !PelnyEkran;
				e.Handled = true;
			}
			else if (e.Key == Key.Escape && dialogi.Children.Count > 0)
			{
				ZamknijDialog();
				e.Handled = true;
			}
			else if (e.Key == Key.Escape && Sztab != null && Sztab.Mapa.M.Podpowiedz == null && Sztab.Mapa.ZamknijRozkaz(_: true))
			{
				e.Handled = true;
			}
			else if (e.Key == Key.Escape && PelnyEkran && Sztab?.Mapa.M.Podpowiedz == null && !(Keyboard.FocusedElement is TextBox))
			{
				PelnyEkran = false;
				e.Handled = true;
			}
			else if (e.Key == Key.F1 && Sztab != null)
			{
				MapaPanel.Slownik();
				e.Handled = true;
			}
			else if (Sztab != null && dialogi.Children.Count == 0 && Sztab.Klawisz(e))
			{
				e.Handled = true;
			}
			else if (e.Key == Key.F9)
			{
				Noc();
				e.Handled = true;
			}
		};
		rama.SizeChanged += delegate
		{
			Skaluj();
		};
		PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			if (Keyboard.Modifiers == ModifierKeys.Control)
			{
				Key key = e.Key;
				int num;
				if (key == Key.Add || key == Key.OemPlus)
				{
					num = 10;
				}
				else
				{
					Key key2 = e.Key;
					int num2;
					if (key2 == Key.Subtract || key2 == Key.OemMinus)
					{
						num2 = -10;
					}
					else
					{
						Key key3 = e.Key;
						num2 = ((key3 != Key.D0 && key3 != Key.NumPad0) ? 99 : 0);
					}
					num = num2;
				}
				int num3 = num;
				if (num3 != 99)
				{
					Powieksz(num3);
					e.Handled = true;
				}
			}
		};
		if (tresc0 == null)
		{
			PokazStart();
			return;
		}
		Rect workArea = SystemParameters.WorkArea;
		WindowStartupLocation = WindowStartupLocation.Manual;
		Left = workArea.Left;
		Top = workArea.Top;
		Width = workArea.Width;
		Height = workArea.Height;
		string[] array = Environment.GetEnvironmentVariable("SOKOL_GF_OKNO")?.Split('x');
		if (array != null && array.Length == 2)
		{
			string s = array[0];
			string s2 = array[1];
			if (int.TryParse(s, out var result) && int.TryParse(s2, out var result2))
			{
				Width = result;
				Height = result2;
				goto IL_0496;
			}
		}
		WindowState = WindowState.Maximized;
		goto IL_0496;
		IL_0496:
		Title = "Sokół G-Force V12: instalator";
		Tresc(tresc0());
		Closing += (object? _, CancelEventArgs e) =>
		{
			if (Instalator.Pracuje)
			{
				e.Cancel = true;
				Komunikat("Poczekaj, instalacja trwa.", blad: true);
			}
		};
		static Przycisk B(string i, string t, Action k)
		{
			Przycisk przycisk = U.P("", i, k, Rodzaj.Wiersz).Dymek(t);
			przycisk.Width = 44.0;
			przycisk.Height = 34.0;
			przycisk.IsTabStop = false;
			WindowChrome.SetIsHitTestVisibleInChrome(przycisk, hitTestVisible: true);
			return przycisk;
		}
	}

	[DllImport("user32")]
	private static extern nint MonitorFromWindow(nint h, uint f);

	[DllImport("user32")]
	private static extern bool GetMonitorInfoW(nint m, ref MONITORINFO i);

	[DllImport("user32")]
	private static extern bool SetWindowPos(nint h, nint po, int x, int y, int w, int s, uint f);

	private void Skaluj()
	{
		if (!(rama.ActualWidth < 10.0))
		{
			double num = (int.TryParse(Ustawienia.Czytaj("skala"), out var result) ? ((double)result / 100.0) : Samoczynna);
			if (Math.Abs(skala.ScaleX - num) > 0.001)
			{
				ScaleTransform scaleTransform = skala;
				double num2 = (skala.ScaleY = num);
				double scaleX = num2;
				scaleTransform.ScaleX = scaleX;
			}
			WindowChrome windowChrome = WindowChrome.GetWindowChrome(this);
			if (windowChrome != null && Math.Abs(windowChrome.CaptionHeight - 34.0 * num) > 0.1)
			{
				windowChrome.CaptionHeight = 34.0 * num;
			}
		}
	}

	public void Powieksz(int z)
	{
		if (z == 0)
		{
			Ustawienia.Zapisz("skala", "");
		}
		else
		{
			Ustawienia.Zapisz("skala", Math.Clamp((int)Math.Round(skala.ScaleX * 10.0) * 10 + z, 80, 250).ToString());
		}
		Skaluj();
		Komunikat((z == 0) ? "Wielkość dobierana do ekranu." : $"Wielkość programu: {skala.ScaleX * 100.0:F0}%");
	}

	public void Noc()
	{
		Motyw.Ustaw(!Motyw.Nocny);
		Ustawienia.Zapisz("noc", Motyw.Nocny ? "1" : "0");
	}

	public void PokazStart(string powod = null)
	{
		Klient.Token = null;
		Sztab?.Koniec();
		Sztab = null;
		ZamknijDialog();
		Tresc(Start = new Start(powod));
	}

	public void PokazSztab(Dane d)
	{
		ZamknijDialog();
		Start = null;
		Tresc(Sztab = new Sztab(d));
	}

	private void Tresc(UIElement e)
	{
		tresc.Children.Clear();
		tresc.Children.Add(e);
		U.Pojaw(e, 260.0);
	}

	public void Komunikat(string t, bool blad = false)
	{
		foreach (Border item in (from b in kom.Children.OfType<Border>()
			where (string)b.Tag == t || blad == (b.Uid == "blad")
			select b).ToList())
		{
			kom.Children.Remove(item);
		}
		Border r = U.Ramka(U.Siatka("auto,*", null, new Ikona(blad ? "alarm" : "ok", 20.0).Kol(blad ? "Czerwony" : "Zielony").M(0.0, 0.0, 10.0), U.T(t, 15.0, "Tekst", gruby: true).Wmax(560.0)), "Tlo1", "Linia", 9.0, blad ? "Czerwony" : "Zielony");
		r.Tag = t;
		r.Uid = (blad ? "blad" : "");
		r.HorizontalAlignment = HorizontalAlignment.Center;
		r.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
		r.Effect = new DropShadowEffect
		{
			BlurRadius = 22.0,
			Opacity = 0.7,
			ShadowDepth = 3.0
		};
		AutomationProperties.SetLiveSetting(r, AutomationLiveSetting.Assertive);
		kom.Children.Add(r);
		U.Pojaw(r);
		while (kom.Children.Count > 2)
		{
			kom.Children.RemoveAt(0);
		}
		DispatcherTimer c = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(blad ? 6.0 : 2.8)
		};
		c.Tick += delegate
		{
			c.Stop();
			kom.Children.Remove(r);
		};
		c.Start();
	}

	public void Dialog(string tytul, string ikona, UIElement e, double szer = 520.0)
	{
		ZamknijDialog();
		przed = Keyboard.FocusedElement;
		Przycisk przycisk = U.P("", "x", ZamknijDialog, Rodzaj.Wiersz).Dymek("Zamknij");
		przycisk.Margin = new Thickness(0.0, 0.0, 4.0, 0.0);
		przycisk.Height = 38.0;
		Grid p = U.Panel(tytul, ikona, e, przycisk, przewijaj: true, 18.0);
		p.MaxWidth = szer;
		p.Margin = new Thickness(20.0);
		p.VerticalAlignment = VerticalAlignment.Center;
		p.Effect = new DropShadowEffect
		{
			BlurRadius = 40.0,
			Opacity = 0.8,
			ShadowDepth = 6.0
		};
		Border border = new Border
		{
			Opacity = 0.72
		};
		border.SetResourceReference(Border.BackgroundProperty, "Tlo0");
		dialogi.Children.Add(border);
		dialogi.Children.Add(p);
		dialogi.Visibility = Visibility.Visible;
		KeyboardNavigation.SetTabNavigation(dialogi, KeyboardNavigationMode.Cycle);
		U.Pojaw(dialogi);
		Dispatcher.BeginInvoke((Action)(() =>
		{
			(Znajdz<Control>(e).FirstOrDefault((Control c) => (c is TextBox || c is PasswordBox) ? true : false) ?? Znajdz<Control>(p).FirstOrDefault((Control c) => c is Przycisk))?.Focus();
		}), DispatcherPriority.Input);
	}

	public void ZamknijDialog()
	{
		if (dialogi.Children.Count != 0)
		{
			dialogi.Children.Clear();
			dialogi.Visibility = Visibility.Collapsed;
			przed?.Focus();
		}
	}

	public void Zapytaj(string tytul, string t, string tak, Func<string, Task> k, bool grozne = false, string pole = null, bool wymagane = false)
	{
		TextBox tx = ((pole == null) ? null : U.Tx("", "", 300, wiele: true));
		Przycisk przycisk = U.Pa(tak, grozne ? "alarm" : "ok", async () =>
		{
			string text = tx?.Text.Trim();
			if (wymagane && string.IsNullOrEmpty(text))
			{
				Komunikat("Uzupełnij: " + pole.ToLower() + ".", blad: true);
			}
			else
			{
				await k(text);
				ZamknijDialog();
			}
		}, (!grozne) ? Rodzaj.Glowny : Rodzaj.Grozny);
		Dialog(tytul, grozne ? "alarm" : "tarcza", U.Pion(U.T(t, 17.0).M(0.0, 0.0, 0.0, 14.0), (tx == null) ? null : U.Pole(pole, tx), U.Zawin(przycisk, U.P("Wróć", null, ZamknijDialog))));
	}

	public static IEnumerable<T> Znajdz<T>(DependencyObject r) where T : DependencyObject
	{
		if (r == null)
		{
			yield break;
		}
		if (r is T val)
		{
			yield return val;
		}
		int n = ((r is Visual) ? VisualTreeHelper.GetChildrenCount(r) : 0);
		for (int i = 0; i < n; i++)
		{
			foreach (T item in Znajdz<T>(VisualTreeHelper.GetChild(r, i)))
			{
				yield return item;
			}
		}
	}
}
