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
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_003a: Expected Obj, but got Unknown
		//IL_007f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0084: Unknown result type (might be due to invalid IL or missing references)
		//IL_008b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0092: Unknown result type (might be due to invalid IL or missing references)
		//IL_0099: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bd: Expected Obj, but got Unknown
		//IL_00ca: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f2: Unknown result type (might be due to invalid IL or missing references)
		//IL_011a: Unknown result type (might be due to invalid IL or missing references)
		//IL_014c: Unknown result type (might be due to invalid IL or missing references)
		//IL_015b: Expected Obj, but got Unknown
		//IL_015c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0161: Unknown result type (might be due to invalid IL or missing references)
		//IL_0168: Unknown result type (might be due to invalid IL or missing references)
		//IL_0190: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d1: Expected Obj, but got Unknown
		//IL_0205: Unknown result type (might be due to invalid IL or missing references)
		//IL_020a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0218: Unknown result type (might be due to invalid IL or missing references)
		//IL_021f: Unknown result type (might be due to invalid IL or missing references)
		//IL_022f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0260: Unknown result type (might be due to invalid IL or missing references)
		//IL_026b: Expected Obj, but got Unknown
		//IL_02af: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_02bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d1: Expected Obj, but got Unknown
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
			((ControlCollection)val.Controls).Add((Control)(object)opt[num]);
		}
		((ControlCollection)val.Controls).Add((Control)(object)hint);
		((ControlCollection)val.Controls).Add((Control)(object)code);
		FlowLayoutPanel val2 = new FlowLayoutPanel
		{
			AutoSize = true,
			FlowDirection = (FlowDirection)2,
			Anchor = (AnchorStyles)8,
			WrapContents = false
		};
		Func<string, Button> func = (string t) =>
		{
			//IL_0000: Unknown result type (might be due to invalid IL or missing references)
			//IL_0005: Unknown result type (might be due to invalid IL or missing references)
			//IL_000c: Unknown result type (might be due to invalid IL or missing references)
			//IL_0013: Unknown result type (might be due to invalid IL or missing references)
			//IL_001a: Unknown result type (might be due to invalid IL or missing references)
			//IL_004d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0057: Unknown result type (might be due to invalid IL or missing references)
			//IL_0067: Unknown result type (might be due to invalid IL or missing references)
			//IL_0072: Expected Obj, but got Unknown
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
		((ControlCollection)val.Controls).Add((Control)(object)val2);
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
			//IL_0095: Unknown result type (might be due to invalid IL or missing references)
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
