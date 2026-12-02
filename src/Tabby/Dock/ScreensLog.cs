using System;
using System.IO;
using System.Linq;
using System.Text;

namespace Tabby.Dock;

internal static class ScreensLog
{
	private static readonly bool On = Environment.GetEnvironmentVariable("TABBY_SCREENS") == "1";

	private static string LogFile => Path.Combine(DataFolder.Path, "screens.log");

	public static void Note(DockWindow? dock, string what)
	{
		if (On)
		{
			Write(dock, what);
		}
	}

	public static void Always(DockWindow? dock, string what)
	{
		Write(dock, what);
	}

	private static void Write(DockWindow? dock, string what)
	{
		try
		{
			FileInfo fileInfo = new FileInfo(LogFile);
			if (fileInfo.Exists && fileInfo.Length > 524288)
			{
				fileInfo.Delete();
			}
			File.AppendAllText(LogFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{dock?.DockName ?? "-"}] {what}\n");
		}
		catch (Exception)
		{
		}
	}

	public static string Report()
	{
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(28, 3, stringBuilder2);
		handler.AppendLiteral("Tabby Taskbar ");
		handler.AppendFormatted(typeof(App).Assembly.GetName().Version);
		handler.AppendLiteral(" · Windows ");
		handler.AppendFormatted(Environment.OSVersion.Version);
		handler.AppendLiteral(" · ");
		handler.AppendFormatted(DateTime.Now, "yyyy-MM-dd HH:mm:ss");
		stringBuilder3.AppendLine(ref handler);
		foreach (Win32.Display item in Win32.Displays())
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(37, 7, stringBuilder2);
			handler.AppendLiteral("screen ");
			handler.AppendFormatted(item.Primary ? "*" : " ");
			handler.AppendLiteral(" ");
			handler.AppendFormatted(item.Device);
			handler.AppendLiteral(" \"");
			handler.AppendFormatted(DockWindow.ScreenLabel(item));
			handler.AppendLiteral("\" id=");
			handler.AppendFormatted(item.Id);
			handler.AppendLiteral(" bounds=");
			handler.AppendFormatted(R(item.Bounds));
			handler.AppendLiteral(" work=");
			handler.AppendFormatted(R(item.Work));
			handler.AppendLiteral(" scale=");
			handler.AppendFormatted(item.Scale * 100.0, "0");
			handler.AppendLiteral("%");
			stringBuilder4.AppendLine(ref handler);
		}
		foreach (DockWindow item2 in DockWindow.All)
		{
			stringBuilder.AppendLine(item2.Describe());
		}
		try
		{
			if (File.Exists(LogFile))
			{
				stringBuilder.AppendLine("recent log:");
				foreach (string item3 in File.ReadLines(LogFile).TakeLast(40))
				{
					stringBuilder.AppendLine("  " + item3);
				}
			}
		}
		catch (Exception)
		{
		}
		return stringBuilder.ToString();
	}

	public static string R(Win32.Rect r)
	{
		return $"{r.Left},{r.Top} {r.Width}x{r.Height}";
	}
}
