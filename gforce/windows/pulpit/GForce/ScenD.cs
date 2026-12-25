using System;
using System.Collections.Generic;
using System.Linq;

namespace GForce;

public sealed class ScenD
{
	public sealed class Pk
	{
		public string rodzaj { get; set; }

		public string nazwa { get; set; }

		public int x { get; set; }

		public int y { get; set; }
	}

	public sealed class Ob
	{
		public string nazwa { get; set; }

		public string rodzaj { get; set; }

		public int[] k { get; set; }
	}

	public string tytul { get; set; } = "";

	public string kryptonim { get; set; } = "";

	public string podtytul { get; set; } = "";

	public int limit { get; set; } = 60;

	public int promien { get; set; } = 1000;

	public string ludzie { get; set; } = "";

	public string trudnosc { get; set; } = "średnia";

	public string fabula { get; set; } = "";

	public string przygotowanie { get; set; } = "";

	public Dictionary<string, string> rozkaz { get; set; } = new Dictionary<string, string>();

	public List<ZadD> zadania { get; set; } = new List<ZadD>();

	public List<WydD> wydarzenia { get; set; } = new List<WydD>();

	public List<Pk> punkty { get; set; } = new List<Pk>();

	public List<Ob> obszary { get; set; } = new List<Ob>();

	public Scenariusz Jako(string id)
	{
		string text = tytul;
		string text2 = kryptonim;
		string text3 = podtytul;
		int num = limit;
		int num2 = promien;
		string text4 = ludzie;
		string text5 = ((text4 != null && text4.Length > 0) ? ludzie : "dowolna liczba osób");
		text4 = trudnosc;
		return new Scenariusz(id, text, text2, text3, "tarcza", num, num2, text5, (text4 != null && text4.Length > 0) ? trudnosc : "średnia", fabula, przygotowanie, rozkaz, zadania.Select((ZadD z) => (tekst: z.tekst, pkt: z.pkt)).ToArray(), wydarzenia.Select((WydD w) => (min: w.min, tekst: w.tekst, falszywe: w.falszywe)).ToArray(), punkty.Select((Pk p) => (rodzaj: p.rodzaj, nazwa: p.nazwa, x: p.x, y: p.y)).ToArray(), obszary.Select((Ob o) => (nazwa: o.nazwa, rodzaj: o.rodzaj, k: o.k)).ToArray());
	}

	public static ScenD Z(Scenariusz s)
	{
		return new ScenD
		{
			tytul = s.Tytul,
			kryptonim = s.Kryptonim,
			podtytul = s.Podtytul,
			limit = s.Limit,
			promien = s.Promien,
			ludzie = s.Ludzie,
			trudnosc = s.Trudnosc,
			fabula = s.Fabula,
			przygotowanie = s.Przygotowanie,
			rozkaz = new Dictionary<string, string>(s.Rozkaz),
			zadania = s.Zadania.Select(((string t, int p) z) =>
			{
				ZadD zadD = new ZadD();
				(zadD.tekst, zadD.pkt) = z;
				return zadD;
			}).ToList(),
			wydarzenia = s.Wydarzenia.Select(((int m, string t, bool f) w) =>
			{
				WydD wydD = new WydD();
				(wydD.min, wydD.tekst, wydD.falszywe) = w;
				return wydD;
			}).ToList(),
			punkty = s.Punkty.Select(((string r, string n, int x, int y) p) =>
			{
				Pk pk = new Pk();
				(pk.rodzaj, pk.nazwa, pk.x, pk.y) = p;
				return pk;
			}).ToList(),
			obszary = s.Obszary.Select(((string n, string r, int[] k) o) =>
			{
				Ob ob = new Ob();
				(ob.nazwa, ob.rodzaj, ob.k) = o;
				return ob;
			}).ToList()
		};
	}

	public bool ZMapy(Dane d)
	{
		Operacja operacja = d.operacja;
		double a;
		double o;
		double kx;
		if (operacja != null)
		{
			double? lat = operacja.lat;
			if (lat.HasValue)
			{
				a = lat.GetValueOrDefault();
				double? lon = operacja.lon;
				if (lon.HasValue)
				{
					o = lon.GetValueOrDefault();
					kx = 111320.0 * Math.Cos(a * Math.PI / 180.0);
					punkty = d.punkty.Select((PunktD p) => new Pk
					{
						rodzaj = p.rodzaj,
						nazwa = p.nazwa,
						x = X(p.lon),
						y = Y(p.lat)
					}).ToList();
					obszary = d.obszary.Select((ObszarD x) => new Ob
					{
						nazwa = x.nazwa,
						rodzaj = x.rodzaj,
						k = x.K.SelectMany((double[] q) => new int[2]
						{
							X(q[1]),
							Y(q[0])
						}).ToArray()
					}).ToList();
					return true;
				}
			}
		}
		return false;
		int X(double l)
		{
			return (int)Math.Round((l - o) * kx);
		}
		int Y(double l)
		{
			return (int)Math.Round((l - a) * 110574.0);
		}
	}
}
