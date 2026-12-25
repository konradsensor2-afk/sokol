using System;
using System.Windows;
using System.Windows.Media;

namespace GForce;

public sealed class PlytaTlo : FrameworkElement
{
	public bool Nag = true;

	public PlytaTlo()
	{
		IsHitTestVisible = false;
		Motyw.Sledz(this);
	}

	protected override void OnRender(DrawingContext d)
	{
		double actualWidth = ActualWidth;
		double actualHeight = ActualHeight;
		if (!(actualWidth < 20.0) && !(actualHeight < 20.0))
		{
			StreamGeometry streamGeometry = Przycisk.Sciety(new Rect(0.5, 0.5, actualWidth - 1.0, actualHeight - 1.0), 10.0);
			d.DrawGeometry(Motyw.B("Panel", 0.97), null, streamGeometry);
			d.PushClip(streamGeometry);
			if (Nag)
			{
				d.DrawRectangle(Motyw.Gradient("OliwkaC", "Panel"), null, new Rect(0.0, 0.0, actualWidth, 42.0));
				d.DrawRectangle(Motyw.B("Linia"), null, new Rect(0.0, 41.0, actualWidth, 1.0));
				d.DrawRectangle(Motyw.B("Aktywny"), null, new Rect(0.0, 41.0, Math.Min(64.0, actualWidth / 4.0), 2.0));
			}
			d.Pop();
			d.DrawGeometry(null, new Pen(Motyw.B("Linia"), 1.0), streamGeometry);
			d.DrawLine(new Pen(Motyw.B("Blask", 0.16), 1.0), new Point(11.0, 1.5), new Point(actualWidth - 1.0, 1.5));
			Pen pen = new Pen(Motyw.B("Aktywny", 0.8), 2.0);
			d.DrawLine(pen, new Point(actualWidth - 14.0, 1.0), new Point(actualWidth - 1.0, 1.0));
			d.DrawLine(pen, new Point(actualWidth - 1.0, 1.0), new Point(actualWidth - 1.0, 14.0));
			d.DrawLine(pen, new Point(1.0, actualHeight - 14.0), new Point(1.0, actualHeight - 1.0));
			d.DrawLine(pen, new Point(1.0, actualHeight - 1.0), new Point(14.0, actualHeight - 1.0));
		}
	}
}
