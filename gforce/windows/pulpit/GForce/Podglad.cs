using System;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GForce;

public sealed class Podglad : Grid
{
	public readonly string Id;

	private readonly Image i = new Image
	{
		Stretch = Stretch.Uniform
	};

	private readonly TextBlock op = U.T("Czekam na obraz…", 14.0, "Mut", gruby: true, zawin: false);

	private readonly TextBlock kom = U.T("");

	private int nr = -1;

	private bool idzie;

	private bool stop;

	private long ostCzas;

	private readonly bool kolory;

	public byte[] Ostatnia { get; private set; }

	public int Obrot { get; private set; }

	public bool Nagrywa { get; set; }

	public event Action<byte[]> Klatka;

	public Podglad(string id, double max = 520.0, bool kolory = false)
	{
		Id = id;
		this.kolory = kolory;
		i.MaxHeight = max;
		MinHeight = 120.0;
		SetResourceReference(Panel.BackgroundProperty, "Pole");
		Children.Add(i);
		Children.Add(kom.Poz(HorizontalAlignment.Center, VerticalAlignment.Center).M(20.0, 20.0, 20.0, 20.0));
		Children.Add(U.Ramka(op, "Tlo1", "Linia", 5.0).Poz(HorizontalAlignment.Left, VerticalAlignment.Bottom).M(8.0, 0.0, 0.0, 8.0));
		Loaded += (object _, RoutedEventArgs _) =>
		{
			Petla();
		};
	}

	public void Zatrzymaj()
	{
		stop = true;
	}

	private async Task Petla()
	{
		if (idzie)
		{
			return;
		}
		idzie = true;
		try
		{
			while (!stop && (IsLoaded || Nagrywa))
			{
				int czekaj = 70;
				try
				{
					JsonElement jsonElement = await Klient.Api($"kamera/{Id}?od={nr}");
					nr = jsonElement.GetProperty("nr").GetInt32();
					TextBlock textBlock;
					string text2;
					if (jsonElement.TryGetProperty("foto", out var value))
					{
						byte[] array = (Ostatnia = Convert.FromBase64String(value.GetString()));
						Obrot = jsonElement.GetProperty("obrot").GetInt32();
						BitmapSource bitmapSource = Klient.Obraz(array);
						if (Obrot % 360 != 0)
						{
							bitmapSource = new TransformedBitmap(bitmapSource, new RotateTransform(Obrot));
						}
						i.Source = ((Motyw.Nocny && !kolory) ? Motyw.Zielen(bitmapSource) : bitmapSource);
						i.Opacity = 1.0;
						kom.Text = "";
						ostCzas = jsonElement.GetProperty("czas").GetInt64();
						op.Text = (Nagrywa ? "NAGRYWANIE, " : "NA ŻYWO, ") + Geo.Czas(jsonElement.GetProperty("czas").GetInt64()).ToString("HH:mm:ss");
						op.Kol(Nagrywa ? "Czerwony" : "Zielony");
						Klatka?.Invoke(array);
					}
					else if (jsonElement.GetProperty("wlaczona").GetBoolean() && ostCzas > 0 && Sztab.Czas - ostCzas > 5000)
					{
						op.Text = "OBRAZ STOI OD " + Geo.Czas(ostCzas).ToString("HH:mm:ss");
						op.Kol("Bursztyn");
						i.Opacity = 0.45;
						czekaj = 400;
					}
					else if (!jsonElement.GetProperty("wlaczona").GetBoolean())
					{
						op.Text = "BEZ OBRAZU";
						op.Kol("Mut");
						i.Opacity = 0.25;
						textBlock = kom;
						if (jsonElement.TryGetProperty("blad", out var value2))
						{
							string text = value2.GetString();
							if (text != null && text != "")
							{
								text2 = text;
								goto IL_037b;
							}
						}
						text2 = "Czekam na obraz…";
						goto IL_037b;
					}
					continue;
					IL_037b:
					textBlock.Text = text2;
					czekaj = 900;
				}
				catch (BladApi bladApi)
				{
					op.Text = "BEZ OBRAZU";
					op.Kol("Mut");
					kom.Text = bladApi.Message;
					czekaj = 1500;
				}
				await Task.Delay(czekaj);
			}
		}
		finally
		{
			idzie = false;
		}
	}
}
