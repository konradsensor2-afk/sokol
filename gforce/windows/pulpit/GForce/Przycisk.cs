using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GForce;

public sealed class Przycisk : Button
{
	public Rodzaj Rodzaj;

	private bool aktywny;

	private bool czeka;

	private readonly RotateTransform obrot = new RotateTransform();

	public string Pasek;

	public bool Aktywny
	{
		get
		{
			return aktywny;
		}
		set
		{
			if (aktywny != value)
			{
				aktywny = value;
				Kolor();
			}
		}
	}

	public bool Czeka
	{
		get
		{
			return czeka;
		}
		set
		{
			czeka = value;
			IsHitTestVisible = !value;
			if (value)
			{
				obrot.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0.0, 360.0, TimeSpan.FromSeconds(1L))
				{
					RepeatBehavior = RepeatBehavior.Forever
				});
			}
			else
			{
				obrot.BeginAnimation(RotateTransform.AngleProperty, null);
			}
			InvalidateVisual();
			if (Content is UIElement uIElement)
			{
				uIElement.Opacity = (value ? 0.35 : 1.0);
			}
		}
	}

	public Przycisk(Rodzaj r = Rodzaj.Zwykly)
	{
		Rodzaj = r;
		Cursor = Cursors.Hand;
		FocusVisualStyle = null;
		FontFamily = Czcionki.Tekst;
		FontWeight = FontWeights.SemiBold;
		FontSize = 16.0;
		Padding = new Thickness(14.0, 8.0, 14.0, 9.0);
		MinHeight = ((r == Rodzaj.Wiersz) ? 30 : 38);
		HorizontalContentAlignment = HorizontalAlignment.Center;
		VerticalContentAlignment = VerticalAlignment.Center;
		ControlTemplate controlTemplate = new ControlTemplate(typeof(Przycisk));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(ContentPresenter));
		frameworkElementFactory.SetBinding(FrameworkElement.MarginProperty, new Binding("Padding")
		{
			RelativeSource = RelativeSource.TemplatedParent
		});
		frameworkElementFactory.SetBinding(FrameworkElement.HorizontalAlignmentProperty, new Binding("HorizontalContentAlignment")
		{
			RelativeSource = RelativeSource.TemplatedParent
		});
		frameworkElementFactory.SetBinding(FrameworkElement.VerticalAlignmentProperty, new Binding("VerticalContentAlignment")
		{
			RelativeSource = RelativeSource.TemplatedParent
		});
		controlTemplate.VisualTree = frameworkElementFactory;
		Template = controlTemplate;
		Kolor();
		IsEnabledChanged += delegate
		{
			Kolor();
		};
		Motyw.Sledz(this);
	}

	private void Kolor()
	{
		bool flag = aktywny;
		if (flag)
		{
			flag = (uint)(Rodzaj - 5) > 1u;
		}
		DependencyProperty foregroundProperty = Control.ForegroundProperty;
		string name;
		if (flag || Rodzaj == Rodzaj.Glowny)
		{
			name = (IsEnabled ? "NaAktywnym" : "Tekst");
		}
		else
		{
			name = (((Rodzaj == Rodzaj.Zakladka && !aktywny) || !IsEnabled) ? "Mut" : "Tekst");
		}
		SetResourceReference(foregroundProperty, name);
		Opacity = (IsEnabled ? 1.0 : 0.6);
		InvalidateVisual();
	}

	protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
	{
		base.OnPropertyChanged(e);
		if (e.Property == ButtonBase.IsPressedProperty)
		{
			if (VisualChildrenCount > 0 && GetVisualChild(0) is UIElement uIElement)
			{
				uIElement.RenderTransform = (IsPressed ? new TranslateTransform(0.0, 1.0) : Transform.Identity);
			}
			InvalidateVisual();
		}
		else if (e.Property == UIElement.IsMouseOverProperty || e.Property == UIElement.IsKeyboardFocusedProperty)
		{
			InvalidateVisual();
		}
	}

	public static StreamGeometry Sciety(Rect r, double k)
	{
		StreamGeometry streamGeometry = new StreamGeometry();
		using (StreamGeometryContext streamGeometryContext = streamGeometry.Open())
		{
			streamGeometryContext.BeginFigure(new Point(r.Left + k, r.Top), isFilled: true, isClosed: true);
			int num = 5;
			List<Point> list = new List<Point>(num);
			CollectionsMarshal.SetCount(list, num);
			Span<Point> span = CollectionsMarshal.AsSpan(list);
			int num2 = 0;
			span[num2] = new Point(r.Right, r.Top);
			num2++;
			span[num2] = new Point(r.Right, r.Bottom - k);
			num2++;
			span[num2] = new Point(r.Right - k, r.Bottom);
			num2++;
			span[num2] = new Point(r.Left, r.Bottom);
			num2++;
			span[num2] = new Point(r.Left, r.Top + k);
			streamGeometryContext.PolyLineTo(list, isStroked: true, isSmoothJoin: false);
		}
		streamGeometry.Freeze();
		return streamGeometry;
	}

	protected override void OnRender(DrawingContext d)
	{
		double actualWidth = ActualWidth;
		double actualHeight = ActualHeight;
		if (actualWidth < 4.0 || actualHeight < 4.0)
		{
			return;
		}
		bool flag = IsMouseOver && IsEnabled;
		bool isPressed = IsPressed;
		Rodzaj rodzaj = Rodzaj;
		double num = (((uint)(rodzaj - 4) <= 2u) ? 0.0 : Math.Min(8.0, actualHeight / 5.0));
		double num2 = (isPressed ? 1 : 0);
		Rect r = new Rect(0.5, 0.5 + num2, actualWidth - 1.0, actualHeight - 2.0);
		rodzaj = Rodzaj;
		bool flag2 = (((uint)rodzaj <= 1u || rodzaj == Rodzaj.Grozny) ? true : false);
		if (!flag2)
		{
			bool flag3 = aktywny;
			if (flag3)
			{
				flag3 = (uint)(Rodzaj - 5) > 1u;
			}
			flag2 = flag3;
		}
		bool flag4 = flag2;
		d.DrawRectangle(Brushes.Transparent, null, new Rect(0.0, 0.0, actualWidth, actualHeight));
		if (flag4)
		{
			StreamGeometry geometry = Sciety(r, num);
			if (!isPressed)
			{
				d.DrawGeometry(Motyw.B("Tlo0", 0.75), null, Sciety(new Rect(0.5, 2.0, actualWidth - 1.0, actualHeight - 2.0), num));
			}
			Brush brush;
			if (Rodzaj == Rodzaj.Glowny || aktywny)
			{
				brush = (isPressed ? Motyw.B("Aktywny") : Motyw.Gradient(flag ? "Bursztyn" : "Aktywny", "OliwkaJ"));
			}
			else if (Rodzaj == Rodzaj.Grozny)
			{
				brush = (flag ? Motyw.B("Czerwony", 0.55) : Motyw.B("Czerwony", 0.3));
			}
			else if (isPressed)
			{
				brush = Motyw.B("OliwkaC");
			}
			else
			{
				brush = (flag ? Motyw.Gradient("OliwkaJ", "Oliwka") : Motyw.Gradient("Oliwka", "OliwkaC"));
			}
			d.DrawGeometry(Motyw.B("Tlo1"), null, geometry);
			Brush brush2 = brush;
			string k;
			if (Rodzaj == Rodzaj.Grozny)
			{
				k = "Czerwony";
			}
			else
			{
				k = (flag ? "Aktywny" : "Linia");
			}
			d.DrawGeometry(brush2, new Pen(Motyw.B(k), 1.0), geometry);
			if (!isPressed)
			{
				d.DrawLine(new Pen(Motyw.B("Blask", (Rodzaj == Rodzaj.Glowny || aktywny) ? 0.55 : 0.26), 1.0), new Point(r.Left + num + 1.0, r.Top + 1.0), new Point(r.Right - 1.0, r.Top + 1.0));
			}
		}
		else if (Rodzaj == Rodzaj.Zakladka)
		{
			if (flag)
			{
				d.DrawRectangle(Motyw.B("Oliwka", 0.35), null, new Rect(0.0, 0.0, actualWidth, actualHeight));
			}
			if (aktywny)
			{
				d.DrawRectangle(Motyw.B("Oliwka", 0.45), null, new Rect(0.0, 0.0, actualWidth, actualHeight));
				d.DrawRectangle(Motyw.B("Aktywny"), null, new Rect(0.0, actualHeight - 3.0, actualWidth, 3.0));
			}
		}
		else if (aktywny | flag | isPressed)
		{
			double krycie;
			if (aktywny)
			{
				krycie = 0.6;
			}
			else
			{
				krycie = (isPressed ? 0.5 : 0.32);
			}
			d.DrawRectangle(Motyw.B("Oliwka", krycie), null, new Rect(0.0, 0.0, actualWidth, actualHeight));
		}
		flag2 = aktywny;
		if (flag2)
		{
			rodzaj = Rodzaj;
			flag2 = (uint)(rodzaj - 4) <= 1u;
		}
		if (flag2 && aktywny)
		{
			d.DrawRectangle(Motyw.B("Bursztyn"), null, new Rect(0.0, 0.0, 4.0, actualHeight));
		}
		if (Pasek != null && !aktywny)
		{
			d.DrawRectangle(Motyw.B(Pasek), null, new Rect(0.0, 0.0, 4.0, actualHeight));
		}
		if (IsKeyboardFocused && InputManager.Current.MostRecentInputDevice is KeyboardDevice)
		{
			d.DrawGeometry(null, new Pen(Motyw.B("Bursztyn"), 2.0)
			{
				DashStyle = new DashStyle(new double[2] { 3.0, 2.0 }, 0.0)
			}, Sciety(new Rect(3.0, 3.0, Math.Max(1.0, actualWidth - 6.0), Math.Max(1.0, actualHeight - 7.0)), Math.Max(0.0, num - 2.0)));
		}
		if (czeka)
		{
			d.PushTransform(new TranslateTransform(actualWidth / 2.0, actualHeight / 2.0));
			d.PushTransform(obrot);
			StreamGeometry streamGeometry = new StreamGeometry();
			using (StreamGeometryContext streamGeometryContext = streamGeometry.Open())
			{
				streamGeometryContext.BeginFigure(new Point(0.0, -9.0), isFilled: false, isClosed: false);
				streamGeometryContext.ArcTo(new Point(-9.0, 0.0), new Size(9.0, 9.0), 0.0, isLargeArc: true, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: true);
			}
			d.DrawGeometry(null, new Pen(Motyw.B("Bursztyn"), 3.0), streamGeometry);
			d.Pop();
			d.Pop();
		}
	}
}
