using System;
using System.Drawing;
using System.Windows.Forms;

internal static class Ui
{
	public static float Scale(Control c)
	{
		Graphics val = c.CreateGraphics();
		try
		{
			return val.DpiX / 96f;
		}
		finally
		{
			((IDisposable)val)?.Dispose();
		}
	}
}
