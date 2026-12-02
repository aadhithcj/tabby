using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.IO;
using System.Linq;
using System.Threading;

namespace Tabby.Dock;

public static class FileSearch
{
	private const string Connection = "Provider=Search.CollatorDSO;Extended Properties='Application=Windows';";

	private const int Asked = 200;

	private const int Kept = 40;

	private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);

	private static OleDbConnection? _db;

	private static long _retryAt;

	private static readonly HashSet<string> Skipped = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "AppData", "node_modules", "obj", "bin", "packages", "$Recycle.Bin", "__pycache__", "site-packages" };

	private static readonly string Profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

	private static string? _mine;

	private static long _mineAt;

	public static IReadOnlyList<FileHit>? Find(string query, bool everywhere, CancellationToken token, bool contents = false)
	{
		List<string> list = Words(query);
		if (list.Count == 0)
		{
			return Array.Empty<FileHit>();
		}
		if (Environment.TickCount64 < _retryAt)
		{
			return null;
		}
		Gate.Wait(token);
		try
		{
			token.ThrowIfCancellationRequested();
			try
			{
				return Run(list, everywhere, contains: true, token, contents);
			}
			catch (OleDbException) when (((Func<bool>)delegate
			{
				// Could not convert BlockContainer to single expression
				OleDbConnection? db = _db;
				return db != null && db.State == ConnectionState.Open;
			}).Invoke())
			{
				return Run(list, everywhere, contains: false, token);
			}
		}
		catch (OperationCanceledException)
		{
			throw;
		}
		catch (Exception ex3)
		{
			App.Log(ex3);
			Close();
			_retryAt = Environment.TickCount64 + 15000;
			return null;
		}
		finally
		{
			Gate.Release();
		}
	}

	private static List<FileHit> Run(List<string> words, bool everywhere, bool contains, CancellationToken token, bool inside = false)
	{
		if (_db == null || _db.State != ConnectionState.Open)
		{
			Close();
			_db = new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';");
			_db.Open();
		}
		string value = (inside ? ("CONTAINS(*, '" + string.Join(" AND ", words.Select((string w) => "\"" + w + "*\"")) + "')") : string.Join(" AND ", words.Select((string w) => (!contains) ? ("System.FileName LIKE '%" + w + "%'") : ("CONTAINS(System.FileName, '\"" + w + "*\"')"))));
		string cmdText = $"SELECT TOP {200} System.ItemUrl, System.FileName, System.ItemType, System.DateModified FROM SystemIndex WHERE {value}{Scope(everywhere)}{" AND NOT CONTAINS(System.ItemFolderPathDisplay, '\"node_modules\" OR \"obj\" OR \"bin\" OR \"AppData\" OR \"__pycache__\" OR \"site-packages\"')"} ORDER BY {(inside ? "System.Search.Rank DESC" : "System.DateModified DESC")}";
		OleDbCommand command = new OleDbCommand(cmdText, _db)
		{
			CommandTimeout = 3
		};
		try
		{
			using (token.Register(() =>
			{
				try
				{
					command.Cancel();
				}
				catch (Exception)
				{
				}
			}))
			{
				using OleDbDataReader oleDbDataReader = command.ExecuteReader();
				List<FileHit> list = new List<FileHit>(40);
				while (oleDbDataReader.Read() && list.Count < 40)
				{
					if (oleDbDataReader.GetValue(0) is string text && text.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
					{
						string text2 = text.Substring(5).Replace('/', '\\');
						if (text2.Length >= 3 && !Hidden(text2))
						{
							string name = ((oleDbDataReader.GetValue(1) is string { Length: >0 } text3) ? text3 : Path.GetFileName(text2));
							bool folder = string.Equals(oleDbDataReader.GetValue(2) as string, "Directory", StringComparison.OrdinalIgnoreCase);
							DateTime modified = ((oleDbDataReader.GetValue(3) is DateTime value2) ? DateTime.SpecifyKind(value2, DateTimeKind.Utc).ToLocalTime() : DateTime.MinValue);
							list.Add(new FileHit(text2, name, folder, modified));
						}
					}
				}
				return list;
			}
		}
		finally
		{
			if (command != null)
			{
				((IDisposable)command).Dispose();
			}
		}
	}

	private static string Scope(bool everywhere)
	{
		if (everywhere)
		{
			return " AND NOT SCOPE='" + Url(Path.Combine(Profile, "AppData")) + "'";
		}
		if (_mine != null && Environment.TickCount64 - _mineAt < 600000)
		{
			return _mine;
		}
		List<string> list = new List<string>();
		try
		{
			foreach (DirectoryInfo item in new DirectoryInfo(Profile).EnumerateDirectories())
			{
				if (item.Name != "AppData" && !item.Name.StartsWith('.') && (item.Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) == 0)
				{
					list.Add("SCOPE='" + Url(item.FullName) + "'");
				}
			}
		}
		catch (Exception)
		{
		}
		_mine = ((list.Count == 0) ? (" AND SCOPE='" + Url(Profile) + "'") : (" AND (" + string.Join(" OR ", list) + ")"));
		_mineAt = Environment.TickCount64;
		return _mine;
		static string Url(string p)
		{
			return "file:" + p.Replace('\\', '/').Replace("'", "''");
		}
	}

	private static bool Hidden(string path)
	{
		foreach (string item in path.Split('\\', StringSplitOptions.RemoveEmptyEntries).Skip(1))
		{
			if (item.StartsWith('.') || Skipped.Contains(item))
			{
				return true;
			}
		}
		return false;
	}

	private static List<string> Words(string query)
	{
		List<string> list = new List<string>();
		string[] array = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
		for (int i = 0; i < array.Length; i++)
		{
			string text = new string(array[i].Where((char c) =>
			{
				bool flag = char.IsLetterOrDigit(c);
				if (!flag)
				{
					bool flag2 = ((c == '-' || c == '.' || c == '_') ? true : false);
					flag = flag2;
				}
				return flag;
			}).ToArray());
			text = text.Trim(new char[3] { '.', '-', '_' });
			if (text.Length > 0)
			{
				list.Add(text);
			}
			if (list.Count == 5)
			{
				break;
			}
		}
		return list;
	}

	private static void Close()
	{
		try
		{
			_db?.Dispose();
		}
		catch (Exception)
		{
		}
		_db = null;
	}

	public static bool Fits(string name, string query)
	{
		if (name.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		string[] parts = name.Split(new char[8] { ' ', '-', '.', '_', '(', ')', '[', ']' }, StringSplitOptions.RemoveEmptyEntries);
		return Words(query).All((string w) => parts.Any((string p) => p.StartsWith(w, StringComparison.OrdinalIgnoreCase)));
	}

	public static string Where(string path)
	{
		string text = Path.GetDirectoryName(path.TrimEnd('\\')) ?? path;
		string text2;
		if (text.StartsWith(Profile + "\\", StringComparison.OrdinalIgnoreCase))
		{
			text2 = text.Substring(Profile.Length + 1);
		}
		else
		{
			text2 = (string.Equals(text, Profile, StringComparison.OrdinalIgnoreCase) ? Path.GetFileName(Profile) : text);
		}
		string[] array = text2.Split('\\', StringSplitOptions.RemoveEmptyEntries);
		if (array.Length > 3)
		{
			return "… › " + string.Join(" › ", array[^3..]);
		}
		return string.Join(" › ", array);
	}
}
