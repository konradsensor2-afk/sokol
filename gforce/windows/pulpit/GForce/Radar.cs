using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace GForce;

/// <summary>Radar na ekranie instalacji: obraca się, w środku ma procent, a każdy gotowy krok zapala punkt na obwodzie.</summary>
public sealed class Radar : FrameworkElement
{
	private readonly int kroki;

	private int krok;

	private double ile;

	private double kat;

	private readonly DispatcherTimer zegar = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(33.0)
	};

	public Radar(int kroki)
	{
		this.kroki = kroki;
		Width = 270.0;
		Height = 270.0;
		Motyw.Sledz(this);
		long start = Environment.TickCount64;
		zegar.Tick += delegate
		{
			kat = (double)(Environment.TickCount64 - start) * 0.12 % 360.0;
			InvalidateVisual();
		};
		Loaded += delegate
		{
			// kto wyłączył animacje w Windows, widzi nieruchomy radar
			if (SystemParameters.ClientAreaAnimation)
			{
				zegar.Start();
			}
		};
		Unloaded += delegate
		{
			zegar.Stop();
		};
	}

	public void Ustaw(int k, double p)
	{
		krok = k;
		ile = p;
		if (p >= 1.0)
		{
			zegar.Stop();
		}
		InvalidateVisual();
	}

	protected override void OnRender(DrawingContext d)
	{
		Point s = new Point(ActualWidth / 2.0, ActualHeight / 2.0);
		double r = Math.Min(s.X, s.Y) - 14.0;
		if (r <= 0.0)
		{
			return;
		}
		Pen linia = new Pen(Motyw.B("Oliwka"), 1.0);
		d.DrawEllipse(Motyw.B("Pole"), new Pen(Motyw.B("Linia"), 2.0), s, r, r);
		d.DrawEllipse(null, linia, s, r * 0.76, r * 0.76);
		d.DrawEllipse(null, linia, s, r * 0.52, r * 0.52);
		d.DrawLine(linia, Na(s, r, 0.0), Na(s, r, 180.0));
		d.DrawLine(linia, Na(s, r, 90.0), Na(s, r, 270.0));
		if (ile < 1.0)
		{
			for (int i = 0; i < 20; i++)
			{
				d.PushOpacity(0.34 * (1.0 - (double)i / 20.0));
				d.DrawGeometry(Motyw.B("Aktywny"), null, Wycinek(s, r - 1.0, kat - (double)(i + 1) * 3.0, kat - (double)i * 3.0 + 0.3));
				d.Pop();
			}
			d.DrawLine(new Pen(Motyw.B("Aktywny"), 2.0), s, Na(s, r, kat));
		}
		// łuk postępu na obwodzie
		if (ile >= 1.0)
		{
			d.DrawEllipse(null, new Pen(Motyw.B("Bursztyn"), 5.0), s, r, r);
		}
		else if (ile > 0.002)
		{
			StreamGeometry g = new StreamGeometry();
			using (StreamGeometryContext c = g.Open())
			{
				c.BeginFigure(Na(s, r, 0.0), isFilled: false, isClosed: false);
				c.ArcTo(Na(s, r, ile * 360.0), new Size(r, r), 0.0, ile > 0.5, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
			}
			d.DrawGeometry(null, new Pen(Motyw.B("Bursztyn"), 5.0), g);
		}
		for (int j = 0; j < kroki; j++)
		{
			bool gotowy = j < krok || ile >= 1.0;
			Point p = Na(s, r * 0.76, ((double)j + 0.5) * 360.0 / (double)kroki);
			d.DrawEllipse(Motyw.B(gotowy ? "Zielony" : ((j == krok) ? "Bursztyn" : "Linia")), null, p, 6.0, 6.0);
		}
		d.DrawEllipse(Motyw.B("Tlo1"), new Pen(Motyw.B("Bursztyn"), 1.5), s, r * 0.42, r * 0.42);
		FormattedText t = new FormattedText($"{ile * 100.0:F0}%", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(System.Windows.Documents.TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 38.0, Motyw.B("Bursztyn"), VisualTreeHelper.GetDpi(this).PixelsPerDip);
		d.DrawText(t, new Point(s.X - t.Width / 2.0, s.Y - t.Height / 2.0));
	}

	/// <summary>Punkt na okręgu, kąt od góry zgodnie z zegarem.</summary>
	private static Point Na(Point s, double r, double st)
	{
		double a = st * Math.PI / 180.0;
		return new Point(s.X + r * Math.Sin(a), s.Y - r * Math.Cos(a));
	}

	private static Geometry Wycinek(Point s, double r, double a, double b)
	{
		StreamGeometry g = new StreamGeometry();
		using (StreamGeometryContext c = g.Open())
		{
			c.BeginFigure(s, isFilled: true, isClosed: true);
			c.LineTo(Na(s, r, a), isStroked: false, isSmoothJoin: false);
			c.ArcTo(Na(s, r, b), new Size(r, r), 0.0, isLargeArc: false, SweepDirection.Clockwise, isStroked: false, isSmoothJoin: false);
		}
		g.Freeze();
		return g;
	}
}
