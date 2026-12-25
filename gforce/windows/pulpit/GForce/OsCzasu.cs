using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace GForce;

public sealed class OsCzasu : FrameworkElement
{
	private List<WpisD> w = new List<WpisD>();

	private Operacja op;

	private long teraz;

	private WpisD nad;

	private long Od => op?.start ?? op?.utworzono ?? (teraz - 3600000);

	private long Do => Math.Max(teraz, Od + 1200000);

	public event Action<WpisD> Klik;

	public OsCzasu()
	{
		Height = 74.0;
		ClipToBounds = true;
		Cursor = Cursors.Hand;
		Motyw.Sledz(this);
	}

	public void Ustaw(List<WpisD> l, Operacja o, long t)
	{
		w = (Sztab.Cicho ? l.FindAll((WpisD x) =>
		{
			switch (x.rodzaj)
			{
			case "lobby":
			case "kamera":
			case "rozstawienie":
			case "jednostka":
				return false;
			case "rozkaz":
				return !x.tekst.EndsWith(": przyjęty") && !x.tekst.EndsWith(": w toku");
			case "służba":
				return x.tekst.StartsWith("Zgłoszenie");
			default:
				return true;
			}
		}) : l);
		op = o;
		teraz = t;
		InvalidateVisual();
	}

	private double Xt(long t)
	{
		return 14.0 + (ActualWidth - 28.0) * Math.Clamp((double)(t - Od) / (double)(Do - Od), 0.0, 1.0);
	}

	public static string Kol(string r)
	{
		return r switch
		{
			"rozkaz" => "Bursztyn", 
			"meldunek" => "Swoj", 
			"służba" => "Swoj", 
			"ALARM" => "Czerwony", 
			"alarm" => "Czerwony", 
			"operacja" => "Tekst", 
			"wydarzenie" => "Zolty", 
			"misja" => "Zielony", 
			_ => "Aktywny", 
		};
	}

	protected override void OnRender(DrawingContext d)
	{
		double W = ActualWidth;
		double num = 34.0;
		if (W < 40.0)
		{
			return;
		}
		d.DrawRectangle(Brushes.Transparent, null, new Rect(0.0, 0.0, W, ActualHeight));
		d.DrawRectangle(Motyw.B("Tlo0"), new Pen(Motyw.B("Linia"), 1.0), new Rect(14.0, num - 9.0, W - 28.0, 18.0));
		d.DrawRectangle(Motyw.Gradient("Oliwka", "OliwkaC"), null, new Rect(15.0, num - 8.0, Math.Max(0.0, Xt(teraz) - 15.0), 16.0));
		double min = (double)(Do - Od) / 60000.0;
		int num2 = new int[11]
		{
			1, 2, 5, 10, 15, 30, 60, 120, 240, 720,
			1440
		}.First((int q) => min / (double)q <= W / 74.0 || q == 1440);
		DateTime dateTime = Geo.Czas(Od);
		DateTime dateTime2 = dateTime.Date.AddMinutes(Math.Ceiling((dateTime - dateTime.Date).TotalMinutes / (double)num2) * (double)num2);
		while (true)
		{
			long num3 = new DateTimeOffset(dateTime2).ToUnixTimeMilliseconds();
			if (num3 > Do)
			{
				break;
			}
			double num4 = Xt(num3);
			d.DrawLine(new Pen(Motyw.B("Mut", 0.6), 1.0), new Point(num4, num - 9.0), new Point(num4, num + 13.0));
			FormattedText formattedText = T(dateTime2.ToString("HH:mm"), 11.0, "Mut");
			if (num4 + formattedText.Width / 2.0 < W && num4 - formattedText.Width / 2.0 > 0.0)
			{
				d.DrawText(formattedText, new Point(num4 - formattedText.Width / 2.0, num + 14.0));
			}
			dateTime2 = dateTime2.AddMinutes(num2);
		}
		foreach (WpisD item in w)
		{
			double num5 = Xt(item.czas);
			StreamGeometry streamGeometry = new StreamGeometry();
			using (StreamGeometryContext streamGeometryContext = streamGeometry.Open())
			{
				double num6 = ((item == nad) ? 8.0 : 5.5);
				streamGeometryContext.BeginFigure(new Point(num5, num - num6), isFilled: true, isClosed: true);
				int num7 = 3;
				List<Point> list = new List<Point>(num7);
				CollectionsMarshal.SetCount(list, num7);
				Span<Point> span = CollectionsMarshal.AsSpan(list);
				int num8 = 0;
				span[num8] = new Point(num5 + num6, num);
				num8++;
				span[num8] = new Point(num5, num + num6);
				num8++;
				span[num8] = new Point(num5 - num6, num);
				streamGeometryContext.PolyLineTo(list, isStroked: true, isSmoothJoin: false);
			}
			d.DrawGeometry(Motyw.B(Kol(item.rodzaj)), new Pen(Motyw.B("Tlo0"), 1.0), streamGeometry);
		}
		d.DrawLine(new Pen(Motyw.B("Bursztyn"), 2.0), new Point(Xt(teraz), num - 14.0), new Point(Xt(teraz), num + 13.0));
		WpisD wpisD = nad ?? w.LastOrDefault();
		if (wpisD != null)
		{
			FormattedText formattedText2 = T($"{Geo.Czas(wpisD.czas):HH:mm:ss}  {wpisD.tekst}", 14.0, (nad != null) ? "Tekst" : "Mut", m: false);
			formattedText2.MaxTextWidth = W - 28.0;
			formattedText2.MaxLineCount = 1;
			formattedText2.Trimming = TextTrimming.CharacterEllipsis;
			d.DrawText(formattedText2, new Point(14.0, 1.0));
		}
		else
		{
			d.DrawText(T("Tu pojawią się zdarzenia operacji.", 14.0, "Mut", m: false), new Point(14.0, 1.0));
		}
		static FormattedText T(string t, double r, string k, bool m = true)
		{
			return new FormattedText(t, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(m ? Czcionki.Stala : Czcionki.Tekst, FontStyles.Normal, m ? FontWeights.Normal : FontWeights.SemiBold, FontStretches.Normal), r, Motyw.B(k), 1.25);
		}
	}

	private WpisD Pod(Point p)
	{
		return w.Where((WpisD e) => Math.Abs(Xt(e.czas) - p.X) < 8.0).MinBy((WpisD e) => Math.Abs(Xt(e.czas) - p.X));
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		WpisD wpisD = Pod(e.GetPosition(this));
		if (wpisD != nad)
		{
			nad = wpisD;
			InvalidateVisual();
		}
	}

	protected override void OnMouseLeave(MouseEventArgs e)
	{
		nad = null;
		InvalidateVisual();
	}

	protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
	{
		WpisD wpisD = Pod(e.GetPosition(this));
		if (wpisD != null)
		{
			Klik?.Invoke(wpisD);
		}
	}
}
