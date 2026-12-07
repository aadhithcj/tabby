using System;
using System.Linq;
using System.Windows.Threading;

namespace Tabby.Dock;

public static class ReleaseNotes
{
	public sealed record Highlight(string Glyph, string Color, string Title, string Text);

	public sealed record Release(string Version, string Tagline, Highlight[] Highlights, string[] Fixes);

	public static readonly Release[] All = new Release[2]
	{
		new Release("0.1.9", "More of your PC, one right-click away.", new Highlight[3]
		{
			new Highlight("", "#2EE6C5", "Do more from search", "Right-click an app to run it as administrator, open its file location, or uninstall it."),
			new Highlight("", "#5EC8F2", "Smarter power rules", "Switch modes on low battery or on a schedule, not just when an app opens."),
			new Highlight("", "#3DD9B3", "Back up your setup", "Save every setting to one file and restore it later from Customize → Behavior.")
		}, new string[3] { "The tray now shows apps that started before Tabby did.", "Panels size themselves to the space above the dock.", "Lighter background work when power rules aren't in use." }),
		new Release("0.1.8", "Tabby is your own taskbar: glassy, quick, and ready for new tricks.", new Highlight[3]
		{
			new Highlight("\ue721", "#2EE6C5", "Everything in one search", "Apps, files, folders, settings, open windows, sums and quick commands, all from the Windows key."),
			new Highlight("\ue8a1", "#5EC8F2", "A dock that fits you", "Glass, looks, widgets and per-screen layouts, now running as Tabby with its own settings."),
			new Highlight("\ue771", "#3DD9B3", "Room to grow", "The source is yours, so new islands and tools can be added without waiting for an update.")
		}, new string[2] { "Tabby keeps its own settings in %LOCALAPPDATA%\\Tabby.", "Every setting lives on this PC and nowhere else." })
	};

	public static string Current => Updater.Short(Updater.DockVersion);

	public static Release? For(string version)
	{
		return All.FirstOrDefault((Release r) => r.Version == version);
	}

	public static void ShowOnceAfterUpdate(DockSettings s, bool freshInstall)
	{
		string now = Current;
		if (s.WhatsNewSeen == now)
		{
			return;
		}
		if (freshInstall || (object)For(now) == null)
		{
			s.WhatsNewSeen = now;
			s.Save();
			return;
		}
		DispatcherTimer wait = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(2.5)
		};
		wait.Tick += (object? _, EventArgs _) =>
		{
			wait.Stop();
			s.WhatsNewSeen = now;
			s.Save();
			WhatsNewWindow.Open(now);
		};
		wait.Start();
	}
}
