using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace GForce;

public sealed class Symbol : FrameworkElement
{
	private readonly string kolor;

	private readonly string lit;

	private readonly string got;

	private static readonly Geometry Tarcza = Geometry.Parse("M50 4C62 11 77 14 92 14V48C92 72 75 89 50 97C25 89 8 72 8 48V14C23 14 38 11 50 4Z");

	private static readonly Dictionary<string, (Color c, SolidColorBrush b)> kol = new Dictionary<string, (Color, SolidColorBrush)>();

	public Symbol(string kolor, string litery, double w = 40.0, string gotowosc = null)
	{
		this.kolor = kolor;
		lit = litery;
		got = gotowosc;
		Width = (Height = w);
		VerticalAlignment = VerticalAlignment.Center;
		IsHitTestVisible = false;
		Motyw.Sledz(this);
	}

	public Symbol(Jednostka j, double w = 40.0)
		: this(j.kolor, j.Litery, w)
	{
	}

	protected override void OnRender(DrawingContext d)
	{
		Rysuj(d, new Rect(0.0, 0.0, ActualWidth, ActualHeight), kolor, lit, got);
	}

	public static SolidColorBrush Pedzel(string k)
	{
		if (kol.TryGetValue(k ?? "", out (Color, SolidColorBrush) value))
		{
			return value.Item2;
		}
		Color color;
		try
		{
			color = (Color)ColorConverter.ConvertFromString(k);
		}
		catch (Exception ex) when (((ex is FormatException || ex is NullReferenceException) ? 1 : 0) != 0)
		{
			color = Colors.Gray;
		}
		SolidColorBrush solidColorBrush = new SolidColorBrush(color);
		solidColorBrush.Freeze();
		kol[k ?? ""] = (color, solidColorBrush);
		return solidColorBrush;
	}

	public static void Rysuj(DrawingContext d, Rect r, string kolor, string lit, string got)
	{
		double num = Math.Min(r.Width, r.Height) / 100.0;
		SolidColorBrush solidColorBrush = Pedzel(kolor);
		SolidColorBrush foreground = ((0.299 * (double)(int)solidColorBrush.Color.R + 0.587 * (double)(int)solidColorBrush.Color.G + 0.114 * (double)(int)solidColorBrush.Color.B > 130.0) ? Brushes.Black : Brushes.White);
		d.PushTransform(new MatrixTransform(num, 0.0, 0.0, num, r.X + (r.Width - 100.0 * num) / 2.0, r.Y + (r.Height - 100.0 * num) / 2.0));
		d.DrawGeometry(solidColorBrush, new Pen(Brushes.Black, 9.0)
		{
			LineJoin = PenLineJoin.Round
		}, Tarcza);
		d.DrawGeometry(solidColorBrush, new Pen(Brushes.White, 3.5)
		{
			LineJoin = PenLineJoin.Round
		}, Tarcza);
		double emSize = ((lit.Length > 3) ? 27 : ((lit.Length > 2) ? 33 : 42));
		FormattedText formattedText = new FormattedText(lit, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Czcionki.Tekst, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), emSize, foreground, 1.25);
		d.DrawText(formattedText, new Point(50.0 - formattedText.Width / 2.0, 46.0 - formattedText.Height / 2.0));
		if (got != null)
		{
			d.DrawRectangle(Motyw.B(Motyw.Stan(got)), new Pen(Brushes.Black, 3.0), new Rect(28.0, 72.0, 44.0, 10.0));
		}
		d.Pop();
	}
}
