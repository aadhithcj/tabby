using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Tabby.Dock;

public partial class App : Application
{
	private static Mutex? _single;

	private static DockSettings? _settings;

	private static bool _cleaned;

	public static bool TryMode { get; private set; }

	public const nint PinMessageId = 1447316304;

	public const nint QuitMessageId = 1447316305;

	public const nint LookMessageId = 1447316300;

	public const nint WhatsNewMessageId = 1447316311;

	protected override void OnStartup(StartupEventArgs e)
	{
		if (e.Args.Length == 2 && e.Args[0] == "--render-scenes")
		{
			RenderScenes(e.Args[1]);
			Shutdown();
			return;
		}
		string[] pins = ((e.Args.Length > 1 && e.Args[0] == "--pin") ? e.Args[1..] : Array.Empty<string>());
		bool flag = e.Args.Length == 1 && e.Args[0] == "--quit";
		bool flag2 = e.Args.Length == 1 && e.Args[0] == "--reload";
		bool flag3 = e.Args.Length == 1 && e.Args[0] == "--whats-new";
		bool flag4 = e.Args.Length == 1 && e.Args[0] == "--tour";
		TryMode = e.Args.Length == 1 && e.Args[0] == "--try";
		bool flag5 = e.Args.Length == 1;
		if (flag5)
		{
			string text = e.Args[0];
			bool flag6 = ((text == "--welcome" || text == "--welcome-pages") ? true : false);
			flag5 = flag6;
		}
		bool flag7 = flag5;
		bool flipPages = e.Args.Length == 1 && e.Args[0] == "--welcome-pages";
		string text2 = ((e.Args.Length == 2 && e.Args[0] == "--look") ? e.Args[1] : null);
		_single = new Mutex(initiallyOwned: true, TryMode ? "Tabby.Dock.Try" : "Tabby.Dock.SingleInstance", out var createdNew);
		if (!createdNew & flag2)
		{
			createdNew = WaitForOldDock();
		}
		if (flag)
		{
			if (!createdNew)
			{
				Send(1447316305, "quit");
			}
			Shutdown();
			return;
		}
		if (text2 != null)
		{
			if (!createdNew)
			{
				Send(1447316300, text2);
			}
			else
			{
				SetLookOffline(text2);
			}
			Shutdown();
			return;
		}
		if (!createdNew)
		{
			if (pins.Length != 0)
			{
				SendPins(pins);
			}
			if (flag3)
			{
				Send(1447316311, "show");
			}
			Shutdown();
			return;
		}
		try
		{
			Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal;
		}
		catch (Exception)
		{
		}
		DataFolder.Move();
		SettingsBackup.ApplyPending();
		base.OnStartup(e);
		Perf.WatchMemory();
		MemoryTrim.Start();
		DockSettings s = (_settings = DockSettings.Load());
		bool firstRun = s.FirstRun;
		if (!TryMode && s.FirstRun)
		{
			s.Pinned = DefaultPins();
			s.StartWithWindows = ReadInstallerAutoStart();
			s.FirstRun = false;
			s.Save();
		}
		if (!TryMode && !s.TaskbarPinsImported)
		{
			TaskbarPins.Import(s);
			s.TaskbarPinsImported = true;
			s.Save();
		}
		if (!TryMode)
		{
			TaskbarHider.Hide(s);
		}
		ThemeManager.Apply(s);
		Flyout.Gpu = s.GpuPanels;
		DispatcherUnhandledException += (object _, DispatcherUnhandledExceptionEventArgs a) =>
		{
			Log(a.Exception);
			a.Handled = true;
		};
		AppDomain.CurrentDomain.UnhandledException += (object _, UnhandledExceptionEventArgs a) =>
		{
			Log(a.ExceptionObject as Exception);
			Cleanup();
		};
		AppDomain.CurrentDomain.ProcessExit += (object? _, EventArgs _) =>
		{
			Cleanup();
		};
		List<Win32.Display> list = Win32.Displays();
		if (DockSettings.MigrateScreenKeys(s, list))
		{
			s.Save();
		}
		Win32.Display display = list.FirstOrDefault((Win32.Display d) => d.Primary) ?? Win32.DisplayOf(Win32.PrimaryMonitorHandle());
		new DockWindow(s, display, main: true).Show();
		if (list.Count > 1)
		{
			DockWindow.SyncScreens();
		}
		SystemEvents.DisplaySettingsChanged += (object? _, EventArgs _) =>
		{
			Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
			{
				DockWindow.SyncScreensSoon();
			}));
		};
		SystemEvents.PowerModeChanged += (object _, PowerModeChangedEventArgs a) =>
		{
			if (a.Mode == PowerModes.Resume)
			{
				Dispatcher.BeginInvoke((Action)(() =>
				{
					WinKey.Refresh();
					DockWindow.SyncScreensSoon(3000);
				}));
			}
		};
		s.StartAutoSave();
		SessionEnding += (object _, SessionEndingCancelEventArgs _) =>
		{
			s.SaveIfChanged();
		};
		Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
		{
			if (!TryMode)
			{
				WinKey.Set(s.WinKeyOpensV);
			}
			ClipboardHistory.Start();
			PowerRules.Start(s);
			Todos.StartReminders();
			WaterNudge.Start(s);
			FocusTimer.Restore(s);
			DockSettings.BackupAsync();
			if (SettingsBackup.Restored)
			{
				Notify.Show("Settings restored", "Your previous settings were kept as settings.json.before-restore.", "restore");
			}
			if (pins.Length != 0)
			{
				PinPaths(pins);
			}
		}));
		DispatcherTimer warm = new DispatcherTimer(DispatcherPriority.Background)
		{
			Interval = TimeSpan.FromMilliseconds(450L)
		};
		warm.Tick += (object? _, EventArgs _) =>
		{
			warm.Stop();
			Notifications.Warm();
			PrivacyWatch.Start();
			BluetoothBattery.Warm();
			WifiPanel.Warm(s.WifiScan);
			AppCatalog.GetAsync();
		};
		warm.Start();
		DispatcherTimer postBoot = new DispatcherTimer(DispatcherPriority.ApplicationIdle)
		{
			Interval = TimeSpan.FromMilliseconds(1100L)
		};
		postBoot.Tick += (object? _, EventArgs _) =>
		{
			postBoot.Stop();
			try
			{
				Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Normal;
			}
			catch (Exception)
			{
			}
			if (!TryMode)
			{
				RegisterLocation();
				RegisterApplicationRestart(null, 8);
				TaskbarGuard.Start();
			}
			Updater.Start(s);
			bool updateShown = Updater.ShowOnDock(s);
			Updater.Changed += () =>
			{
				if (Updater.ShowOnDock(s) != updateShown)
				{
					updateShown = !updateShown;
					DockWindow.RebuildAll();
				}
			};
			if (!TryMode)
			{
				if (TaskbarPins.FillAppIds(s))
				{
					s.Save();
				}
				TaskbarPins.ImportJumpPins(s);
				PinRepair.RepairAll(s);
				SystemState.RefreshStartWithWindows(s.StartWithWindows);
			}
			WarmPanels();
		};
		postBoot.Start();
		if (flag3)
		{
			Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, (Func<bool>)(() => WhatsNewWindow.Open()));
		}
		else
		{
			ReleaseNotes.ShowOnceAfterUpdate(s, firstRun);
		}
		if (firstRun | flag7)
		{
			DispatcherTimer hello = new DispatcherTimer
			{
				Interval = TimeSpan.FromSeconds(1.6)
			};
			hello.Tick += (object? _, EventArgs _) =>
			{
				hello.Stop();
				DockWindow current = DockWindow.Current;
				if (current != null)
				{
					WelcomeWindow.Open(current, flipPages);
				}
			};
			hello.Start();
		}
		else if (flag4 || (s.TourState == "later" && !flag3))
		{
			DispatcherTimer tour = new DispatcherTimer
			{
				Interval = TimeSpan.FromSeconds(6L)
			};
			tour.Tick += (object? _, EventArgs _) =>
			{
				tour.Stop();
				if (Flyout.Open == null)
				{
					Tour.Start();
				}
			};
			tour.Start();
		}
	}

	public static void WarmPanels()
	{
		DockWindow dock = DockWindow.Current;
		Queue<(string Key, Func<Flyout> Make)> queue;
		if (dock != null)
		{
			queue = new Queue<(string, Func<Flyout>)>(new _003C_003Ez__ReadOnlyArray<(string, Func<Flyout>)>(new (string, Func<Flyout>)[5]
			{
				("launcher", () => new LauncherPanel()),
				("tray", () => new TrayPanel()),
				("customize", () => new CustomizePanel(dock)),
				("todo", () => new TodoPanel()),
				("calendar", () => new CalendarPanel())
			}));
			dock.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Next));
		}
		void Next()
		{
			if (queue.Count != 0 && DockWindow.Current == dock)
			{
				var (key, create) = queue.Dequeue();
				try
				{
					Flyout.Warm(key, create);
				}
				catch (Exception ex)
				{
					Log(ex);
				}
				dock.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Next));
			}
		}
	}

	private static void RenderScenes(string folder)
	{
		Directory.CreateDirectory(folder);
		string[] names = Scenes.Names;
		foreach (string text in names)
		{
			Canvas canvas = Scenes.Draw(text);
			canvas.Measure(new Size(400.0, 300.0));
			canvas.Arrange(new Rect(0.0, 0.0, 400.0, 300.0));
			canvas.UpdateLayout();
			RenderTargetBitmap renderTargetBitmap = new RenderTargetBitmap(800, 600, 192.0, 192.0, PixelFormats.Pbgra32);
			renderTargetBitmap.Render(canvas);
			PngBitmapEncoder pngBitmapEncoder = new PngBitmapEncoder();
			pngBitmapEncoder.Frames.Add(BitmapFrame.Create(renderTargetBitmap));
			using FileStream stream = File.Create(Path.Combine(folder, text + ".png"));
			pngBitmapEncoder.Save(stream);
		}
	}

	public static void PinPaths(IEnumerable<string> paths)
	{
		foreach (string path in paths)
		{
			string fullPath;
			try
			{
				fullPath = Path.GetFullPath(path.Trim().Trim('"'));
			}
			catch (Exception)
			{
				continue;
			}
			if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
			{
				continue;
			}
			string text = Path.GetFileNameWithoutExtension(fullPath.TrimEnd('\\'));
			if (string.IsNullOrEmpty(text))
			{
				text = fullPath.TrimEnd('\\');
			}
			if (fullPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
			{
				try
				{
					string text2 = FileVersionInfo.GetVersionInfo(fullPath).FileDescription?.Trim();
					text = ((text2 != null && text2.Length > 0) ? text2 : text);
				}
				catch (Exception)
				{
				}
			}
			AppsIsland.Pin(new AppItem(text, fullPath, fullPath));
		}
	}

	public static void SetLook(string name)
	{
		DockSettings settings = _settings;
		if (settings != null && Looks.ApplyByName(settings, name))
		{
			settings.Save();
			ThemeManager.Apply(settings);
			DockWindow.RebuildAll();
			if (Flyout.Open is CustomizePanel customizePanel)
			{
				customizePanel.ShowCurrent();
			}
			Flyout.ForgetAllBut(Flyout.Open);
		}
	}

	private static void SetLookOffline(string name)
	{
		try
		{
			if (DockSettings.Exists)
			{
				DockSettings dockSettings = DockSettings.Load();
				if (!DockSettings.Unreadable && Looks.ApplyByName(dockSettings, name))
				{
					dockSettings.Save();
				}
			}
		}
		catch (Exception ex)
		{
			Log(ex);
		}
	}

	private static void SendPins(string[] pins)
	{
		Send(1447316304, string.Join('\n', pins));
	}

	private static void Send(nint id, string text, string title = "Tabby Dock")
	{
		for (int i = 0; i < 20; i++)
		{
			nint num = Win32.FindWindow(null, title);
			if (num != 0)
			{
				nint num2 = Marshal.StringToHGlobalUni(text);
				try
				{
					Win32.CopyData l = new Win32.CopyData
					{
						Id = id,
						Size = (text.Length + 1) * 2,
						Data = num2
					};
					Win32.SendMessage(num, 74, 0, ref l);
					break;
				}
				finally
				{
					Marshal.FreeHGlobal(num2);
				}
			}
			Thread.Sleep(150);
		}
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern int RegisterApplicationRestart(string? commandLine, int flags);

	private static void RegisterLocation()
	{
		string processPath = Environment.ProcessPath;
		if (processPath == null)
		{
			return;
		}
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Tabby\\Dock");
			registryKey.SetValue("Exe", processPath);
		}
		catch (Exception)
		{
		}
	}

	public static void Quit()
	{
		Cleanup();
		foreach (DockWindow item in DockWindow.All.ToList())
		{
			item.Close();
		}
		Application.Current.Shutdown();
	}

	private static bool WaitForOldDock()
	{
		try
		{
			return _single.WaitOne(TimeSpan.FromSeconds(8L));
		}
		catch (AbandonedMutexException)
		{
			return true;
		}
	}

	public static void Reload()
	{
		Reload(automatic: false);
	}

	public static void Reload(bool automatic)
	{
		string processPath = Environment.ProcessPath;
		if (processPath == null)
		{
			return;
		}
		_cleaned = true;
		_settings?.StopAutoSave();
		WinKey.Set(on: false);
		TrayHost.Stop();
		foreach (DockWindow item in DockWindow.All.ToList())
		{
			item.HandOver();
		}
		try
		{
			_single?.ReleaseMutex();
		}
		catch (ApplicationException)
		{
		}
		_single?.Dispose();
		_single = null;
		ProcessStartInfo processStartInfo = new ProcessStartInfo(processPath, "--reload")
		{
			UseShellExecute = false
		};
		if (automatic)
		{
			processStartInfo.Environment["TABBY_LAST_RESORT"] = "1";
		}
		try
		{
			Process.Start(processStartInfo);
		}
		catch (Exception ex2)
		{
			Log(ex2);
			Application.Current.Shutdown();
			return;
		}
		DateTime started = DateTime.UtcNow;
		int seen = 0;
		DispatcherTimer wait = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(50L)
		};
		wait.Tick += (object? _, EventArgs _) =>
		{
			nint num = Win32.FindWindow(null, "Tabby Dock");
			if (num != 0 && Win32.IsWindowVisible(num))
			{
				seen++;
			}
			if (seen >= 3 || !(DateTime.UtcNow - started < TimeSpan.FromSeconds(10L)))
			{
				wait.Stop();
				foreach (DockWindow item2 in DockWindow.All.ToList())
				{
					item2.Close();
				}
				Application.Current.Shutdown();
			}
		};
		wait.Start();
	}

	private static void Cleanup()
	{
		if (!_cleaned && _settings != null)
		{
			_cleaned = true;
			_settings.StopAutoSave();
			WinKey.Set(on: false);
			ClipboardHistory.Stop();
			PowerRules.Stop();
			TrayHost.Stop();
			if (!TryMode && (TaskbarHider.IsHidden || _settings.TaskbarRestoreState.HasValue))
			{
				TaskbarHider.Restore(_settings);
			}
		}
	}

	private static bool ReadInstallerAutoStart()
	{
		try
		{
			using RegistryKey? key = Registry.CurrentUser.OpenSubKey("Software\\Tabby\\Dock");
			if (key?.GetValue("AutoStart") is int v)
			{
				return v == 1;
			}
		}
		catch (Exception)
		{
		}
		return false;
	}

	private static List<PinnedApp> DefaultPins()
	{
		List<PinnedApp> list = new List<PinnedApp>();
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
		list.Add(new PinnedApp("File Explorer", "explorer.exe", Path.Combine(folderPath, "explorer.exe")));
		string folderPath2 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
		string folderPath3 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
		string folderPath4 = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		(string, string)[] array = new (string, string)[4]
		{
			("Google Chrome", Path.Combine(folderPath2, "Google\\Chrome\\Application\\chrome.exe")),
			("Google Chrome", Path.Combine(folderPath4, "Google\\Chrome\\Application\\chrome.exe")),
			("Microsoft Edge", Path.Combine(folderPath3, "Microsoft\\Edge\\Application\\msedge.exe")),
			("Visual Studio Code", Path.Combine(folderPath4, "Programs\\Microsoft VS Code\\Code.exe"))
		};
		for (int i = 0; i < array.Length; i++)
		{
			var (name, text) = array[i];
			if (File.Exists(text) && list.All((PinnedApp p) => p.Name != name))
			{
				list.Add(new PinnedApp(name, text, text));
			}
		}
		return list;
	}

	internal static void Log(Exception? ex)
	{
		if (ex == null)
		{
			return;
		}
		try
		{
			string path = DataFolder.Path;
			Directory.CreateDirectory(path);
			File.AppendAllText(Path.Combine(path, "errors.log"), $"[{DateTime.Now:u}] {ex}\n\n");
		}
		catch (Exception)
		{
		}
	}
}
