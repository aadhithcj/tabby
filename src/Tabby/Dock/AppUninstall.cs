using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Win32;
using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace Tabby.Dock;

// Finds how Windows would uninstall a launcher app: the app's entry under the Uninstall keys
// for desktop apps, or its package for Store apps. Apps that ship with Windows get nothing.
internal static class AppUninstall
{
	public sealed record Target(string Name, string? Command, string? PackageFullName);

	private const string UninstallKey = "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall";

	public static Target? Find(AppItem app)
	{
		try
		{
			string? family = PackageFamily(app.Launch);
			if (family != null)
			{
				return FindPackage(family);
			}
			return (app.Path != null && File.Exists(app.Path)) ? FindDesktop(app.Path) : null;
		}
		catch (Exception ex)
		{
			App.Log(ex);
			return null;
		}
	}

	public static async Task<string?> Run(Target target)
	{
		if (target.PackageFullName != null)
		{
			try
			{
				DeploymentResult result = await new PackageManager().RemovePackageAsync(target.PackageFullName);
				return string.IsNullOrEmpty(result.ErrorText) ? null : result.ErrorText;
			}
			catch (Exception ex)
			{
				App.Log(ex);
				return ex.Message;
			}
		}
		(string file, string args) = Split(target.Command ?? "");
		if (file.Length == 0)
		{
			return "Windows has no uninstaller for this app.";
		}
		try
		{
			Process.Start(new ProcessStartInfo(file, args)
			{
				UseShellExecute = true
			})?.Dispose();
			return null;
		}
		catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
		{
			return null;
		}
		catch (Exception ex)
		{
			App.Log(ex);
			return ex.Message;
		}
	}

	private static string? PackageFamily(string launch)
	{
		const string prefix = "shell:AppsFolder\\";
		if (!launch.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		string id = launch.Substring(prefix.Length);
		int bang = id.IndexOf('!');
		return (bang > 0 && id.IndexOf('_') > 0) ? id.Substring(0, bang) : null;
	}

	private static Target? FindPackage(string family)
	{
		Package? package = new PackageManager().FindPackagesForUser("", family).FirstOrDefault();
		if (package == null || package.SignatureKind == PackageSignatureKind.System || package.IsFramework)
		{
			return null;
		}
		string name = package.DisplayName;
		return new Target(string.IsNullOrWhiteSpace(name) ? package.Id.Name : name, null, package.Id.FullName);
	}

	private static Target? FindDesktop(string exe)
	{
		string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
		if (exe.StartsWith(windows + "\\", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		string folder = Path.GetDirectoryName(exe) ?? "";
		Target? byIcon = null;
		Target? byFolder = null;
		int bestDepth = -1;
		foreach (RegistryKey hive in Hives())
		{
			using (hive)
			{
				using RegistryKey root = hive.OpenSubKey(UninstallKey);
				if (root == null)
				{
					continue;
				}
				foreach (string sub in root.GetSubKeyNames())
				{
					using RegistryKey key = root.OpenSubKey(sub);
					if (key == null || key.GetValue("SystemComponent") is int and 1 || !(key.GetValue("UninstallString") is string command) || string.IsNullOrWhiteSpace(command))
					{
						continue;
					}
					string name = (key.GetValue("DisplayName") as string)?.Trim() ?? "";
					if (name.Length == 0)
					{
						continue;
					}
					Target target = new Target(name, command, null);
					string icon = Unquote((key.GetValue("DisplayIcon") as string ?? "").Split(',')[0]);
					if (icon.Length > 0 && string.Equals(icon, exe, StringComparison.OrdinalIgnoreCase))
					{
						byIcon ??= target;
						continue;
					}
					string location = (key.GetValue("InstallLocation") as string ?? "").Trim().Trim('"').TrimEnd('\\');
					if (location.Length == 0)
					{
						location = Path.GetDirectoryName(Split(command).File) ?? "";
					}
					if (location.Length > 3 && (string.Equals(folder, location, StringComparison.OrdinalIgnoreCase) || folder.StartsWith(location + "\\", StringComparison.OrdinalIgnoreCase)) && location.Length > bestDepth)
					{
						bestDepth = location.Length;
						byFolder = target;
					}
				}
			}
		}
		return byIcon ?? byFolder;
	}

	private static IEnumerable<RegistryKey> Hives()
	{
		yield return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
		yield return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
		yield return RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
	}

	private static string Unquote(string text)
	{
		return text.Trim().Trim('"');
	}

	private static (string File, string Args) Split(string command)
	{
		command = command.Trim();
		if (command.StartsWith('"'))
		{
			int close = command.IndexOf('"', 1);
			if (close > 0)
			{
				return (command.Substring(1, close - 1), command.Substring(close + 1).Trim());
			}
		}
		int exe = command.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
		if (exe > 0)
		{
			return (command.Substring(0, exe + 4), command.Substring(exe + 4).Trim());
		}
		int space = command.IndexOf(' ');
		return (space > 0) ? (command.Substring(0, space), command.Substring(space + 1)) : (command, "");
	}
}
