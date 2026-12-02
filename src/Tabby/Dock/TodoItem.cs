using System;

namespace Tabby.Dock;

public sealed class TodoItem
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string Text { get; set; } = "";

	public bool Done { get; set; }

	public int Rank { get; set; }

	public DateTime Created { get; set; } = DateTime.Now;

	public DateTime? DoneAt { get; set; }

	public DateTime? Due { get; set; }

	public bool HasTime { get; set; }

	public bool Important { get; set; }

	public string? Repeat { get; set; }

	public bool Reminded { get; set; }

	public string? NextId { get; set; }

	public string Group
	{
		get
		{
			DateTime? due = Due;
			if (due.HasValue)
			{
				DateTime valueOrDefault = due.GetValueOrDefault();
				if (!(valueOrDefault.Date < DateTime.Today))
				{
					if (!(valueOrDefault.Date == DateTime.Today))
					{
						return "Upcoming";
					}
					return "Today";
				}
				return "Overdue";
			}
			return "Anytime";
		}
	}

	public bool Late
	{
		get
		{
			if (!Done)
			{
				DateTime? due = Due;
				if (due.HasValue)
				{
					DateTime valueOrDefault = due.GetValueOrDefault();
					if (!HasTime)
					{
						return valueOrDefault.Date < DateTime.Today;
					}
					return valueOrDefault < DateTime.Now;
				}
			}
			return false;
		}
	}

	public TodoItem Copy()
	{
		return (TodoItem)MemberwiseClone();
	}
}
