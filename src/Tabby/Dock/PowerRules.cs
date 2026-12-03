using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class PowerRule
{
	public string Name { get; set; } = "";

	public string Process { get; set; } = "";

	public string OnOpen { get; set; } = "Turbo";

	public string OnClose { get; set; } = "Balanced";

	public bool Enabled { get; set; } = true;
}

public sealed record AppCandidate(string Name, string Process, bool Running);

internal static class PowerRules
{
	private static readonly HashSet<string> SystemNoise = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"Idle", "System", "Registry", "smss", "csrss", "wininit", "services", "lsass", "lsaiso",
		"svchost", "fontdrvhost", "winlogon", "dwm", "conhost", "sihost", "taskhostw", "ctfmon",
		"RuntimeBroker", "dllhost", "spoolsv", "WmiPrvSE", "SearchIndexer", "SearchHost",
		"ShellExperienceHost", "StartMenuExperienceHost", "TextInputHost", "LockApp", "Widgets",
		"audiodg", "dasHost", "Memory Compression", "SecurityHealthService", "MsMpEng",
		"NisSrv", "Tabby.Dock", "powershell", "pwsh", "cmd", "explorer"
	};

	private static DockSettings? _settings;

	private static DispatcherTimer? _timer;

	private static readonly List<PowerRule> _active = new List<PowerRule>();

	private static bool _primed;

	private static int _polling;

	public static event Action? Changed;

	public static List<PowerRule> Defaults()
	{
		return new List<PowerRule>
		{
			new PowerRule
			{
				Name = "VALORANT",
				Process = "VALORANT-Win64-Shipping",
				OnOpen = "Turbo",
				OnClose = "Balanced",
				Enabled = true
			},
			new PowerRule
			{
				Name = "GTA V",
				Process = "GTA5",
				OnOpen = "Turbo",
				OnClose = "Balanced",
				Enabled = true
			}
		};
	}

	public static string NormalizeProcess(string? raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
		{
			return "";
		}
		string trimmed = raw.Trim().Trim('"');
		if (trimmed.Contains('\\') || trimmed.Contains('/'))
		{
			trimmed = Path.GetFileNameWithoutExtension(trimmed);
		}
		else if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
		{
			trimmed = trimmed.Substring(0, trimmed.Length - 4);
		}
		return trimmed.Trim();
	}

	public static void Start(DockSettings s)
	{
		_settings = s;
		_primed = false;
		_active.Clear();
		if (_timer == null)
		{
			_timer = new DispatcherTimer(DispatcherPriority.Background)
			{
				Interval = TimeSpan.FromSeconds(2L)
			};
			_timer.Tick += (_, _) =>
			{
				Poll();
			};
		}
		_timer.Start();
		Poll();
	}

	public static void Stop()
	{
		_timer?.Stop();
		_active.Clear();
		_primed = false;
		_settings = null;
	}

	public static void Sync()
	{
		if (_settings == null)
		{
			return;
		}
		if (!_settings.PowerRulesEnabled)
		{
			if (_active.Count > 0)
			{
				string? restore = _active[^1].OnClose;
				_active.Clear();
				if (!string.IsNullOrWhiteSpace(restore))
				{
					PowerMode.Set(restore);
				}
				Changed?.Invoke();
			}
			return;
		}
		Poll();
	}

	private static async void Poll()
	{
		DockSettings? s = _settings;
		if (s == null || Interlocked.CompareExchange(ref _polling, 1, 0) != 0)
		{
			return;
		}
		try
		{
			HashSet<string> running = await Task.Run(ReadRunningProcesses).ConfigureAwait(false);
			Dispatcher? disp = Application.Current?.Dispatcher;
			if (disp != null)
			{
				_ = disp.BeginInvoke(() => Evaluate(s, running));
			}
		}
		catch (Exception)
		{
		}
		finally
		{
			Interlocked.Exchange(ref _polling, 0);
		}
	}

	private static HashSet<string> ReadRunningProcesses()
	{
		HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		Process[] procs = Process.GetProcesses();
		for (int i = 0; i < procs.Length; i++)
		{
			Process p = procs[i];
			try
			{
				string name = p.ProcessName;
				if (!string.IsNullOrWhiteSpace(name))
				{
					names.Add(name);
				}
			}
			catch (Exception)
			{
			}
			finally
			{
				p.Dispose();
			}
		}
		return names;
	}

	private static void Evaluate(DockSettings s, HashSet<string> running)
	{
		if (_settings != s)
		{
			return;
		}
		if (!s.PowerRulesEnabled)
		{
			if (_active.Count > 0)
			{
				string? fallback = _active[^1].OnClose;
				_active.Clear();
				PowerMode.Set(fallback);
				Changed?.Invoke();
			}
			_primed = true;
			return;
		}
		List<PowerRule> rules = (s.PowerRules ?? new List<PowerRule>()).Where(r => r.Enabled && !string.IsNullOrWhiteSpace(NormalizeProcess(r.Process))).ToList();
		List<PowerRule> matched = rules.Where(r => Matches(r.Process, running)).ToList();
		if (!_primed)
		{
			_primed = true;
			_active.Clear();
			_active.AddRange(matched);
			if (matched.Count > 0)
			{
				PowerMode.Set(matched[^1].OnOpen);
				Changed?.Invoke();
			}
			return;
		}
		List<PowerRule> closed = _active.Where(a => !matched.Any(m => SameRule(a, m))).ToList();
		List<PowerRule> opened = matched.Where(m => !_active.Any(a => SameRule(a, m))).ToList();
		if (closed.Count == 0 && opened.Count == 0)
		{
			return;
		}
		_active.RemoveAll(a => closed.Any(c => SameRule(a, c)));
		_active.AddRange(opened);
		if (opened.Count > 0)
		{
			PowerMode.Set(opened[^1].OnOpen);
		}
		else if (_active.Count > 0)
		{
			PowerMode.Set(_active[^1].OnOpen);
		}
		else if (closed.Count > 0)
		{
			PowerMode.Set(closed[^1].OnClose);
		}
		Changed?.Invoke();
	}

	private static bool SameRule(PowerRule a, PowerRule b)
	{
		return string.Equals(NormalizeProcess(a.Process), NormalizeProcess(b.Process), StringComparison.OrdinalIgnoreCase);
	}

	private static bool Matches(string ruleProcess, HashSet<string> running)
	{
		string norm = NormalizeProcess(ruleProcess);
		if (norm.Length == 0)
		{
			return false;
		}
		if (running.Contains(norm))
		{
			return true;
		}
		if (string.Equals(norm, "VALORANT", StringComparison.OrdinalIgnoreCase) && running.Contains("VALORANT-Win64-Shipping"))
		{
			return true;
		}
		if (string.Equals(norm, "VALORANT-Win64-Shipping", StringComparison.OrdinalIgnoreCase) && running.Contains("VALORANT"))
		{
			return true;
		}
		if (string.Equals(norm, "GTA5", StringComparison.OrdinalIgnoreCase) && running.Contains("GTA5_Enhanced"))
		{
			return true;
		}
		if (string.Equals(norm, "GTA5_Enhanced", StringComparison.OrdinalIgnoreCase) && running.Contains("GTA5"))
		{
			return true;
		}
		return false;
	}

	public static async Task<List<AppCandidate>> CandidatesAsync()
	{
		Dictionary<string, AppCandidate> map = new Dictionary<string, AppCandidate>(StringComparer.OrdinalIgnoreCase);
		IReadOnlyList<WindowInfo>? windows = DockWindow.Current?.AllWindows;
		if (windows != null)
		{
			foreach (WindowInfo w in windows)
			{
				if (w.Path == null || !w.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || w.Path.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				string proc = NormalizeProcess(w.Path);
				if (proc.Length > 0 && !SystemNoise.Contains(proc) && !map.ContainsKey(proc))
				{
					string name = AppsIsland.ProgramName(w.Path);
					if (string.IsNullOrWhiteSpace(name))
					{
						name = proc;
					}
					map[proc] = new AppCandidate(name, proc, Running: true);
				}
			}
		}
		HashSet<string> running = await Task.Run(ReadRunningProcesses).ConfigureAwait(false);
		foreach (string proc in running.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
		{
			if (!SystemNoise.Contains(proc) && !map.ContainsKey(proc))
			{
				map[proc] = new AppCandidate(proc, proc, Running: true);
			}
		}
		try
		{
			IReadOnlyList<AppItem> catalog = await AppCatalog.GetAsync().ConfigureAwait(false);
			foreach (AppItem item in catalog)
			{
				string path = item.Path ?? item.Launch;
				if (!string.IsNullOrWhiteSpace(path) && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
				{
					string proc = NormalizeProcess(path);
					if (proc.Length > 0 && !SystemNoise.Contains(proc) && !map.ContainsKey(proc))
					{
						string name = string.IsNullOrWhiteSpace(item.Name) ? proc : item.Name;
						map[proc] = new AppCandidate(name, proc, Running: running.Contains(proc));
					}
				}
			}
		}
		catch (Exception)
		{
		}
		return map.Values
			.OrderByDescending(c => c.Running)
			.ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
			.ToList();
	}
}
