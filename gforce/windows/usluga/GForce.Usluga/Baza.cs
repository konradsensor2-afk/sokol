using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace GForce.Usluga;

public sealed class Baza : IDisposable
{
	private const string L = "sqlite3";

	private const int ROW = 100;

	private const int DONE = 101;

	private static readonly nint Kopiuj;

	private nint db;

	private readonly object brama = new object();

	private int glebokosc;

	public static string Wersja => Marshal.PtrToStringUTF8(sqlite3_libversion());

	public string Plik { get; }

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_open_v2(byte[] f, out nint db, int flags, nint vfs);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_close_v2(nint db);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_prepare_v2(nint db, byte[] sql, int n, out nint st, out nint tail);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_step(nint st);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_finalize(nint st);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern nint sqlite3_errmsg(nint db);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_changes(nint db);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_busy_timeout(nint db, int ms);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_bind_int64(nint st, int i, long v);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_bind_double(nint st, int i, double v);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_bind_null(nint st, int i);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_bind_text(nint st, int i, byte[] v, int n, nint free);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_bind_blob(nint st, int i, byte[] v, int n, nint free);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_column_count(nint st);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern nint sqlite3_column_name(nint st, int i);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_column_type(nint st, int i);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern long sqlite3_column_int64(nint st, int i);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern double sqlite3_column_double(nint st, int i);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern nint sqlite3_column_text(nint st, int i);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern nint sqlite3_column_blob(nint st, int i);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern int sqlite3_column_bytes(nint st, int i);

	[DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl)]
	private static extern nint sqlite3_libversion();

	static Baza()
	{
		Kopiuj = new IntPtr(-1);
		NativeLibrary.SetDllImportResolver(typeof(Baza).Assembly, (string n, Assembly a, DllImportSearchPath? p) => (n == "sqlite3" && !OperatingSystem.IsWindows()) ? NativeLibrary.Load("libsqlite3.so.0") : IntPtr.Zero);
	}

	public Baza(string plik)
	{
		Plik = plik;
		if (sqlite3_open_v2(Z(plik), out db, 65542, IntPtr.Zero) != 0)
		{
			string text = Blad();
			sqlite3_close_v2(db);
			throw new IOException("Nie można otworzyć bazy: " + text);
		}
		sqlite3_busy_timeout(db, 5000);
		Q("PRAGMA journal_mode=WAL");
		W("PRAGMA synchronous=FULL");
		W("PRAGMA foreign_keys=ON");
		W("PRAGMA secure_delete=ON");
	}

	private static byte[] Z(string s)
	{
		return Encoding.UTF8.GetBytes(s + "\0");
	}

	private string Blad()
	{
		return Marshal.PtrToStringUTF8(sqlite3_errmsg(db));
	}

	private nint Przygotuj(string sql, object[] a)
	{
		if (sqlite3_prepare_v2(db, Z(sql), -1, out var st, out var _) != 0)
		{
			throw new InvalidOperationException(Blad() + " | " + sql);
		}
		for (int i = 0; i < a.Length; i++)
		{
			object obj = a[i];
			if (obj != null)
			{
				if (!(obj is string s))
				{
					if (!(obj is byte[] array))
					{
						if (!(obj is bool flag))
						{
							if (!(obj is double v))
							{
								if (!(obj is int num))
								{
									if (!(obj is long v2))
									{
										throw new ArgumentException("typ " + a[i].GetType());
									}
									sqlite3_bind_int64(st, i + 1, v2);
								}
								else
								{
									sqlite3_bind_int64(st, i + 1, num);
								}
							}
							else
							{
								sqlite3_bind_double(st, i + 1, v);
							}
						}
						else
						{
							sqlite3_bind_int64(st, i + 1, flag ? 1 : 0);
						}
					}
					else
					{
						sqlite3_bind_blob(st, i + 1, array, array.Length, Kopiuj);
					}
				}
				else
				{
					sqlite3_bind_text(st, i + 1, Encoding.UTF8.GetBytes(s), Encoding.UTF8.GetByteCount(s), Kopiuj);
				}
			}
			else
			{
				sqlite3_bind_null(st, i + 1);
			}
		}
		return st;
	}

	public List<Wiersz> Q(string sql, params object[] a)
	{
		lock (brama)
		{
			nint st = Przygotuj(sql, a);
			List<Wiersz> list = new List<Wiersz>();
			try
			{
				int num = sqlite3_column_count(st);
				int num2;
				while ((num2 = sqlite3_step(st)) == 100)
				{
					Wiersz wiersz = new Wiersz();
					for (int i = 0; i < num; i++)
					{
						Wiersz wiersz2 = wiersz;
						string? text = Marshal.PtrToStringUTF8(sqlite3_column_name(st, i));
						Wiersz wiersz3 = wiersz2;
						string key = text;
						wiersz3[key] = sqlite3_column_type(st, i) switch
						{
							1 => (object)sqlite3_column_int64(st, i), 
							2 => sqlite3_column_double(st, i), 
							3 => Marshal.PtrToStringUTF8(sqlite3_column_text(st, i), sqlite3_column_bytes(st, i)), 
							4 => Bajty(sqlite3_column_blob(st, i), sqlite3_column_bytes(st, i)), 
							_ => null, 
						};
					}
					list.Add(wiersz);
				}
				if (num2 != 101)
				{
					throw new InvalidOperationException(Blad());
				}
				return list;
			}
			finally
			{
				sqlite3_finalize(st);
			}
		}
	}

	private static byte[] Bajty(nint p, int n)
	{
		byte[] array = new byte[n];
		if (n > 0)
		{
			Marshal.Copy(p, array, 0, n);
		}
		return array;
	}

	public Wiersz Jeden(string sql, params object[] a)
	{
		return Q(sql, a).FirstOrDefault();
	}

	public int W(string sql, params object[] a)
	{
		lock (brama)
		{
			Q(sql, a);
			return sqlite3_changes(db);
		}
	}

	public T Tx<T>(Func<T> f)
	{
		lock (brama)
		{
			if (glebokosc > 0)
			{
				return f();
			}
			W("BEGIN IMMEDIATE");
			glebokosc++;
			try
			{
				T result = f();
				W("COMMIT");
				return result;
			}
			catch
			{
				try
				{
					W("ROLLBACK");
				}
				catch
				{
				}
				throw;
			}
			finally
			{
				glebokosc--;
			}
		}
	}

	public void Zastap(string plik)
	{
		lock (brama)
		{
			W("ATTACH DATABASE ? AS inna", plik);
			try
			{
				Tx(() =>
				{
					W("PRAGMA defer_foreign_keys=ON");
					foreach (string item in from x in Q("SELECT name FROM main.sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'")
						select x.S("name"))
					{
						string value = string.Join(",", from x in Q("PRAGMA main.table_info(" + item + ")")
							select x.S("name"));
						W("DELETE FROM main." + item);
						W($"INSERT INTO main.{item}({value}) SELECT {value} FROM inna.{item}");
					}
					return 0;
				});
			}
			finally
			{
				W("DETACH DATABASE inna");
			}
		}
	}

	public void Kopia(string cel)
	{
		if (File.Exists(cel))
		{
			File.Delete(cel);
		}
		W("VACUUM INTO ?", cel);
	}

	public void Dispose()
	{
		lock (brama)
		{
			if (db != IntPtr.Zero)
			{
				try
				{
					Q("PRAGMA wal_checkpoint(TRUNCATE)");
				}
				catch
				{
				}
				sqlite3_close_v2(db);
				db = IntPtr.Zero;
			}
		}
	}
}
