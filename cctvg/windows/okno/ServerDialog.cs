using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed class ServerDialog : Form
{
	public string Code;

	private static readonly string[] Names = new string[3] { "Ten komputer (telefony w tej samej sieci Wi‑Fi)", "Serwer w internecie (telefony łączą się z każdego miejsca)", "Serwer zapasowy dla innego centrum" };

	private static readonly string[] Hints = new string[3] { "Zwykłe ustawienie. Nic nie trzeba wpisywać: naciśnij „Zapisz”.", "Wklej kod centrum (sokol://centrum…), który wypisał serwer po instalacji. Traktuj go jak hasło.", "Ten komputer będzie stale kopiował dane i przejmie telefony, gdy główny serwer zniknie. Kod (sokol://zapas…) pokaże program na głównym komputerze: Konfiguracja, Serwer zapasowy." };

	public ServerDialog(int now)
	{
		ServerDialog serverDialog = this;
		((Control)this).Text = "SOKÓŁ CCTVG – serwer";
		((Control)this).Font = new Font("Segoe UI", 10f);
		((ContainerControl)this).AutoScaleMode = (AutoScaleMode)0;
		((Form)this).FormBorderStyle = (FormBorderStyle)3;
		bool maximizeBox = (((Form)this).MinimizeBox = false);
		((Form)this).MaximizeBox = maximizeBox;
		((Form)this).StartPosition = (FormStartPosition)1;
		float k = Ui.Scale((Control)(object)this);
		Func<int, int> px = (int n) => (int)((float)n * k);
		TableLayoutPanel val = new TableLayoutPanel
		{
			AutoSize = true,
			AutoSizeMode = (AutoSizeMode)0,
			ColumnCount = 1,
			Padding = new Padding(px(18)),
			Location = Point.Empty
		};
		RadioButton[] opt = new RadioButton[3];
		Label hint = new Label
		{
			AutoSize = true,
			MaximumSize = new Size(px(560), 0),
			MinimumSize = new Size(px(560), px(64)),
			Margin = new Padding(px(3), px(12), px(3), px(6))
		};
		TextBox code = new TextBox
		{
			Multiline = true,
			Size = new Size(px(560), px(100)),
			Margin = new Padding(px(3), px(3), px(3), px(12))
		};
		Func<int> pick = () => opt[1].Checked ? 1 : (opt[2].Checked ? 2 : 0);
		Action show = () =>
		{
			int num3 = pick();
			((Control)hint).Text = Hints[num3] + ((num3 == now && num3 > 0) ? " Zostaw puste, żeby nic nie zmieniać." : "");
			((Control)code).Enabled = num3 > 0;
		};
		for (int num = 0; num < 3; num++)
		{
			opt[num] = new RadioButton
			{
				Text = Names[num],
				AutoSize = true,
				Checked = (num == now),
				Margin = new Padding(px(3), px(4), px(3), px(4))
			};
			val.Controls.Add((Control)(object)opt[num]);
		}
		val.Controls.Add((Control)(object)hint);
		val.Controls.Add((Control)(object)code);
		FlowLayoutPanel val2 = new FlowLayoutPanel
		{
			AutoSize = true,
			FlowDirection = (FlowDirection)2,
			Anchor = (AnchorStyles)8,
			WrapContents = false
		};
		Func<string, Button> func = (string t) =>
		{
			return new Button
			{
				Text = t,
				AutoSize = true,
				AutoSizeMode = (AutoSizeMode)0,
				Padding = new Padding(px(12), px(5), px(12), px(5)),
				Margin = new Padding(px(8), 0, 0, 0)
			};
		};
		Button val3 = func("Anuluj");
		Button val4 = func("Zapisz i uruchom ponownie");
		val3.DialogResult = (DialogResult)2;
		((Control)val2).Controls.Add((Control)(object)val3);
		((Control)val2).Controls.Add((Control)(object)val4);
		val.Controls.Add((Control)(object)val2);
		RadioButton[] array = opt;
		for (int num2 = 0; num2 < array.Length; num2++)
		{
			array[num2].CheckedChanged += (object s, EventArgs e) =>
			{
				show();
			};
		}
		((Control)val4).Click += (object s, EventArgs e) =>
		{
			int num3 = pick();
			if (num3 == 0)
			{
				serverDialog.Code = null;
			}
			else
			{
				if (num3 == now && ((Control)code).Text.Trim().Length == 0)
				{
					((Form)serverDialog).DialogResult = (DialogResult)2;
					return;
				}
				CentreCode centreCode = CentreCode.Parse(((Control)code).Text);
				if (centreCode == null || centreCode.Backup != (num3 == 2))
				{
					MessageBox.Show((IWin32Window)(object)serverDialog, "To nie jest poprawny kod. Skopiuj całość, od słów " + ((num3 == 2) ? "sokol://zapas" : "sokol://centrum"), "SOKÓŁ CCTVG", (MessageBoxButtons)0, (MessageBoxIcon)48);
					return;
				}
				serverDialog.Code = ((Control)code).Text.Trim();
			}
			((Form)serverDialog).DialogResult = (DialogResult)1;
		};
		show();
		((Control)this).Controls.Add((Control)(object)val);
		((Form)this).AcceptButton = (IButtonControl)(object)val4;
		((Form)this).CancelButton = (IButtonControl)(object)val3;
		((Control)this).AutoSize = true;
		((Form)this).AutoSizeMode = (AutoSizeMode)0;
	}
}
