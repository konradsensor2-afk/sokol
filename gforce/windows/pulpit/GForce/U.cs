using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace GForce;

public static class U
{
	public static readonly (string, string)[] Role = new (string, string)[3]
	{
		("uczestnik", "Ekipa"),
		("dowodca", "Sztabowiec"),
		("administrator", "Administrator")
	};

	public static readonly (string, string)[] Punkty = new (string, string)[14]
	{
		("sd", "Stanowisko dowodzenia"),
		("zbiorka", "Punkt zbiórki"),
		("medyczny", "Punkt medyczny"),
		("ladowisko", "Lądowisko"),
		("zaopatrzenie", "Punkt zaopatrzenia"),
		("obserwacja", "Punkt obserwacyjny"),
		("kontrolny", "Punkt kontrolny"),
		("ostatni", "Ostatnio widziano"),
		("zagrozenie", "Zagrożenie"),
		("slad", "Ślad"),
		("k9", "Pies tropiący"),
		("przeszkoda", "Przeszkoda"),
		("punkt", "Punkt"),
		("sluzba", "Pozycja służby")
	};

	public static readonly (string, string)[] Gotowosc = new (string, string)[4]
	{
		("zielony", "Zielony: pełna"),
		("zolty", "Żółty: ograniczona"),
		("czerwony", "Czerwony: krytyczna"),
		("czarny", "Czarny: brak")
	};

	public static T Kol<T>(this T e, string k) where T : DependencyObject
	{
		if (e is TextBlock textBlock)
		{
			textBlock.SetResourceReference(TextBlock.ForegroundProperty, k);
		}
		else if (e is Control control)
		{
			control.SetResourceReference(Control.ForegroundProperty, k);
		}
		else
		{
			((FrameworkElement)(object)e).SetResourceReference(TextElement.ForegroundProperty, k);
		}
		return e;
	}

	public static T M<T>(this T e, double l = 0.0, double t = 0.0, double r = 0.0, double b = 0.0) where T : FrameworkElement
	{
		e.Margin = new Thickness(l, t, r, b);
		return e;
	}

	public static T W<T>(this T e, double w) where T : FrameworkElement
	{
		e.Width = w;
		return e;
	}

	public static T Wmin<T>(this T e, double w) where T : FrameworkElement
	{
		e.MinWidth = w;
		return e;
	}

	public static T Wmax<T>(this T e, double w) where T : FrameworkElement
	{
		e.MaxWidth = w;
		return e;
	}

	public static T H<T>(this T e, double h) where T : FrameworkElement
	{
		e.Height = h;
		return e;
	}

	public static T Poz<T>(this T e, HorizontalAlignment h, VerticalAlignment v = VerticalAlignment.Stretch) where T : FrameworkElement
	{
		e.HorizontalAlignment = h;
		e.VerticalAlignment = v;
		return e;
	}

	public static T Srodek<T>(this T e) where T : FrameworkElement
	{
		e.VerticalAlignment = VerticalAlignment.Center;
		return e;
	}

	public static T Dymek<T>(this T e, string t) where T : FrameworkElement
	{
		e.ToolTip = t;
		AutomationProperties.SetName(e, t);
		return e;
	}

	public static T Wid<T>(this T e, bool w) where T : UIElement
	{
		e.Visibility = ((!w) ? Visibility.Collapsed : Visibility.Visible);
		return e;
	}

	public static T W<T>(this T e, Grid g, int r, int c = 0, int rs = 1, int cs = 1) where T : UIElement
	{
		Grid.SetRow(e, r);
		Grid.SetColumn(e, c);
		Grid.SetRowSpan(e, rs);
		Grid.SetColumnSpan(e, cs);
		g.Children.Add(e);
		return e;
	}

	public static TextBlock T(string t, double r = 16.0, string kol = "Tekst", bool gruby = false, bool zawin = true)
	{
		return new TextBlock
		{
			Text = (t ?? ""),
			FontSize = r,
			FontFamily = Czcionki.Tekst,
			FontWeight = (gruby ? FontWeights.Bold : FontWeights.Medium),
			TextWrapping = ((!zawin) ? TextWrapping.NoWrap : TextWrapping.Wrap),
			TextTrimming = ((!zawin) ? TextTrimming.CharacterEllipsis : TextTrimming.None),
			VerticalAlignment = VerticalAlignment.Center
		}.Kol(kol);
	}

	public static TextBlock N(string t, double r = 18.0, string kol = "Tekst")
	{
		TextBlock textBlock = T(t, r, kol, gruby: false, zawin: false);
		textBlock.FontFamily = Czcionki.Szablon;
		textBlock.FontWeight = FontWeights.Normal;
		return textBlock;
	}

	public static TextBlock Zaw(this TextBlock t)
	{
		t.TextWrapping = TextWrapping.Wrap;
		t.TextTrimming = TextTrimming.None;
		return t;
	}

	public static TextBlock Mono(string t, double r = 15.0, string kol = "Tekst")
	{
		TextBlock textBlock = T(t, r, kol, gruby: false, zawin: false);
		textBlock.FontFamily = Czcionki.Stala;
		textBlock.FontWeight = FontWeights.Normal;
		return textBlock;
	}

	public static StackPanel Pion(params UIElement[] e)
	{
		StackPanel stackPanel = new StackPanel();
		foreach (UIElement uIElement in e)
		{
			if (uIElement != null)
			{
				stackPanel.Children.Add(uIElement);
			}
		}
		return stackPanel;
	}

	public static StackPanel Poziom(params UIElement[] e)
	{
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		foreach (UIElement uIElement in e)
		{
			if (uIElement != null)
			{
				stackPanel.Children.Add(uIElement);
			}
		}
		return stackPanel;
	}

	public static WrapPanel Zawin(params UIElement[] e)
	{
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 0.0, -8.0, -8.0)
		};
		for (int i = 0; i < e.Length; i++)
		{
			if (e[i] is FrameworkElement frameworkElement)
			{
				frameworkElement.Margin = new Thickness(0.0, 0.0, 8.0, 8.0);
				wrapPanel.Children.Add(frameworkElement);
			}
		}
		return wrapPanel;
	}

	public static Grid Siatka(string kolumny, string wiersze = null, params UIElement[] e)
	{
		Grid grid = new Grid();
		string[] array = (kolumny ?? "*").Split(',');
		foreach (string text in array)
		{
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = L(text)
			});
		}
		array = (wiersze ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
		foreach (string text2 in array)
		{
			grid.RowDefinitions.Add(new RowDefinition
			{
				Height = L(text2)
			});
		}
		for (int j = 0; j < e.Length; j++)
		{
			if (e[j] != null)
			{
				if (grid.RowDefinitions.Count > 1 && grid.ColumnDefinitions.Count == 1)
				{
					Grid.SetRow(e[j], j);
				}
				else
				{
					Grid.SetColumn(e[j], j % grid.ColumnDefinitions.Count);
					Grid.SetRow(e[j], j / grid.ColumnDefinitions.Count);
				}
				grid.Children.Add(e[j]);
			}
		}
		return grid;
		static GridLength L(string text3)
		{
			if (!(text3 == "auto"))
			{
				if (!text3.EndsWith('*'))
				{
					return new GridLength(double.Parse(text3, CultureInfo.InvariantCulture));
				}
				double value = ((text3 == "*") ? 1.0 : double.Parse(text3.Substring(0, text3.Length - 1), CultureInfo.InvariantCulture));
				return new GridLength(value, GridUnitType.Star);
			}
			return GridLength.Auto;
		}
	}

	public static ScrollViewer Przewin(UIElement e)
	{
		return new ScrollViewer
		{
			Content = e,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Focusable = false,
			PanningMode = PanningMode.VerticalOnly
		};
	}

	public static Border Ramka(UIElement e, string tlo = "Panel2", string linia = "Linia", double p = 12.0, string pasek = null)
	{
		Border border = new Border();
		border.Child = e;
		border.Padding = new Thickness(p);
		border.BorderThickness = new Thickness((pasek == null) ? 1 : 4, 1.0, 1.0, 1.0);
		border.SetResourceReference(Border.BackgroundProperty, tlo);
		border.SetResourceReference(Border.BorderBrushProperty, pasek ?? linia);
		return border;
	}

	public static Border Kreska(double m = 10.0)
	{
		Border border = new Border();
		border.Height = 1.0;
		border.Margin = new Thickness(0.0, m, 0.0, m);
		border.SetResourceReference(Border.BackgroundProperty, "Linia");
		return border;
	}

	public static Przycisk P(string t, string ikona = null, Action k = null, Rodzaj r = Rodzaj.Zwykly)
	{
		Przycisk przycisk = new Przycisk(r);
		if (ikona == null)
		{
			przycisk.Content = new TextBlock
			{
				Text = t,
				FontFamily = Czcionki.Tekst,
				VerticalAlignment = VerticalAlignment.Center,
				TextTrimming = TextTrimming.CharacterEllipsis
			};
		}
		else if (string.IsNullOrEmpty(t))
		{
			przycisk.Content = new Ikona(ikona);
			przycisk.Padding = new Thickness(8.0);
			przycisk.MinWidth = 40.0;
		}
		else
		{
			przycisk.Content = Poziom(new Ikona(ikona, 20.0).M(0.0, 0.0, 8.0), new TextBlock
			{
				Text = t,
				FontFamily = Czcionki.Tekst,
				VerticalAlignment = VerticalAlignment.Center
			});
		}
		if (!string.IsNullOrEmpty(t))
		{
			AutomationProperties.SetName(przycisk, t);
		}
		if (k != null)
		{
			przycisk.Click += delegate
			{
				k();
			};
		}
		return przycisk;
	}

	public static Przycisk Pa(string t, string ikona, Func<Task> k, Rodzaj r = Rodzaj.Zwykly)
	{
		Przycisk p = P(t, ikona, null, r);
		p.Click += async delegate
		{
			if (p.Czeka)
			{
				return;
			}
			p.Czeka = true;
			try
			{
				await k();
			}
			catch (BladApi bladApi)
			{
				Okno.Ja.Komunikat(bladApi.Message, blad: true);
			}
			finally
			{
				p.Czeka = false;
			}
		};
		return p;
	}

	public static StackPanel Pole(string l, UIElement e, string pomoc = null)
	{
		return Pion(T(l, 14.0, "Mut", gruby: true).M(0.0, 0.0, 0.0, 4.0), e, (pomoc == null) ? null : T(pomoc, 13.0, "Mut").M(0.0, 4.0)).M(0.0, 0.0, 0.0, 12.0);
	}

	public static TextBox Tx(string v = "", string ph = "", int max = 60, bool wiele = false)
	{
		TextBox textBox = new TextBox
		{
			Text = (v ?? ""),
			Tag = ph,
			MaxLength = max,
			FontFamily = Czcionki.Tekst
		};
		if (wiele)
		{
			textBox.AcceptsReturn = true;
			textBox.TextWrapping = TextWrapping.Wrap;
			textBox.MinHeight = 74.0;
			textBox.MaxHeight = 220.0;
			textBox.VerticalContentAlignment = VerticalAlignment.Top;
			textBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		}
		return textBox;
	}

	public static ComboBox Lista(IEnumerable<(string k, string t)> z, string wyb = null)
	{
		ComboBox comboBox = new ComboBox
		{
			FontFamily = Czcionki.Tekst
		};
		foreach (var item3 in z)
		{
			string item = item3.k;
			string item2 = item3.t;
			ComboBoxItem comboBoxItem = new ComboBoxItem
			{
				Tag = item,
				Content = item2,
				FontFamily = Czcionki.Tekst
			};
			comboBox.Items.Add(comboBoxItem);
			if (item == wyb)
			{
				comboBox.SelectedItem = comboBoxItem;
			}
		}
		if (comboBox.SelectedItem == null && wyb == null && comboBox.Items.Count > 0)
		{
			comboBox.SelectedIndex = 0;
		}
		return comboBox;
	}

	public static string Wyb(this ComboBox c)
	{
		return (c.SelectedItem as ComboBoxItem)?.Tag as string;
	}

	public static void Ustaw(this ComboBox c, string k)
	{
		foreach (ComboBoxItem item in (IEnumerable)c.Items)
		{
			if ((string)item.Tag == k)
			{
				c.SelectedItem = item;
				break;
			}
		}
	}

	public static CheckBox Ptak(string t, bool v = false)
	{
		return new CheckBox
		{
			Content = T(t),
			IsChecked = v
		};
	}

	public static Border Plakietka(string t, string kol = "Mut", bool pelna = false)
	{
		Border border = new Border
		{
			Child = T(t, 13.0, pelna ? "NaAktywnym" : kol, gruby: true, zawin: false),
			Padding = new Thickness(7.0, 1.0, 7.0, 2.0),
			BorderThickness = new Thickness(1.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		border.SetResourceReference(Border.BorderBrushProperty, kol);
		if (pelna)
		{
			border.SetResourceReference(Border.BackgroundProperty, kol);
		}
		return border;
	}

	public static UIElement Wiersz(string l, string v, string kol = "Tekst")
	{
		return Siatka("auto,*", null, T(l, 15.0, "Mut", gruby: false, zawin: false).M(0.0, 0.0, 12.0), new TextBlock
		{
			Text = v,
			FontFamily = Czcionki.Tekst,
			FontSize = 16.0,
			FontWeight = FontWeights.SemiBold,
			TextAlignment = TextAlignment.Right,
			TextWrapping = TextWrapping.Wrap
		}.Kol(kol)).M(0.0, 4.0, 0.0, 4.0);
	}

	public static Ellipse Lampka(string kol, double r = 11.0)
	{
		Ellipse ellipse = new Ellipse();
		ellipse.Width = r;
		ellipse.Height = r;
		ellipse.VerticalAlignment = VerticalAlignment.Center;
		ellipse.StrokeThickness = 1.0;
		ellipse.SetResourceReference(Shape.FillProperty, kol);
		ellipse.SetResourceReference(Shape.StrokeProperty, "Blask");
		return ellipse;
	}

	public static Grid Panel(string tytul, string ikona, UIElement tresc, UIElement narzedzia = null, bool przewijaj = true, double p = 12.0)
	{
		Grid grid = Siatka("auto,*,auto", null, (ikona == null) ? null : new Ikona(ikona, 20.0).Kol("Aktywny").M(12.0, 0.0, -2.0), N(tytul.ToUpper(), 16.0).M(12.0, 0.0, 8.0), narzedzia);
		grid.Height = 42.0;
		Grid grid2 = new Grid
		{
			RowDefinitions = 
			{
				new RowDefinition
				{
					Height = GridLength.Auto
				},
				new RowDefinition()
			}
		};
		PlytaTlo element = new PlytaTlo();
		Grid.SetRowSpan(element, 2);
		grid2.Children.Add(element);
		grid2.Children.Add(grid);
		if (tresc is FrameworkElement frameworkElement && p > 0.0)
		{
			frameworkElement.Margin = new Thickness(p, p, p, p);
		}
		UIElement uIElement = (przewijaj ? Przewin(tresc) : tresc);
		FrameworkElement frameworkElement2 = uIElement as FrameworkElement;
		if ((frameworkElement2 != null) & przewijaj)
		{
			frameworkElement2.Margin = new Thickness(1.0, 1.0, 1.0, 7.0);
		}
		Grid.SetRow(uIElement, 1);
		grid2.Children.Add(uIElement);
		return grid2;
	}

	public static void Pojaw(UIElement e, double ms = 180.0)
	{
		e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(ms)));
	}

	public static string Rola(string r)
	{
		if (!(r == "administrator"))
		{
			if (r == "dowodca")
			{
				return "Sztabowiec";
			}
			return "Ekipa";
		}
		return "Administrator";
	}

	public static string Kod(string rodzaj, long numer)
	{
		return $"{((rodzaj == "komunikat") ? "KOMUNIKAT" : rodzaj)} {numer:000}";
	}

	public static string Rodz(string k)
	{
		return k switch
		{
			"OPORD" => "Rozkaz operacyjny", 
			"FRAGO" => "Rozkaz", 
			"WARNO" => "Zapowiedź", 
			"SITREP" => "Sytuacja", 
			"SALUTE" => "Obserwacja", 
			"MEDEVAC" => "Ewakuacja medyczna", 
			"LOGSTAT" => "Zaopatrzenie", 
			"RAPORT" => "Raport", 
			"NFC" => "Znacznik NFC", 
			"komunikat" => "Komunikat", 
			_ => k, 
		};
	}

	public static string Naz((string k, string t)[] z, string k)
	{
		return z.FirstOrDefault(((string k, string t) x) => x.k == k).t ?? k;
	}
}
