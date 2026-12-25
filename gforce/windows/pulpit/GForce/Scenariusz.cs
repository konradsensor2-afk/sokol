using System.Collections.Generic;

namespace GForce;

public sealed record Scenariusz(string Id, string Tytul, string Kryptonim, string Podtytul, string Ikona, int Limit, int Promien, string Ludzie, string Trudnosc, string Fabula, string Przygotowanie, Dictionary<string, string> Rozkaz, (string t, int p)[] Zadania, (int m, string t, bool f)[] Wydarzenia, (string r, string n, int x, int y)[] Punkty, (string n, string r, int[] k)[] Obszary);
