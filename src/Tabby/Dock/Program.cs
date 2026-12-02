using System;

namespace Tabby.Dock;

public static class Program
{
	[STAThread]
	public static void Main(string[] args)
	{
		if (!TaskbarGuard.Handles(args))
		{
			App app = new App();
			app.InitializeComponent();
			app.Run();
		}
	}
}
