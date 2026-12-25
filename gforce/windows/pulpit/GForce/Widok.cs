using System;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace GForce;

public abstract class Widok : Grid
{
	protected static Sztab S => Okno.Ja.Sztab;

	protected static Dane D => Sztab.D;

	public abstract void Odswiez();

	public virtual void Pokazano()
	{
	}

	public virtual void Ukryto()
	{
	}

	protected static async Task Rob(Func<Task> f, string ok = null)
	{
		try
		{
			await f();
			if (ok != null)
			{
				Okno.Ja.Komunikat(ok);
			}
		}
		catch (BladApi bladApi)
		{
			Okno.Ja.Komunikat(bladApi.Message, blad: true);
			if (bladApi.Kod == 409)
			{
				await Okno.Ja.Sztab.Pobierz(pelne: true);
			}
		}
	}

	protected static Task Api(string p, object d)
	{
		return Klient.Api(p, d).ContinueWith((Func<Task<JsonElement>, Task>)(async (Task<JsonElement> t) =>
		{
			await t;
			if (Okno.Ja.Sztab != null)
			{
				await Okno.Ja.Sztab.Pobierz();
			}
		}), TaskScheduler.FromCurrentSynchronizationContext()).Unwrap();
	}
}
