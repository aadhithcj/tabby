using System;

namespace Tabby.Dock;

public sealed class AppUpdate(string name, string sub, Func<string?> installed)
{
	public string Name { get; } = name;

	public string Sub { get; } = sub;

	public string? Installed => installed();

	public Updater.Phase State { get; internal set; }

	public double Progress { get; internal set; }

	public UpdateManifest? Offer { get; internal set; }

	public string? Problem { get; internal set; }

	internal string? Staged { get; set; }

	public bool Ready
	{
		get
		{
			if (State == Updater.Phase.Ready && Staged != null)
			{
				return (object)Offer != null;
			}
			return false;
		}
	}
}
