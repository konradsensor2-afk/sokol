using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GForce;

public sealed class Portret : FrameworkElement
{
	public string Inicjaly = "?";

	private ImageSource foto;

	public string Ramka = "Aktywny";

	public ImageSource Foto
	{
		get
		{
			return foto;
		}
		set
		{
			foto = value;
			InvalidateVisual();
		}
	}

	public Portret(double r)
	{
		Width = (Height = r);
		Motyw.Sledz(this);
		VerticalAlignment = VerticalAlignment.Top;
		SnapsToDevicePixels = true;
	}

	protected override void OnRender(DrawingContext d)
	{
		double actualWidth = ActualWidth;
		StreamGeometry streamGeometry = Przycisk.Sciety(new Rect(1.0, 1.0, actualWidth - 2.0, actualWidth - 2.0), actualWidth / 7.0);
		d.DrawGeometry(Motyw.Gradient("Oliwka", "OliwkaC"), null, streamGeometry);
		if (foto != null)
		{
			d.PushClip(streamGeometry);
			d.DrawImage((Motyw.Nocny && foto is BitmapSource s) ? Motyw.Zielen(s) : foto, new Rect(0.0, 0.0, actualWidth, actualWidth));
			d.Pop();
		}
		else
		{
			FormattedText formattedText = new FormattedText(Inicjaly, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Czcionki.Szablon, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), actualWidth * 0.36, Motyw.B("Tekst"), 1.25);
			d.DrawText(formattedText, new Point((actualWidth - formattedText.Width) / 2.0, (actualWidth - formattedText.Height) / 2.0));
		}
		d.DrawGeometry(null, new Pen(Motyw.B(Ramka), Math.Max(1.5, actualWidth / 40.0)), streamGeometry);
	}
}
