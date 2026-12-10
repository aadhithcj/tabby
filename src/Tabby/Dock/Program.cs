using System;
using System.IO;
using System.Runtime;

namespace Tabby.Dock;

public static class Program
{
	[STAThread]
	public static void Main(string[] args)
	{
		if (!TaskbarGuard.Handles(args))
		{
			try
			{
				Directory.CreateDirectory(DataFolder.Path);
				ProfileOptimization.SetProfileRoot(DataFolder.Path);
				ProfileOptimization.StartProfile("startup.jit");
			}
			catch (Exception)
			{
			}
			App app = new App();
			app.InitializeComponent();
			app.Run();
		}
	}
}
