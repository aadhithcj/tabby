using System;
using System.IO;

namespace Tabby.Dock;

internal static class DataFolder
{
	private static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

	public static string Path { get; } = System.IO.Path.Combine(Local, "Tabby", "Dock");

	public static void Move()
	{
		try
		{
			Directory.CreateDirectory(Path);
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
	}
}
