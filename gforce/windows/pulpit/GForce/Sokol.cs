using System;
using System.IO;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace GForce;

public sealed class Sokol : FrameworkElement
{
	private static readonly Geometry G = Wczytaj();

	public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(typeof(Sokol), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.Inherits));

	private static Geometry Wczytaj()
	{
		using StreamReader streamReader = new StreamReader(Application.GetResourceStream(new Uri("pack://application:,,,/Zasoby/sokol.path")).Stream);
		Geometry geometry = Geometry.Parse(streamReader.ReadToEnd().Trim()).Clone();
		geometry.Transform = new MatrixTransform(0.1, 0.0, 0.0, -0.1, 0.0, 588.0);
		geometry.Freeze();
		return geometry;
	}

	public Sokol(double w)
	{
		Width = w;
		Height = w * 530.0 / 864.0;
		IsHitTestVisible = false;
	}

	protected override void OnRender(DrawingContext d)
	{
		double num = ActualWidth / 864.0;
		d.PushTransform(new ScaleTransform(num, num));
		d.DrawGeometry((Brush)GetValue(ForegroundProperty), null, G);
		d.Pop();
	}
}
