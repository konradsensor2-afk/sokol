using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace GForce;

public sealed class Ikona : FrameworkElement
{
	private static readonly Dictionary<string, Geometry> G = new Dictionary<string, string>
	{
		["sztab"] = "M4 4h16v16H4zM4 9h16M9 9v11M13 13h4M13 16h4",
		["mapa"] = "M3 6l6-2 6 2 6-2v14l-6 2-6-2-6 2zM9 4v14M15 6v14",
		["operacja"] = "M12 21a9 9 0 100-18 9 9 0 000 18zM12 16a4 4 0 100-8 4 4 0 000 8zM12 1v5M12 18v5M1 12h5M18 12h5",
		["misje"] = "M5 21V4M5 4h13l-3 4 3 4H5M9 17l2 2 4-5",
		["jednostki"] = "M9 3h6v5H9zM3 16h6v5H3zM15 16h6v5h-6zM12 8v4M6 16v-4h12v4",
		["rozkazy"] = "M4 9v6h4l8 5V4L8 9zM19 9a4 4 0 010 6M8 15v5h3v-3",
		["meldunki"] = "M6 3h9l4 4v14H6zM15 3v4h4M9 11h7M9 14h7M9 17h4",
		["zespol"] = "M8 11a3 3 0 100-6 3 3 0 000 6zM2.5 19c0-3 2.5-5 5.5-5s5.5 2 5.5 5M16 11a2.5 2.5 0 100-5M16 14c3 0 5.5 2 5.5 5",
		["logistyka"] = "M2 6h12v10H2zM14 10h4l4 3v3h-8M6 19a2 2 0 100-4 2 2 0 000 4zM18 19a2 2 0 100-4 2 2 0 000 4z",
		["lacznosc"] = "M12 14v7M9 21h6M12 12a2 2 0 100-4 2 2 0 000 4zM7.5 14.500a6 6 0 010-9M16.500 5.500a6 6 0 010 9M5 17a10 10 0 010-14M19 3a10 10 0 010 14",
		["dziennik"] = "M5 4h14v16H5zM9 4v16M12 8h4M12 12h4",
		["baza"] = "M4 6c0-3 16-3 16 0v12c0 3-16 3-16 0zM4 6c0 3 16 3 16 0M4 12c0 3 16 3 16 0",
		["lobby"] = "M4 21V4h12v17M16 8h4v13M8 9h4M8 13h4M2 21h20M8 21v-4h4v4",
		["uprawnienia"] = "M12 2l8 3v6c0 5-3.500 9-8 11-4.500-2-8-6-8-11V5zM12 9.500a1.800 1.800 0 100-3.600 1.800 1.800 0 000 3.600zM12 9.500V16M12 13h2.500M12 16h2",
		["dron"] = "M9 10h6v4H9zM9 10L5 7M15 10l4-3M9 14l-4 3M15 14l4 3M2 7h6M16 7h6M2 17h6M16 17h6",
		["kamera"] = "M3 7h12v10H3zM15 11l6-4v10l-6-4z",
		["termo"] = "M10 14V5a2 2 0 014 0v9a4 4 0 11-4 0zM12 9v8M17 6h3M17 10h3",
		["sluzby"] = "M12 2l8 3v6c0 5-3.500 9-8 11-4.500-2-8-6-8-11V5zM12 7l1.500 3 3.300.300-2.500 2.200.800 3.200L12 14l-3.100 1.700.800-3.200-2.500-2.200 3.300-.300z",
		["dzwonek"] = "M6 17V11a6 6 0 0112 0v6l2 2H4zM10 22h4M12 3v2",
		["dzwonekx"] = "M8 6a6 6 0 0110 5v5M6 9v8l-2 2h14M10 22h4M4 3l17 18",
		["nagraj"] = "M12 21a9 9 0 100-18 9 9 0 000 18zM12 15a3 3 0 100-6 3 3 0 000 6z",
		["qr"] = "M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zM14 14h2v2h-2zM18 14h2v2h-2zM14 18h2v2h-2zM18 18h2v2h-2zM7 7v.1M17 7v.1M7 17v.1",
		["telefon"] = "M7 2h10v20H7zM11 19h2",
		["plus"] = "M12 5v14M5 12h14",
		["minus"] = "M5 12h14",
		["x"] = "M6 6l12 12M18 6L6 18",
		["ok"] = "M5 12l5 5 9-11",
		["lewo"] = "M14 6l-6 6 6 6",
		["prawo"] = "M10 6l6 6-6 6",
		["dol"] = "M6 10l6 6 6-6",
		["gora"] = "M6 14l6-6 6 6",
		["kosz"] = "M5 7h14M9 7V4h6v3M7 7l1 13h8l1-13",
		["edycja"] = "M4 20l1-4L16 5l3 3L8 19zM14 7l3 3",
		["noc"] = "M20 14A8 8 0 1110 4a6.500 6.500 0 0010 10z",
		["dzien"] = "M12 16a4 4 0 100-8 4 4 0 000 8zM12 2v2M12 20v2M2 12h2M20 12h2M5 5l1.500 1.500M17.500 17.500L19 19M5 19l1.500-1.500M17.500 6.500L19 5",
		["pelny"] = "M4 9V4h5M20 9V4h-5M4 15v5h5M20 15v5h-5",
		["osoba"] = "M12 12a4 4 0 100-8 4 4 0 000 8zM4 21c0-4 3.500-7 8-7s8 3 8 7",
		["wyloguj"] = "M10 4H4v16h6M9 12h12M17 8l4 4-4 4",
		["klucz"] = "M8 15a5 5 0 115-5M12.500 11.500L21 20v1h-3v-2h-2v-2h-2l-2.500-2.500",
		["warstwy"] = "M12 4l9 5-9 5-9-5zM3 13l9 5 9-5",
		["siatka"] = "M4 4h16v16H4zM4 9.300h16M4 14.700h16M9.300 4v16M14.700 4v16",
		["miarka"] = "M3 16L16 3l5 5L8 21zM7 12l2 2M10 9l2 2M13 6l2 2",
		["cel"] = "M12 18a6 6 0 100-12 6 6 0 000 12zM12 2v5M12 17v5M2 12h5M17 12h5",
		["sektor"] = "M5 8l8-4 6 6-3 9-9 1z",
		["zakaz"] = "M12 21a9 9 0 100-18 9 9 0 000 18zM6 6l12 12",
		["punkt"] = "M12 21s6-6 6-11a6 6 0 10-12 0c0 5 6 11 6 11zM12 12a2 2 0 100-4 2 2 0 000 4z",
		["szukaj"] = "M10 17a7 7 0 100-14 7 7 0 000 14zM15 15l6 6",
		["zegar"] = "M12 21a9 9 0 100-18 9 9 0 000 18zM12 7v5l3 2",
		["alarm"] = "M12 4l9 16H3zM12 10v4M12 17v.01",
		["lista"] = "M8 6h12M8 12h12M8 18h12M4 6h.01M4 12h.01M4 18h.01",
		["czat"] = "M4 5h16v11H10l-4 4v-4H4zM8 9h8M8 12h5",
		["wyslij"] = "M3 11l18-8-7 18-3-8z",
		["foto"] = "M4 7h4l2-2h4l2 2h4v12H4zM12 16a3 3 0 100-6 3 3 0 000 6z",
		["odlacz"] = "M7 2h10v7M17 15v7H7V9M3 3l18 18",
		["kopiuj"] = "M8 8h12v12H8zM16 8V4H4v12h4",
		["plik"] = "M4 4h6l2 3h8v13H4z",
		["ponow"] = "M20 11a8 8 0 10-2 6M20 5v6h-6",
		["start"] = "M7 4l13 8-13 8z",
		["stop"] = "M6 6h12v12H6z",
		["tarcza"] = "M12 3l7 3v6c0 5-3.500 8-7 9-3.500-1-7-4-7-9V6zM9 12l2 2 4-4",
		["serwer"] = "M4 4h16v6H4zM4 14h16v6H4zM7 7h.01M7 17h.01M11 7h6M11 17h6",
		["klodka"] = "M5 11h14v10H5zM8 11V7a4 4 0 018 0v4",
		["trofeum"] = "M7 4h10v5a5 5 0 01-10 0zM7 5H3c0 4 2 5 4 5M17 5h4c0 4-2 5-4 5M12 14v4M8 21h8M9 18h6",
		["kropki"] = "M5 12h.01M12 12h.01M19 12h.01",
		["klucz2"] = "M12 21a9 9 0 100-18 9 9 0 000 18zM9.500 9.500a2.500 2.500 0 015 0c0 1.700-2.500 2-2.500 4M12 17v.01",
		["gogle"] = "M3 7h18v10h-5.500l-2-3h-3l-2 3H3zM6 11h3.500M14.500 11H18",
		["menu"] = "M3 6h18M3 12h18M3 18h18",
		["dom"] = "M4 11l8-7 8 7v9H4zM10 20v-6h4v6"
	}.ToDictionary((KeyValuePair<string, string> x) => x.Key, (KeyValuePair<string, string> x) =>
	{
		Geometry geometry = Geometry.Parse(x.Value);
		geometry.Freeze();
		return geometry;
	});

	public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(typeof(Ikona), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.Inherits));

	private string n;

	public string Nazwa
	{
		get
		{
			return n;
		}
		set
		{
			n = value;
			InvalidateVisual();
		}
	}

	public double Grubosc { get; set; } = 1.8;

	public Ikona(string nazwa, double r = 22.0)
	{
		n = nazwa;
		Width = (Height = r);
		VerticalAlignment = VerticalAlignment.Center;
		IsHitTestVisible = false;
		SnapsToDevicePixels = false;
	}

	protected override void OnRender(DrawingContext d)
	{
		if (n != null && G.TryGetValue(n, out var value))
		{
			double num = ActualWidth / 24.0;
			Pen pen = new Pen((Brush)GetValue(ForegroundProperty), Grubosc)
			{
				LineJoin = PenLineJoin.Round,
				StartLineCap = PenLineCap.Round,
				EndLineCap = PenLineCap.Round
			};
			d.PushTransform(new ScaleTransform(num, num));
			d.DrawGeometry(null, pen, value);
			d.Pop();
		}
	}
}
