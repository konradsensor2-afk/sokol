using System;

namespace GForce.Usluga;

public sealed class Blad : Exception
{
	private readonly int kod;

	private readonly object extra;

	public int Kod => kod;

	public object Extra => extra;

	public Blad(int kod, string tekst, object extra = null)
		: base(tekst)
	{
		this.kod = kod;
		this.extra = extra;
	}
}
