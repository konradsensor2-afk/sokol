using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace GForce;

public class Dane
{
	public List<TelD> telefony { get; set; } = new List<TelD>();

	public List<ZaprD> zaproszenia { get; set; } = new List<ZaprD>();

	public List<AlarmD> alarmy { get; set; } = new List<AlarmD>();

	public List<string> przeczytali { get; set; } = new List<string>();

	public List<SluzbaD> sluzby { get; set; } = new List<SluzbaD>();

	public List<ZglD> zgloszenia { get; set; } = new List<ZglD>();

	public List<ZrodloD> zrodla { get; set; } = new List<ZrodloD>();

	public long wersjapoz { get; set; }

	public List<string> serwery { get; set; }

	public string odcisk { get; set; }

	public bool tuserwer { get; set; }

	public MagSkrot magazyn { get; set; }

	public SerwerD serwer { get; set; }

	public List<LobD> lobby { get; set; } = new List<LobD>();

	public List<OglD> ogloszenia { get; set; } = new List<OglD>();

	public List<ScenW> scenariusze { get; set; } = new List<ScenW>();

	public bool bezzmian { get; set; }

	public long wersja { get; set; }

	public long czas { get; set; }

	public SztabD sztab { get; set; }

	public Osoba ja { get; set; }

	public List<Osoba> konta { get; set; }

	public List<UrzD> urzadzenia { get; set; }

	public List<Jednostka> jednostki { get; set; }

	public Operacja operacja { get; set; }

	public List<string> braki { get; set; }

	public List<PunktD> punkty { get; set; }

	public List<ObszarD> obszary { get; set; }

	public List<RozkazD> rozkazy { get; set; }

	public List<OdpD> odpowiedzi { get; set; }

	public List<WiadD> wiadomosci { get; set; }

	public List<MeldD> meldunki { get; set; }

	public List<WpisD> dziennik { get; set; }

	public List<HistD> historia { get; set; }

	public List<Operacja> archiwum { get; set; }

	public List<SztabD> sztaby { get; set; }

	public List<NadD> nadania { get; set; }

	[JsonIgnore]
	public bool Dowodzi => ja.rola != "uczestnik";

	[JsonIgnore]
	public bool Admin => ja.rola == "administrator";

	public Osoba O(string id)
	{
		return konta.Find((Osoba x) => x.id == id);
	}

	public Jednostka Je(string id)
	{
		if (id != null)
		{
			return jednostki.Find((Jednostka x) => x.id == id);
		}
		return null;
	}

	public string Adresat(string d)
	{
		object obj;
		if (!(d == "wszyscy"))
		{
			if (d == "sztab")
			{
				return "Sztab";
			}
			if (!d.StartsWith("j:"))
			{
				obj = O(d.Substring(2, d.Length - 2))?.Nazwa;
				if (obj == null)
				{
					return "osoba";
				}
			}
			else
			{
				obj = Je(d.Substring(2, d.Length - 2))?.nazwa;
				if (obj == null)
				{
					return "jednostka";
				}
			}
		}
		else
		{
			obj = "Wszyscy";
		}
		return (string)obj;
	}

	public (string opis, bool brak) Suma(Jednostka j)
	{
		int a = 0;
		int b = 0;
		HashSet<string> byl = new HashSet<string>();
		G(j);
		return (opis: $"{a}/{b}", brak: a < b);
		void G(Jednostka x)
		{
			if (!byl.Add(x.id))
			{
				return;
			}
			a += x.stan;
			b += x.etat;
			foreach (Jednostka item in jednostki.Where((Jednostka q) => q.nad == x.id))
			{
				G(item);
			}
		}
	}

	public IEnumerable<(Jednostka j, int p)> Drzewo()
	{
		HashSet<string> byl = new HashSet<string>();
		return G(null, 0);
		IEnumerable<(Jednostka, int)> G(string nad, int p)
		{
			foreach (Jednostka j in jednostki.Where((Jednostka x) => x.nad == nad || (nad == null && x.nad != null && Je(x.nad) == null)))
			{
				if (byl.Add(j.id))
				{
					yield return (j, p);
					foreach (var item in G(j.id, p + 1))
					{
						yield return item;
					}
				}
			}
		}
	}
}
