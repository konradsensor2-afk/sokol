using System;
using System.Collections;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal sealed class Shell : Form
{
	[Serializable]
	[CompilerGenerated]
	private sealed class _003C_003Ec
	{
		public static readonly _003C_003Ec _003C_003E9 = new _003C_003Ec();

		public static FormClosingEventHandler _003C_003E9__6_0;

		public static EventHandler<CoreWebView2ServerCertificateErrorDetectedEventArgs> _003C_003E9__9_2;

		public static EventHandler<CoreWebView2NavigationStartingEventArgs> _003C_003E9__9_5;

		public static EventHandler<CoreWebView2PermissionRequestedEventArgs> _003C_003E9__9_6;

		internal void _003C_002Ector_003Eb__6_0(object s, FormClosingEventArgs e)
		{
			//IL_0001: Unknown result type (might be due to invalid IL or missing references)
			//IL_0007: Invalid comparison between Unknown and I4
			//IL_0024: Unknown result type (might be due to invalid IL or missing references)
			//IL_002a: Invalid comparison between Unknown and I4
			if ((int)e.CloseReason == 3 && !Program.Again && Program.ServerRunning && (int)MessageBox.Show("Zamknięcie programu wyłączy serwer: telefony stracą łączność z centrum, a ich dane poczekają w telefonach.\n\nZamknąć?", "SOKÓŁ CCTVG", (MessageBoxButtons)4, (MessageBoxIcon)32) != 6)
			{
				((CancelEventArgs)(object)e).Cancel = true;
			}
		}

		internal void _003CPrepare_003Eb__9_2(object s, CoreWebView2ServerCertificateErrorDetectedEventArgs e)
		{
			bool flag = false;
			try
			{
				flag = Program.Remote != null && Origin(e.RequestUri) == Origin(Program.Remote.Url) && CentreCode.PinOf(e.ServerCertificate.ToPemEncoding()) == Program.Remote.Pin;
			}
			catch (Exception)
			{
			}
			e.Action = ((!flag) ? CoreWebView2ServerCertificateErrorAction.Cancel : CoreWebView2ServerCertificateErrorAction.AlwaysAllow);
		}

		internal void _003CPrepare_003Eb__9_5(object s, CoreWebView2NavigationStartingEventArgs e)
		{
			if (!Own(e.Uri))
			{
				e.Cancel = true;
				External(e.Uri);
			}
		}

		internal void _003CPrepare_003Eb__9_6(object s, CoreWebView2PermissionRequestedEventArgs e)
		{
			if (!Own(e.Uri))
			{
				e.State = CoreWebView2PermissionState.Deny;
			}
		}
	}

	private readonly WebView2 view;

	private CoreWebView2Environment env;

	private readonly bool main;

	private FormWindowState before;

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);

	protected override void OnHandleCreated(EventArgs e)
	{
		((Form)this).OnHandleCreated(e);
		try
		{
			int v = 1;
			int v2 = 1055253;
			DwmSetWindowAttribute(((Control)this).Handle, 20, ref v, 4);
			DwmSetWindowAttribute(((Control)this).Handle, 35, ref v2, 4);
		}
		catch (Exception)
		{
		}
	}

	public Shell(CoreWebView2Environment shared)
	{
		//IL_00be: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c9: Expected Obj, but got Unknown
		WebView2 webView = new WebView2();
		((Control)webView).Dock = (DockStyle)5;
		webView.DefaultBackgroundColor = Color.FromArgb(21, 26, 16);
		view = webView;
		((Form)this)._002Ector();
		env = shared;
		main = shared == null;
		((Control)this).Text = "SOKÓŁ CCTVG – centrum dowodzenia";
		((Control)this).BackColor = Color.FromArgb(21, 26, 16);
		((Form)this).ClientSize = new Size(1280, 760);
		((Control)this).MinimumSize = new Size(700, 480);
		try
		{
			((Form)this).Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
		}
		catch (Exception)
		{
		}
		((Control)this).Controls.Add((Control)(object)view);
		if (shared == null)
		{
			FormClosingEventHandler val = _003C_003Ec._003C_003E9__6_0;
			if (val == null)
			{
				FormClosingEventHandler val2 = (object s, FormClosingEventArgs e) =>
				{
					//IL_0001: Unknown result type (might be due to invalid IL or missing references)
					//IL_0007: Invalid comparison between Unknown and I4
					//IL_0024: Unknown result type (might be due to invalid IL or missing references)
					//IL_002a: Invalid comparison between Unknown and I4
					if ((int)e.CloseReason == 3 && !Program.Again && Program.ServerRunning && (int)MessageBox.Show("Zamknięcie programu wyłączy serwer: telefony stracą łączność z centrum, a ich dane poczekają w telefonach.\n\nZamknąć?", "SOKÓŁ CCTVG", (MessageBoxButtons)4, (MessageBoxIcon)32) != 6)
					{
						((CancelEventArgs)(object)e).Cancel = true;
					}
				};
				_003C_003Ec._003C_003E9__6_0 = val2;
				val = val2;
			}
			((Form)this).FormClosing += val;
		}
		if (shared == null)
		{
			((Form)this).StartPosition = (FormStartPosition)1;
			((Form)this).WindowState = (FormWindowState)2;
			((Form)this).Load += async (object s, EventArgs e) =>
			{
				await Begin();
			};
		}
		else
		{
			Place();
		}
	}

	private void Place()
	{
		((Form)this).StartPosition = (FormStartPosition)0;
		Screen val = Screen.PrimaryScreen;
		Screen[] allScreens = Screen.AllScreens;
		foreach (Screen val2 in allScreens)
		{
			if (!val2.Primary)
			{
				val = val2;
				break;
			}
		}
		Rectangle workingArea = val.WorkingArea;
		((Form)this).Size = new Size(Math.Min(1100, workingArea.Width), Math.Min(800, workingArea.Height));
		((Form)this).Location = new Point(workingArea.X + (workingArea.Width - ((Control)this).Width) / 2, workingArea.Y + (workingArea.Height - ((Control)this).Height) / 2);
	}

	private async Task Begin()
	{
		_ = 1;
		try
		{
			string userDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SokolCCTVG", "WebView2");
			env = await CoreWebView2Environment.CreateAsync(null, userDataFolder, new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required"));
			await Prepare();
			view.CoreWebView2.Navigate(Program.Home);
		}
		catch (Exception ex)
		{
			MessageBox.Show("Nie udało się uruchomić interfejsu.\n\n" + ex.Message, "SOKÓŁ CCTVG", (MessageBoxButtons)0, (MessageBoxIcon)16);
			((Form)this).Close();
		}
	}

	private async Task Prepare()
	{
		await view.EnsureCoreWebView2Async(env);
		CoreWebView2 c = view.CoreWebView2;
		c.SetVirtualHostNameToFolderMapping("sokol.example", Path.Combine(Application.StartupPath, "web"), CoreWebView2HostResourceAccessKind.DenyCors);
		c.Settings.AreDevToolsEnabled = false;
		c.Settings.IsStatusBarEnabled = false;
		c.Settings.IsPasswordAutosaveEnabled = false;
		c.Settings.IsGeneralAutofillEnabled = false;
		c.DocumentTitleChanged += (object s, object e) =>
		{
			((Control)this).Text = c.DocumentTitle;
		};
		c.WindowCloseRequested += (object s, object e) =>
		{
			((Form)this).Close();
		};
		c.ServerCertificateErrorDetected += (object s, CoreWebView2ServerCertificateErrorDetectedEventArgs e) =>
		{
			bool flag = false;
			try
			{
				flag = Program.Remote != null && Origin(e.RequestUri) == Origin(Program.Remote.Url) && CentreCode.PinOf(e.ServerCertificate.ToPemEncoding()) == Program.Remote.Pin;
			}
			catch (Exception)
			{
			}
			e.Action = ((!flag) ? CoreWebView2ServerCertificateErrorAction.Cancel : CoreWebView2ServerCertificateErrorAction.AlwaysAllow);
		};
		c.WebMessageReceived += (object s, CoreWebView2WebMessageReceivedEventArgs e) =>
		{
			string text = null;
			try
			{
				text = e.TryGetWebMessageAsString();
			}
			catch (Exception)
			{
			}
			if (text == "serwer" && Own(e.Source))
			{
				((Control)this).BeginInvoke((Delegate)new Action(Change));
			}
		};
		c.NavigationCompleted += (object s, CoreWebView2NavigationCompletedEventArgs e) =>
		{
			if (!e.IsSuccess && main && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
			{
				((Control)this).BeginInvoke((Delegate)(Action)(() =>
				{
					//IL_002b: Unknown result type (might be due to invalid IL or missing references)
					//IL_0030: Unknown result type (might be due to invalid IL or missing references)
					//IL_0031: Unknown result type (might be due to invalid IL or missing references)
					//IL_0033: Invalid comparison between Unknown and I4
					//IL_0046: Unknown result type (might be due to invalid IL or missing references)
					//IL_0048: Invalid comparison between Unknown and I4
					DialogResult val = MessageBox.Show((IWin32Window)(object)this, ((Program.Remote != null) ? "Brak połączenia z serwerem w internecie. Sprawdź internet i czy serwer działa." : "Panel nie odpowiada.") + "\n\nTak – spróbuj ponownie\nNie – zmień serwer", "SOKÓŁ CCTVG", (MessageBoxButtons)3, (MessageBoxIcon)48);
					if ((int)val == 6)
					{
						c.Navigate(Program.Home);
					}
					else if ((int)val == 7)
					{
						Change();
					}
				}));
			}
		};
		c.NavigationStarting += (object s, CoreWebView2NavigationStartingEventArgs e) =>
		{
			if (!Own(e.Uri))
			{
				e.Cancel = true;
				External(e.Uri);
			}
		};
		c.PermissionRequested += (object s, CoreWebView2PermissionRequestedEventArgs e) =>
		{
			if (!Own(e.Uri))
			{
				e.State = CoreWebView2PermissionState.Deny;
			}
		};
		c.ContainsFullScreenElementChanged += (object s, object e) =>
		{
			Full(c.ContainsFullScreenElement);
		};
		c.NewWindowRequested += async (object s, CoreWebView2NewWindowRequestedEventArgs e) =>
		{
			if (!Own(e.Uri))
			{
				e.Handled = true;
				External(e.Uri);
				return;
			}
			CoreWebView2Deferral d = e.GetDeferral();
			try
			{
				Shell w = new Shell(env);
				((Control)w).Show();
				await w.Prepare();
				e.NewWindow = w.view.CoreWebView2;
				e.Handled = true;
			}
			catch (Exception ex)
			{
				e.Handled = true;
				MessageBox.Show(ex.Message, "SOKÓŁ CCTVG");
			}
			finally
			{
				d.Complete();
			}
		};
	}

	private void Change()
	{
		if (!Program.ChooseServer((IWin32Window)(object)this))
		{
			return;
		}
		Form[] array = ((IEnumerable)Application.OpenForms).Cast<Form>().ToArray();
		foreach (Form val in array)
		{
			if ((object)val != this)
			{
				val.Close();
			}
		}
		((Form)this).Close();
	}

	private static string Origin(string u)
	{
		Uri uri = new Uri(u);
		return uri.Scheme + "://" + uri.Host + ":" + uri.Port;
	}

	private static bool Own(string u)
	{
		if (!(u == "about:blank"))
		{
			if (Uri.TryCreate(u, UriKind.Absolute, out Uri result))
			{
				if ((!(result.Scheme == "https") || !(result.Host == "sokol.example")) && (!Program.ServerRunning || !(result.Scheme == "http") || !(result.Host == "127.0.0.1") || result.Port != 5090))
				{
					if (Program.Remote != null)
					{
						return Origin(u) == Origin(Program.Remote.Url);
					}
					return false;
				}
				return true;
			}
			return false;
		}
		return true;
	}

	private static void External(string u)
	{
		if (Uri.TryCreate(u, UriKind.Absolute, out Uri result) && result.Scheme == "https")
		{
			Program.Open(u);
		}
	}

	private void Full(bool on)
	{
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		if (on)
		{
			before = ((Form)this).WindowState;
			((Form)this).WindowState = (FormWindowState)0;
			((Form)this).FormBorderStyle = (FormBorderStyle)0;
			((Form)this).WindowState = (FormWindowState)2;
		}
		else
		{
			((Form)this).FormBorderStyle = (FormBorderStyle)4;
			((Form)this).WindowState = before;
		}
	}
}
