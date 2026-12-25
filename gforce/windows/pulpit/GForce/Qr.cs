using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;

namespace GForce;

public sealed class Qr : FrameworkElement
{
	private readonly bool[,] m;

	private readonly int n;

	private static readonly int[] Ec = new int[31]
	{
		0, 10, 16, 26, 18, 24, 16, 18, 22, 22,
		26, 30, 22, 22, 24, 24, 28, 28, 26, 26,
		26, 26, 28, 28, 28, 28, 28, 28, 28, 28,
		28
	};

	private static readonly int[] Bl = new int[31]
	{
		0, 1, 1, 1, 2, 2, 4, 4, 4, 5,
		5, 5, 8, 9, 9, 10, 10, 11, 13, 14,
		16, 17, 17, 18, 20, 21, 23, 25, 26, 28,
		29
	};

	public Qr(string t, double r)
	{
		m = Koduj(Encoding.UTF8.GetBytes(t));
		n = m.GetLength(0);
		Width = (Height = r);
		SnapsToDevicePixels = true;
		AutomationProperties.SetName(this, "Kod QR zaproszenia");
	}

	protected override void OnRender(DrawingContext d)
	{
		double num = ActualWidth / (double)(n + 8);
		d.DrawRectangle(Brushes.White, null, new Rect(0.0, 0.0, ActualWidth, ActualHeight));
		StreamGeometry streamGeometry = new StreamGeometry();
		using (StreamGeometryContext streamGeometryContext = streamGeometry.Open())
		{
			for (int i = 0; i < n; i++)
			{
				for (int j = 0; j < n; j++)
				{
					if (m[i, j])
					{
						int k;
						for (k = j; k + 1 < n && m[i, k + 1]; k++)
						{
						}
						streamGeometryContext.BeginFigure(new Point((double)(j + 4) * num, (double)(i + 4) * num), isFilled: true, isClosed: true);
						int num2 = 3;
						List<Point> list = new List<Point>(num2);
						CollectionsMarshal.SetCount(list, num2);
						Span<Point> span = CollectionsMarshal.AsSpan(list);
						int num3 = 0;
						span[num3] = new Point((double)(k + 5) * num, (double)(i + 4) * num);
						num3++;
						span[num3] = new Point((double)(k + 5) * num, (double)(i + 5) * num + 0.2);
						num3++;
						span[num3] = new Point((double)(j + 4) * num, (double)(i + 5) * num + 0.2);
						streamGeometryContext.PolyLineTo(list, isStroked: false, isSmoothJoin: false);
						j = k;
					}
				}
			}
		}
		streamGeometry.Freeze();
		d.DrawGeometry(Brushes.Black, null, streamGeometry);
	}

	private static int Surowe(int v)
	{
		int num = (16 * v + 128) * v + 64;
		if (v >= 2)
		{
			int num2 = v / 7 + 2;
			num -= (25 * num2 - 10) * num2 - 55;
			if (v >= 7)
			{
				num -= 36;
			}
		}
		return num / 8;
	}

	private static int Dane(int v)
	{
		return Surowe(v) - Ec[v] * Bl[v];
	}

	private static byte Mn(int x, int y)
	{
		int num = 0;
		for (int num2 = 7; num2 >= 0; num2--)
		{
			num = (num << 1) ^ ((num >> 7) * 285);
			num ^= ((y >> num2) & 1) * x;
		}
		return (byte)num;
	}

	public static bool[,] Koduj(byte[] d)
	{
		int i;
		for (i = 1; i <= 30 && 4 + ((i < 10) ? 8 : 16) + d.Length * 8 > Dane(i) * 8; i++)
		{
		}
		if (i > 30)
		{
			throw new ArgumentException("Za długi kod.");
		}
		List<bool> b = new List<bool>();
		P(4, 4);
		P(d.Length, (i < 10) ? 8 : 16);
		byte[] array = d;
		for (int j = 0; j < array.Length; j++)
		{
			P(array[j], 8);
		}
		int num = Dane(i) * 8;
		P(0, Math.Min(4, num - b.Count));
		P(0, (8 - b.Count % 8) % 8);
		int num2 = 236;
		while (b.Count < num)
		{
			P(num2, 8);
			num2 ^= 0xFD;
		}
		byte[] array2 = new byte[b.Count / 8];
		for (int k = 0; k < b.Count; k++)
		{
			if (b[k])
			{
				array2[k / 8] |= (byte)(1 << 7 - k % 8);
			}
		}
		int num3 = Bl[i];
		int num4 = Ec[i];
		int num5 = Surowe(i);
		int num6 = num3 - num5 % num3;
		int num7 = num5 / num3;
		byte[] array3 = new byte[num4];
		array3[num4 - 1] = 1;
		int num8 = 1;
		for (int l = 0; l < num4; l++)
		{
			for (int m = 0; m < num4; m++)
			{
				array3[m] = Mn(array3[m], num8);
				if (m + 1 < num4)
				{
					array3[m] ^= array3[m + 1];
				}
			}
			num8 = Mn(num8, 2);
		}
		List<byte[]> list = new List<byte[]>();
		int n = 0;
		int num9 = 0;
		for (; n < num3; n++)
		{
			int num10 = num7 - num4 + ((n >= num6) ? 1 : 0);
			byte[] subArray = array2[num9..(num9 + num10)];
			num9 += num10;
			byte[] array4 = new byte[num4];
			array = subArray;
			int num11;
			for (num11 = 0; num11 < array.Length; num11++)
			{
				byte y = (byte)(array[num11] ^ array4[0]);
				Array.Copy(array4, 1, array4, 0, num4 - 1);
				array4[num4 - 1] = 0;
				for (int num12 = 0; num12 < num4; num12++)
				{
					array4[num12] ^= Mn(array3[num12], y);
				}
			}
			array = subArray;
			byte[] array5 = ((n < num6) ? new byte[1] : Array.Empty<byte>());
			byte[] array6 = array4;
			num11 = 0;
			byte[] array7 = new byte[array.Length + array5.Length + array6.Length];
			ReadOnlySpan<byte> readOnlySpan = new ReadOnlySpan<byte>(array);
			readOnlySpan.CopyTo(new Span<byte>(array7).Slice(num11, readOnlySpan.Length));
			num11 += readOnlySpan.Length;
			ReadOnlySpan<byte> readOnlySpan2 = new ReadOnlySpan<byte>(array5);
			readOnlySpan2.CopyTo(new Span<byte>(array7).Slice(num11, readOnlySpan2.Length));
			num11 += readOnlySpan2.Length;
			ReadOnlySpan<byte> readOnlySpan3 = new ReadOnlySpan<byte>(array6);
			readOnlySpan3.CopyTo(new Span<byte>(array7).Slice(num11, readOnlySpan3.Length));
			num11 += readOnlySpan3.Length;
			list.Add(array7);
		}
		List<byte> list2 = new List<byte>();
		for (int num13 = 0; num13 < list[list.Count - 1].Length; num13++)
		{
			for (int num14 = 0; num14 < num3; num14++)
			{
				if (num13 != num7 - num4 || num14 >= num6)
				{
					list2.Add(list[num14][num13]);
				}
			}
		}
		int n2 = i * 4 + 17;
		bool[,] m2 = new bool[n2, n2];
		bool[,] fn = new bool[n2, n2];
		for (int num15 = 0; num15 < n2; num15++)
		{
			F(6, num15, num15 % 2 == 0);
			F(num15, 6, num15 % 2 == 0);
		}
		(int, int)[] array8 = new (int, int)[3]
		{
			(3, 3),
			(n2 - 4, 3),
			(3, n2 - 4)
		};
		for (int num16 = 0; num16 < array8.Length; num16++)
		{
			(int, int) tuple = array8[num16];
			int item = tuple.Item1;
			int item2 = tuple.Item2;
			for (int num17 = -4; num17 <= 4; num17++)
			{
				for (int num18 = -4; num18 <= 4; num18++)
				{
					int num19 = Math.Max(Math.Abs(num18), Math.Abs(num17));
					int num20 = item + num18;
					int num21 = item2 + num17;
					if (num20 >= 0 && num20 < n2 && num21 >= 0 && num21 < n2)
					{
						F(num20, num21, num19 != 2 && num19 != 4);
					}
				}
			}
		}
		if (i > 1)
		{
			int num22 = i / 7 + 2;
			int num23 = (i * 8 + num22 * 3 + 5) / (num22 * 4 - 4) * 2;
			int[] array9 = new int[num22];
			array9[0] = 6;
			int num24 = num22 - 1;
			int num25 = n2 - 7;
			while (num24 >= 1)
			{
				array9[num24] = num25;
				num24--;
				num25 -= num23;
			}
			for (int num26 = 0; num26 < num22; num26++)
			{
				for (int num27 = 0; num27 < num22; num27++)
				{
					if ((num26 == 0 && num27 == 0) || (num26 == 0 && num27 == num22 - 1) || (num26 == num22 - 1 && num27 == 0))
					{
						continue;
					}
					for (int num28 = -2; num28 <= 2; num28++)
					{
						for (int num29 = -2; num29 <= 2; num29++)
						{
							F(array9[num26] + num29, array9[num27] + num28, Math.Max(Math.Abs(num29), Math.Abs(num28)) != 1);
						}
					}
				}
			}
		}
		Fmt(0);
		if (i >= 7)
		{
			int num30 = i;
			for (int num31 = 0; num31 < 12; num31++)
			{
				num30 = (num30 << 1) ^ ((num30 >> 11) * 7973);
			}
			int num32 = (i << 12) | num30;
			for (int num33 = 0; num33 < 18; num33++)
			{
				bool flag = ((num32 >> num33) & 1) == 1;
				int num34 = n2 - 11 + num33 % 3;
				int num35 = num33 / 3;
				F(num34, num35, flag);
				F(num35, num34, flag);
			}
		}
		int num36 = 0;
		for (int num37 = n2 - 1; num37 >= 1; num37 -= 2)
		{
			if (num37 == 6)
			{
				num37 = 5;
			}
			for (int num38 = 0; num38 < n2; num38++)
			{
				for (int num39 = 0; num39 < 2; num39++)
				{
					int num40 = num37 - num39;
					int num41 = ((((num37 + 1) & 2) == 0) ? (n2 - 1 - num38) : num38);
					if (!fn[num41, num40] && num36 < list2.Count * 8)
					{
						m2[num41, num40] = ((list2[num36 >> 3] >> 7 - (num36 & 7)) & 1) == 1;
						num36++;
					}
				}
			}
		}
		int num42 = 0;
		int num43 = int.MaxValue;
		for (int num44 = 0; num44 < 8; num44++)
		{
			Mask(num44);
			Fmt(num44);
			int num45 = Kara();
			if (num45 < num43)
			{
				num43 = num45;
				num42 = num44;
			}
			Mask(num44);
		}
		Mask(num42);
		Fmt(num42);
		return m2;
		void F(int x, int num46, bool flag2)
		{
			m2[num46, x] = flag2;
			fn[num46, x] = true;
		}
		void Fmt(int mask)
		{
			int num46 = 0 | mask;
			int num47 = num46;
			for (int num48 = 0; num48 < 10; num48++)
			{
				num47 = (num47 << 1) ^ ((num47 >> 9) * 1335);
			}
			int bi = ((num46 << 10) | num47) ^ 0x5412;
			for (int num49 = 0; num49 <= 5; num49++)
			{
				F(8, num49, B(num49));
			}
			F(8, 7, B(6));
			F(8, 8, B(7));
			F(7, 8, B(8));
			for (int num50 = 9; num50 < 15; num50++)
			{
				F(14 - num50, 8, B(num50));
			}
			for (int num51 = 0; num51 < 8; num51++)
			{
				F(n2 - 1 - num51, 8, B(num51));
			}
			for (int num52 = 8; num52 < 15; num52++)
			{
				F(8, n2 - 15 + num52, B(num52));
			}
			F(8, n2 - 8, flag2: true);
			bool B(int num53)
			{
				return ((bi >> num53) & 1) == 1;
			}
		}
		int Kara()
		{
			int num46 = 0;
			int num47 = 0;
			for (int num48 = 0; num48 < n2; num48++)
			{
				int num49 = 0;
				int num50 = 0;
				for (int num51 = 0; num51 < n2; num51++)
				{
					if (m2[num48, num51])
					{
						num47++;
					}
					num49 = ((num51 <= 0 || m2[num48, num51] != m2[num48, num51 - 1]) ? 1 : (num49 + 1));
					if (num49 == 5)
					{
						num46 += 3;
					}
					else if (num49 > 5)
					{
						num46++;
					}
					num50 = ((num51 <= 0 || m2[num51, num48] != m2[num51 - 1, num48]) ? 1 : (num50 + 1));
					if (num50 == 5)
					{
						num46 += 3;
					}
					else if (num50 > 5)
					{
						num46++;
					}
					if (num51 > 0 && num48 > 0 && m2[num48, num51] == m2[num48 - 1, num51] && m2[num48, num51] == m2[num48, num51 - 1] && m2[num48, num51] == m2[num48 - 1, num51 - 1])
					{
						num46 += 3;
					}
				}
			}
			return num46 + Math.Abs(num47 * 20 - n2 * n2 * 10) / (n2 * n2) * 10;
		}
		void Mask(int num48)
		{
			for (int num46 = 0; num46 < n2; num46++)
			{
				for (int num47 = 0; num47 < n2; num47++)
				{
					if (num48 switch
					{
						0 => (num47 + num46) % 2 == 0, 
						1 => num46 % 2 == 0, 
						2 => num47 % 3 == 0, 
						3 => (num47 + num46) % 3 == 0, 
						4 => (num47 / 3 + num46 / 2) % 2 == 0, 
						5 => num47 * num46 % 2 + num47 * num46 % 3 == 0, 
						6 => (num47 * num46 % 2 + num47 * num46 % 3) % 2 == 0, 
						_ => ((num47 + num46) % 2 + num47 * num46 % 3) % 2 == 0, 
					} && !fn[num46, num47])
					{
						m2[num46, num47] = !m2[num46, num47];
					}
				}
			}
		}
		void P(int w, int il)
		{
			for (int num46 = il - 1; num46 >= 0; num46--)
			{
				b.Add(((w >> num46) & 1) == 1);
			}
		}
	}
}
