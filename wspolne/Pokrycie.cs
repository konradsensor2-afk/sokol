using System;
using System.Collections.Generic;
using System.Linq;

namespace Sokol.Straz;

/// <summary>Jaka część sektora leży najwyżej 15 m od czyjegoś śladu (w dużych sektorach siatka jest rzadsza). To szacunek, nie dowód, że teren jest pusty.</summary>
public static class Pokrycie
{
	private const double R = 6371000, Rad = Math.PI / 180;

	private static bool Wewnatrz(List<(double x, double y)> w, double x, double y)
	{
		bool c = false;
		for (int i = 0, j = w.Count - 1; i < w.Count; j = i++)
			if (w[i].y > y != w[j].y > y && x < (w[j].x - w[i].x) * (y - w[i].y) / (w[j].y - w[i].y) + w[i].x) c = !c;
		return c;
	}

	public static (double ha, int procent) Licz(List<(double la, double lo)> ring, IEnumerable<IEnumerable<(long t, double la, double lo)>> slady)
	{
		if (ring.Count < 3) return (0, 0);
		double la0 = ring.Average(p => p.la), lo0 = ring.Average(p => p.lo), kx = R * Rad * Math.Cos(la0 * Rad), ky = R * Rad;
		(double x, double y) Xy(double la, double lo) => ((lo - lo0) * kx, (la - la0) * ky);
		var w = ring.Select(p => Xy(p.la, p.lo)).ToList();
		double pole = 0;
		for (int i = 0; i < w.Count; i++) { var a = w[i]; var b = w[(i + 1) % w.Count]; pole += a.x * b.y - b.x * a.y; }
		pole = Math.Abs(pole) / 2;
		double x0 = w.Min(p => p.x), x1 = w.Max(p => p.x), y0 = w.Min(p => p.y), y1 = w.Max(p => p.y);
		double k = Math.Max(10, Math.Sqrt((x1 - x0) * (y1 - y0) / 40000));
		int nx = (int)((x1 - x0) / k) + 1, ny = (int)((y1 - y0) / k) + 1;
		var byl = new bool[nx, ny];
		double zasieg = Math.Max(15, k * 0.75);
		void Zaznacz(double x, double y)
		{
			if (x < x0 - zasieg || x > x1 + zasieg || y < y0 - zasieg || y > y1 + zasieg) return;
			int r = (int)Math.Ceiling(zasieg / k), cx = (int)((x - x0) / k), cy = (int)((y - y0) / k);
			for (int i = Math.Max(0, cx - r); i <= Math.Min(nx - 1, cx + r); i++)
				for (int j = Math.Max(0, cy - r); j <= Math.Min(ny - 1, cy + r); j++)
					if (Math.Pow(x0 + (i + .5) * k - x, 2) + Math.Pow(y0 + (j + .5) * k - y, 2) <= zasieg * zasieg) byl[i, j] = true;
		}
		foreach (var slad in slady)
		{
			(long t, double x, double y)? q = null;
			foreach (var p in slad)
			{
				var a = Xy(p.la, p.lo);
				Zaznacz(a.x, a.y);
				if (q is { } b && p.t - b.t < 60000)
				{
					double d = Math.Sqrt(Math.Pow(a.x - b.x, 2) + Math.Pow(a.y - b.y, 2));
					if (d < 500) for (double t = k; t < d; t += k) Zaznacz(b.x + (a.x - b.x) * t / d, b.y + (a.y - b.y) * t / d);
				}
				q = (p.t, a.x, a.y);
			}
		}
		int razem = 0, ok = 0;
		for (int i = 0; i < nx; i++)
			for (int j = 0; j < ny; j++)
				if (Wewnatrz(w, x0 + (i + .5) * k, y0 + (j + .5) * k)) { razem++; if (byl[i, j]) ok++; }
		return (pole / 10000, razem == 0 ? 0 : (int)Math.Floor(100.0 * ok / razem));
	}
}
