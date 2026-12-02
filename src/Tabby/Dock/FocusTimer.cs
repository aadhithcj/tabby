using System;
using System.Windows.Threading;

namespace Tabby.Dock;

public static class FocusTimer
{
	private static DockSettings? _s;

	private static readonly DispatcherTimer Clock = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(1L)
	};

	private static DateTime _ends;

	private static TimeSpan _pausedLeft;

	public static string Phase { get; private set; } = "";

	public static bool Paused { get; private set; }

	public static string Task { get; private set; } = "";

	public static TimeSpan Length { get; private set; }

	public static bool Active => Phase.Length > 0;

	public static TimeSpan Left
	{
		get
		{
			if (Active)
			{
				if (!Paused)
				{
					return Max(TimeSpan.Zero, _ends - DateTime.Now);
				}
				return _pausedLeft;
			}
			return TimeSpan.FromMinutes(Minutes);
		}
	}

	public static double Progress
	{
		get
		{
			if (Active && !(Length <= TimeSpan.Zero))
			{
				return Math.Clamp(1.0 - Left / Length, 0.0, 1.0);
			}
			return 0.0;
		}
	}

	public static int Minutes => Math.Clamp(_s?.FocusMinutes ?? 25, 1, 180);

	public static int BreakMinutes => Math.Clamp(_s?.BreakMinutes ?? 5, 1, 60);

	public static int DoneToday
	{
		get
		{
			if (_s == null)
			{
				return 0;
			}
			if (_s.FocusDay != DateTime.Today.ToString("yyyy-MM-dd"))
			{
				return 0;
			}
			return _s.FocusDoneToday;
		}
	}

	public static event Action? Changed;

	public static event Action? Tick;

	public static void Restore(DockSettings s)
	{
		_s = s;
		Clock.Tick -= OnTick;
		Clock.Tick += OnTick;
		string focusPhase = s.FocusPhase;
		if ((focusPhase == "focus" || focusPhase == "break") ? true : false)
		{
			Phase = s.FocusPhase;
			Task = s.FocusTask;
			Length = TimeSpan.FromSeconds((s.FocusLength > 0.0) ? s.FocusLength : ((double)(Minutes * 60)));
			if (!s.FocusEnds.HasValue)
			{
				Paused = true;
				_pausedLeft = TimeSpan.FromSeconds(Math.Max(1.0, s.FocusPausedLeft));
			}
			else if (s.FocusEnds > DateTime.Now)
			{
				_ends = s.FocusEnds.Value;
				Clock.Start();
			}
			else
			{
				Phase = "";
				Save();
			}
		}
	}

	public static void Start(string? task = null)
	{
		Begin("focus", TimeSpan.FromMinutes(Minutes));
		Task = task ?? ((Phase == "focus") ? Task : "");
		Save();
		Changed?.Invoke();
	}

	public static void StartBreak()
	{
		Begin("break", TimeSpan.FromMinutes(BreakMinutes));
		Save();
		Changed?.Invoke();
	}

	private static void Begin(string phase, TimeSpan length)
	{
		Phase = phase;
		Paused = false;
		Length = length;
		_ends = DateTime.Now + length;
		Clock.Stop();
		Clock.Start();
	}

	public static void Pause()
	{
		if (Active && !Paused)
		{
			_pausedLeft = Left;
			Paused = true;
			Clock.Stop();
			Save();
			Changed?.Invoke();
		}
	}

	public static void Resume()
	{
		if (Active && Paused)
		{
			_ends = DateTime.Now + _pausedLeft;
			Paused = false;
			Clock.Start();
			Save();
			Changed?.Invoke();
		}
	}

	public static void Stop()
	{
		Phase = "";
		Paused = false;
		Task = "";
		Clock.Stop();
		Save();
		Changed?.Invoke();
	}

	public static void SetTask(string task)
	{
		Task = task;
		Save();
		Changed?.Invoke();
	}

	private static void OnTick(object? sender, EventArgs e)
	{
		if (!Active || Paused)
		{
			return;
		}
		if (Left > TimeSpan.Zero)
		{
			Tick?.Invoke();
		}
		else if (Phase == "focus")
		{
			if (_s != null)
			{
				string text = DateTime.Today.ToString("yyyy-MM-dd");
				if (_s.FocusDay != text)
				{
					_s.FocusDay = text;
					_s.FocusDoneToday = 0;
				}
				_s.FocusDoneToday++;
			}
			Notify.Show("Focus session done", $"{((Task.Length > 0) ? (Task + " · ") : "")}Take a {BreakMinutes}-minute break.", "focus");
			StartBreak();
		}
		else
		{
			Notify.Show("Break's over", "Ready for another round? Click the timer on the dock.", "focus");
			Stop();
		}
	}

	private static void Save()
	{
		if (_s != null)
		{
			_s.FocusPhase = Phase;
			_s.FocusTask = Task;
			_s.FocusLength = Length.TotalSeconds;
			_s.FocusEnds = ((Active && !Paused) ? new DateTime?(_ends) : ((DateTime?)null));
			_s.FocusPausedLeft = (Paused ? _pausedLeft.TotalSeconds : 0.0);
			_s.Save();
		}
	}

	private static TimeSpan Max(TimeSpan a, TimeSpan b)
	{
		if (!(a > b))
		{
			return b;
		}
		return a;
	}

	public static string Format(TimeSpan t)
	{
		int num = (int)Math.Ceiling(t.TotalSeconds);
		if (num >= 3600)
		{
			return $"{num / 3600}:{num / 60 % 60:00}:{num % 60:00}";
		}
		return $"{num / 60}:{num % 60:00}";
	}
}
