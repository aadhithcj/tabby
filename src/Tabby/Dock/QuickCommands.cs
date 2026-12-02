using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Tabby.Dock;

public static class QuickCommands
{
	public sealed record Command(string Name, string Glyph, string[] Words, Action Run, bool Confirm = false, string? Detail = null);

	public static IEnumerable<Command> All(Action customize, Action todo)
	{
		bool dark = SystemState.IsDarkMode();
		yield return new Command("Lock", "\ue72e", new string[4] { "lock", "lock screen", "נעילה", "נעל" }, SystemState.Lock, Confirm: false, "Lock this PC");
		yield return new Command("Sleep", "\ue708", new string[2] { "sleep", "שינה" }, SystemState.Sleep, Confirm: false, "Put this PC to sleep");
		yield return new Command("Restart", "\ue777", new string[4] { "restart", "reboot", "הפעלה מחדש", "אתחול" }, SystemState.Restart, Confirm: true, "Restart this PC");
		yield return new Command("Shut down", "\ue7e8", new string[5] { "shut down", "shutdown", "power off", "turn off", "כיבוי" }, SystemState.ShutDown, Confirm: true, "Turn this PC off");
		yield return new Command("Sign out", "\uf3b1", new string[6] { "sign out", "log out", "logout", "log off", "התנתקות", "יציאה" }, SystemState.SignOut, Confirm: true, "Sign out of Windows");
		yield return new Command("Empty Recycle Bin", "\ue74d", new string[6] { "empty recycle bin", "recycle bin", "empty trash", "trash", "ריקון סל המחזור", "סל מחזור" }, EmptyRecycleBin, Confirm: true, "Delete everything in it for good");
		yield return new Command(dark ? "Switch to light mode" : "Switch to dark mode", "\ue708", new string[7] { "dark mode", "light mode", "dark", "light", "night mode", "מצב כהה", "מצב בהיר" }, () =>
		{
			SystemState.SetDarkMode(!dark);
		}, Confirm: false, "Windows apps and the dock");
		yield return new Command("Customize Tabby", "\ue771", new string[6] { "customize", "tabby settings", "dock settings", "taskbar settings", "presets", "התאמה אישית" }, customize, Confirm: false, "Themes, layout and widgets");
		yield return new Command("To-do list", "\ue73e", new string[5] { "todo", "to-do", "tasks", "todos", "משימות" }, todo, Confirm: false, "Ctrl+Alt+T · type \"todo …\" to add one");
	}

	public static void EmptyRecycleBin()
	{
		Task.Run(() =>
		{
			try
			{
				SHEmptyRecycleBin(0, null, 5u);
			}
			catch (Exception ex)
			{
				App.Log(ex);
			}
		});
	}

	public static string? TodoText(string q)
	{
		string[] array = new string[4] { "todo ", "to-do ", "task ", "משימה " };
		foreach (string text in array)
		{
			if (q.StartsWith(text, StringComparison.OrdinalIgnoreCase))
			{
				string text2 = q.Substring(text.Length).Trim();
				if (text2 != null && text2.Length > 0)
				{
					return text2;
				}
			}
		}
		return null;
	}

	public static string? Inside(string q)
	{
		string[] array = new string[3] { "in:", "inside:", "בתוך:" };
		foreach (string text in array)
		{
			if (q.StartsWith(text, StringComparison.OrdinalIgnoreCase))
			{
				return q.Substring(text.Length).Trim();
			}
		}
		return null;
	}

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern int SHEmptyRecycleBin(nint window, string? root, uint flags);
}
