using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Threading;

namespace Tabby.Dock;

public static class Todos
{
	private static readonly string FilePath = Path.Combine(DataFolder.Path, "todo.json");

	private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	private static readonly List<List<TodoItem>> History = new List<List<TodoItem>>();

	private static readonly string[] GroupOrder = new string[4] { "Overdue", "Today", "Upcoming", "Anytime" };

	private static DispatcherTimer? _clock;

	private static DateTime _lastDay = DateTime.Today;

	private static DateTime _stamp;

	private static HashSet<string> _known = new HashSet<string>();

	public static List<TodoItem> Items { get; private set; } = Load();

	public static int OpenCount => Enumerable.Count(Items, (TodoItem i) => !i.Done);

	public static bool CanUndo => History.Count > 0;

	public static IEnumerable<TodoItem> Open => (from i in Items
		where !i.Done
		orderby Array.IndexOf(GroupOrder, i.Group), (!i.Important) ? 1 : 0, i.Due?.Date ?? DateTime.MaxValue
		select i).ThenBy((TodoItem i) =>
	{
		DateTime? due = i.Due;
		if (due.HasValue)
		{
			DateTime valueOrDefault = due.GetValueOrDefault();
			if (i.HasTime)
			{
				return valueOrDefault.TimeOfDay;
			}
		}
		return TimeSpan.MaxValue;
	}).ThenBy((TodoItem i) => i.Rank).ThenByDescending((TodoItem i) => i.Created);

	public static IEnumerable<TodoItem> Finished => from i in Items
		where i.Done
		orderby i.DoneAt descending
		select i;

	public static bool Grouped => Items.Any((TodoItem i) => !i.Done && i.Due.HasValue);

	public static TodoItem? Next => Open.FirstOrDefault();

	public static event Action? Changed;

	public static TodoItem? Add(string raw, ICollection<string>? ignore = null)
	{
		TodoParsed todoParsed = TodoParse.Parse(raw, ignore);
		if (todoParsed.Text.Length == 0)
		{
			return null;
		}
		Snapshot();
		List<TodoItem> list = Items.Where((TodoItem i) => !i.Done).ToList();
		TodoItem todoItem = new TodoItem
		{
			Text = todoParsed.Text,
			Due = todoParsed.Due,
			HasTime = todoParsed.HasTime,
			Important = todoParsed.Important,
			Repeat = todoParsed.Repeat,
			Rank = ((list.Count != 0) ? (list.Min((TodoItem i) => i.Rank) - 1) : 0)
		};
		Items.Add(todoItem);
		Commit();
		return todoItem;
	}

	public static void Reorder(IReadOnlyList<TodoItem> block)
	{
		Snapshot();
		for (int i = 0; i < block.Count; i++)
		{
			block[i].Rank = i;
		}
		Commit();
	}

	public static void SetDone(TodoItem item, bool done)
	{
		Snapshot();
		item.Done = done;
		item.DoneAt = (done ? new DateTime?(DateTime.Now) : ((DateTime?)null));
		if (done)
		{
			string repeat = item.Repeat;
			if (repeat != null && item.NextId == null)
			{
				TodoItem todoItem = item.Copy();
				todoItem.Id = Guid.NewGuid().ToString("N");
				todoItem.Done = false;
				todoItem.DoneAt = null;
				todoItem.Reminded = false;
				todoItem.NextId = null;
				todoItem.Created = DateTime.Now;
				todoItem.Due = TodoParse.Next(item.Due ?? DateTime.Today, repeat, item.HasTime);
				item.NextId = todoItem.Id;
				Items.Add(todoItem);
				goto IL_0123;
			}
		}
		if (!done)
		{
			string id = item.NextId;
			if (id != null)
			{
				Items.RemoveAll((TodoItem i) => i.Id == id && !i.Done);
				item.NextId = null;
			}
		}
		goto IL_0123;
		IL_0123:
		Commit();
	}

	public static void Edit(TodoItem item, string raw)
	{
		TodoParsed todoParsed = TodoParse.Parse(raw);
		if (todoParsed.Text.Length != 0 && (!(todoParsed.Text == item.Text) || todoParsed.Any))
		{
			Snapshot();
			item.Text = todoParsed.Text;
			if (todoParsed.Due.HasValue)
			{
				item.Due = todoParsed.Due;
				item.HasTime = todoParsed.HasTime;
				item.Reminded = false;
			}
			if (todoParsed.Important)
			{
				item.Important = true;
			}
			if (todoParsed.Repeat != null)
			{
				item.Repeat = todoParsed.Repeat;
			}
			Commit();
		}
	}

	public static void ClearDate(TodoItem item)
	{
		Snapshot();
		item.Due = null;
		item.HasTime = false;
		item.Repeat = null;
		item.Reminded = false;
		Commit();
	}

	public static void SetImportant(TodoItem item, bool on)
	{
		Snapshot();
		item.Important = on;
		Commit();
	}

	public static void Remove(TodoItem item)
	{
		Snapshot();
		Items.Remove(item);
		Commit();
	}

	public static int ClearFinished()
	{
		int num = Enumerable.Count(Items, (TodoItem i) => i.Done);
		if (num == 0)
		{
			return 0;
		}
		Snapshot();
		Items.RemoveAll((TodoItem i) => i.Done);
		Commit();
		return num;
	}

	public static bool Undo()
	{
		if (History.Count == 0)
		{
			return false;
		}
		List<List<TodoItem>> history = History;
		Items = history[history.Count - 1];
		History.RemoveAt(History.Count - 1);
		Commit();
		return true;
	}

	public static void StartReminders()
	{
		if (_clock != null)
		{
			return;
		}
		bool flag = false;
		foreach (TodoItem item in Items.Where((TodoItem i) => !i.Done && !i.Reminded && i.HasTime && i.Due < DateTime.Now.AddHours(-6.0)))
		{
			item.Reminded = true;
			flag = true;
		}
		if (flag)
		{
			Save();
		}
		_clock = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(15L)
		};
		_clock.Tick += (object? _, EventArgs _) =>
		{
			Check();
		};
		_clock.Start();
		Check();
	}

	private static void Check()
	{
		if (Sync())
		{
			Changed?.Invoke();
		}
		DateTime now = DateTime.Now;
		List<TodoItem> list = Items.Where((TodoItem i) => !i.Done && !i.Reminded && i.HasTime && i.Due <= now).ToList();
		foreach (TodoItem item in list)
		{
			item.Reminded = true;
			Notify.Show(item.Text, (item.Important ? "Important · " : "") + "Due " + TodoParse.Describe(item.Due.Value, hasTime: true).Replace("Today, ", "now · "), "todo");
		}
		if (list.Count > 0)
		{
			Commit();
		}
		else if (DateTime.Today != _lastDay)
		{
			_lastDay = DateTime.Today;
			Changed?.Invoke();
		}
	}

	private static void Snapshot()
	{
		History.Add(Items.Select((TodoItem i) => i.Copy()).ToList());
		if (History.Count > 50)
		{
			History.RemoveAt(0);
		}
	}

	private static void Commit()
	{
		Save();
		Changed?.Invoke();
	}

	private static DateTime Stamp()
	{
		try
		{
			return File.Exists(FilePath) ? File.GetLastWriteTimeUtc(FilePath) : default(DateTime);
		}
		catch (Exception)
		{
			return default;
		}
	}

	private static List<TodoItem> Load()
	{
		List<TodoItem>? obj = Read() ?? new List<TodoItem>();
		_stamp = Stamp();
		_known = obj.Select((TodoItem i) => i.Id).ToHashSet();
		return obj;
	}

	private static List<TodoItem>? Read()
	{
		try
		{
			if (!File.Exists(FilePath))
			{
				return new List<TodoItem>();
			}
			return JsonSerializer.Deserialize<List<TodoItem>>(File.ReadAllText(FilePath), Json) ?? new List<TodoItem>();
		}
		catch (Exception)
		{
			try
			{
				File.Copy(FilePath, FilePath + ".broken", overwrite: true);
			}
			catch (Exception)
			{
			}
			return null;
		}
	}

	private static bool Sync()
	{
		if (Stamp() == _stamp)
		{
			return false;
		}
		List<TodoItem> list = Read();
		if (list == null)
		{
			return false;
		}
		Items = list;
		_stamp = Stamp();
		_known = list.Select((TodoItem i) => i.Id).ToHashSet();
		History.Clear();
		return true;
	}

	private static void Save()
	{
		try
		{
			if (Stamp() != _stamp)
			{
				List<TodoItem> list = Read();
				if (list != null)
				{
					foreach (TodoItem d in list)
					{
						if (!_known.Contains(d.Id) && !Items.Any((TodoItem i) => i.Id == d.Id))
						{
							Items.Add(d);
						}
					}
				}
			}
			Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
			List<TodoItem> list2 = Read();
			if (list2 != null && list2.Count - Items.Count >= 2)
			{
				File.Copy(FilePath, FilePath + ".last", overwrite: true);
			}
			string text = FilePath + ".tmp";
			File.WriteAllText(text, JsonSerializer.Serialize(Items, Json));
			File.Move(text, FilePath, overwrite: true);
			_stamp = Stamp();
			_known = Items.Select((TodoItem i) => i.Id).ToHashSet();
		}
		catch (Exception)
		{
		}
	}
}
