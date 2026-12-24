using System;
using System.ComponentModel;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class Download : Form
{
	private readonly Label text = new Label
	{
		AutoSize = false,
		Dock = (DockStyle)1,
		Height = 44,
		TextAlign = (ContentAlignment)16
	};

	private readonly ProgressBar bar = new ProgressBar
	{
		Dock = (DockStyle)1,
		Height = 24
	};

	private volatile bool stop;

	private volatile bool done;

	public string Error;

	public Download(string dir)
	{
		Download download = this;
		((Control)this).Text = "SOKÓŁ CCTVG – przygotowanie";
		((Control)this).Font = new Font("Segoe UI", 10f);
		float num = Ui.Scale((Control)(object)this);
		((Form)this).ClientSize = new Size((int)(500f * num), (int)(170f * num));
		((Control)this).Padding = new Padding((int)(18f * num));
		((Control)text).Height = (int)(56f * num);
		((Control)bar).Height = (int)(24f * num);
		((Form)this).FormBorderStyle = (FormBorderStyle)3;
		bool maximizeBox = (((Form)this).MinimizeBox = false);
		((Form)this).MaximizeBox = maximizeBox;
		((Form)this).StartPosition = (FormStartPosition)1;
		try
		{
			((Form)this).Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
		}
		catch (Exception)
		{
		}
		Button no = new Button
		{
			Text = "Anuluj",
			Dock = (DockStyle)2,
			Height = (int)(38f * num)
		};
		((Control)no).Click += (object s, EventArgs e) =>
		{
			download.stop = true;
			((Control)no).Enabled = false;
		};
		((Control)this).Controls.Add((Control)(object)bar);
		((Control)this).Controls.Add((Control)(object)text);
		((Control)this).Controls.Add((Control)(object)no);
		((Form)this).FormClosing += (object s, FormClosingEventArgs e) =>
		{
			if (!download.done)
			{
				download.stop = true;
				((CancelEventArgs)(object)e).Cancel = true;
			}
		};
		((Form)this).Shown += async (object s, EventArgs e) =>
		{
			SynchronizationContext ui = SynchronizationContext.Current;
			try
			{
				await Task.Run(() =>
				{
					NetRuntime.Install(dir, (string t, int p) =>
					{
						ui.Post((object o) =>
						{
							((Control)download.text).Text = t;
							download.bar.Value = Math.Max(0, Math.Min(100, p));
						}, null);
					}, () => download.stop);
				});
			}
			catch (OperationCanceledException)
			{
			}
			catch (Exception ex3)
			{
				download.Error = ex3.Message;
			}
			download.done = true;
			((Form)download).Close();
		};
	}
}
