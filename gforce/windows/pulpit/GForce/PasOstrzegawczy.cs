using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;

namespace GForce;

public sealed class PasOstrzegawczy : FrameworkElement
{
	public PasOstrzegawczy(double h = 6.0)
	{
		Height = h;
		ClipToBounds = true;
		Motyw.Sledz(this);
	}

	protected override void OnRender(DrawingContext d)
	{
		double actualWidth = ActualWidth;
		double actualHeight = ActualHeight;
		double num = actualHeight * 1.7;
		d.DrawRectangle(Motyw.B("Tlo0"), null, new Rect(0.0, 0.0, actualWidth, actualHeight));
		for (double num2 = 0.0 - actualHeight; num2 < actualWidth; num2 += 2.0 * num)
		{
			StreamGeometry streamGeometry = new StreamGeometry();
			using (StreamGeometryContext streamGeometryContext = streamGeometry.Open())
			{
				streamGeometryContext.BeginFigure(new Point(num2, actualHeight), isFilled: true, isClosed: true);
				int num3 = 3;
				List<Point> list = new List<Point>(num3);
				CollectionsMarshal.SetCount(list, num3);
				Span<Point> span = CollectionsMarshal.AsSpan(list);
				int num4 = 0;
				span[num4] = new Point(num2 + actualHeight, 0.0);
				num4++;
				span[num4] = new Point(num2 + actualHeight + num, 0.0);
				num4++;
				span[num4] = new Point(num2 + num, actualHeight);
				streamGeometryContext.PolyLineTo(list, isStroked: false, isSmoothJoin: false);
			}
			d.DrawGeometry(Motyw.B("Bursztyn"), null, streamGeometry);
		}
	}
}
