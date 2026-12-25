using System;
using System.Windows;
using System.Windows.Controls;

namespace GForce;

public sealed class Wsp : StackPanel
{
	public readonly TextBox T = U.Tx("", "np. 34U EA 74646 03655 albo 50.5826, 22.0535");

	private readonly TextBlock o = U.T("", 14.0, "Mut");

	public (double lat, double lon)? Wartosc => Geo.Czytaj(T.Text);

	public event Action Zmiana;

	public static Wsp Pole(double? a = null, double? l = null, string opis = "Współrzędne")
	{
		Wsp w = new Wsp();
		w.T.FontFamily = Czcionki.Stala;
		w.T.FontSize = 15.0;
		w.Children.Add(U.T(opis, 14.0, "Mut", gruby: true).M(0.0, 0.0, 0.0, 4.0));
		w.Children.Add(w.T);
		w.Children.Add(w.o.M(0.0, 4.0));
		w.Margin = new Thickness(0.0, 0.0, 0.0, 12.0);
		w.T.TextChanged += delegate
		{
			w.Opis();
			w.Zmiana?.Invoke();
		};
		if (a.HasValue)
		{
			double valueOrDefault = a.GetValueOrDefault();
			w.Ustaw(valueOrDefault, l.Value);
		}
		else
		{
			w.Opis();
		}
		return w;
	}

	public void Ustaw(double a, double l)
	{
		T.Text = Geo.Mgrs(a, l);
	}

	private void Opis()
	{
		(double, double)? wartosc = Wartosc;
		if (wartosc.HasValue)
		{
			(double, double) valueOrDefault = wartosc.GetValueOrDefault();
			o.Text = Geo.Dd(valueOrDefault.Item1, valueOrDefault.Item2) + "   " + Geo.Dms(valueOrDefault.Item1, valueOrDefault.Item2);
			o.Kol("Zielony");
		}
		else
		{
			o.Text = ((T.Text.Trim() == "") ? "MGRS, stopnie dziesiętne albo stopnie, minuty i sekundy" : "Nie rozpoznaję tych współrzędnych");
			o.Kol((T.Text.Trim() == "") ? "Mut" : "Czerwony");
		}
	}
}
