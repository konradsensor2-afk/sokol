namespace GForce.Usluga;

public sealed record Kto(string Id, string Sztab, string Rola, string Nazwa, string Sesja, string Urzadzenie, string Jednostka, bool Super)
{
	public bool Admin => Rola == "administrator";

	public bool Dowodzi
	{
		get
		{
			string rola = Rola;
			if (rola == "administrator" || rola == "dowodca")
			{
				return true;
			}
			return false;
		}
	}
}
