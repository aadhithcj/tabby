using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Tabby.Dock;

public static class Updater
{
	public enum Phase
	{
		Idle,
		Checking,
		Downloading,
		Ready,
		Failed
	}

	private sealed record Source(string Folder);

	private sealed record StagedEntry(string Version, string Path);

	public const string ManifestName = "tabby-update.json";

	private const string RegKey = "Software\\Tabby\\Dock";

	public static readonly AppUpdate Dock = new AppUpdate("Tabby Taskbar", "Tabby Dock", () => DockVersion);

	private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
	{
		PropertyNameCaseInsensitive = true
	};

	public static string DockVersion { get; } = typeof(Updater).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0";

	public static IReadOnlyList<AppUpdate> Apps { get; } = new _003C_003Ez__ReadOnlyArray<AppUpdate>(new AppUpdate[1] { Dock });

	public static bool Checking { get; private set; }

	public static DateTime? LastCheck { get; private set; }

	public static bool FromStore { get; } = Packaged();

	public static bool Ready => Apps.Any((AppUpdate a) => a.Ready);

	public static string ReadyText
	{
		get
		{
			if (!Dock.Ready || !(Short(Dock.Offer.Version) != Short(DockVersion)))
			{
				return "";
			}
			return Short(Dock.Offer.Version);
		}
	}

	private static string Signature => string.Join("|", from a in Apps
		where a.Ready
		select a.Offer.Version);

	private static string Staging => Path.Combine(DataFolder.Path, "update");

	public static string SourceFile => Path.Combine(DataFolder.Path, "update-source.json");

	private static string StagedFile => Path.Combine(Staging, "staged.json");

	public static event Action? Changed;

	public static bool ShowOnDock(DockSettings s)
	{
		if (Ready)
		{
			return s.UpdateDismissed != Signature;
		}
		return false;
	}

	public static string Short(string? v)
	{
		if (v != null)
		{
			return v.Split('+')[0];
		}
		return "";
	}

	public static string? Root()
	{
		string[] array = new string[2]
		{
			SourceFile,
			Path.Combine(AppContext.BaseDirectory, "update-source.json")
		};
		foreach (string path in array)
		{
			try
			{
				if (File.Exists(path))
				{
					string text = JsonSerializer.Deserialize<Source>(File.ReadAllText(path), Json)?.Folder?.Trim();
					if (text != null && text.Length > 0)
					{
						return Environment.ExpandEnvironmentVariables(text);
					}
				}
			}
			catch (Exception)
			{
			}
		}
		try
		{
			using RegistryKey registryKey = Registry.LocalMachine.OpenSubKey("Software\\Tabby\\Dock");
			if (registryKey?.GetValue("UpdateFolder") is string { Length: >0 } text2)
			{
				return text2;
			}
		}
		catch (Exception)
		{
		}
		string environmentVariable = Environment.GetEnvironmentVariable("TABBY_UPDATE_FOLDER");
		if (environmentVariable == null || environmentVariable.Length <= 0)
		{
			return null;
		}
		return environmentVariable;
	}

	public static void SetRoot(string folder)
	{
		try
		{
			Directory.CreateDirectory(DataFolder.Path);
			File.WriteAllText(SourceFile, JsonSerializer.Serialize(new { folder }, new JsonSerializerOptions
			{
				WriteIndented = true
			}));
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
	}

	public static void Start(DockSettings s)
	{
		CleanUp();
		if (FromStore)
		{
			return;
		}
		LoadStaged();
		DispatcherTimer timer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(60L)
		};
		timer.Tick += async (object? _, EventArgs _) =>
		{
			timer.Stop();
			await Check(s);
			timer.Interval = (Apps.Any((AppUpdate a) => a.State == Phase.Failed) ? TimeSpan.FromMinutes(20L) : TimeSpan.FromHours(3));
			timer.Start();
		};
		timer.Start();
	}

	public static async Task Check(DockSettings s, bool manual = false)
	{
		if (FromStore || Checking)
		{
			return;
		}
		Checking = true;
		Changed?.Invoke();
		try
		{
			string root = Root();
			if (root == null)
			{
				{
					foreach (AppUpdate app in Apps)
					{
						if (app.State != Phase.Ready)
						{
							app.Problem = "No update folder set.";
							app.State = Phase.Failed;
						}
					}
					return;
				}
			}
			Task<string> find = Task.Run(() => Follow(root));
			root = ((await Task.WhenAny(find, Task.Delay(TimeSpan.FromSeconds(45L))) == find) ? find.Result : root);
			foreach (AppUpdate app2 in Apps)
			{
				string installed = app2.Installed;
				if (installed != null)
				{
					await CheckOne(app2, root, installed);
				}
			}
			LastCheck = DateTime.Now;
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
		finally
		{
			Checking = false;
			Changed?.Invoke();
		}
		if (manual && Ready)
		{
			Install();
		}
	}

	private static async Task CheckOne(AppUpdate app, string root, string have)
	{
		string folder = Path.Combine(root, app.Sub);
		if (app.State != Phase.Ready)
		{
			Set(app, Phase.Checking);
		}
		Task<(UpdateManifest, string)> read = Task.Run(() => ReadManifest(folder));
		if (await Task.WhenAny(read, Task.Delay(TimeSpan.FromSeconds(45L))) != read)
		{
			Fail(app, "The update folder didn't answer.");
			return;
		}
		var (m, why) = read.Result;
		if ((object)m == null)
		{
			Fail(app, why);
		}
		else if (m.Version == have)
		{
			app.Staged = null;
			app.Offer = null;
			app.Problem = null;
			Set(app, Phase.Idle);
		}
		else if (!app.Ready || !(app.Offer.Version == m.Version))
		{
			app.Offer = m;
			app.Progress = 0.0;
			Set(app, Phase.Downloading);
			string text = await Task.Run(() => Download(app, folder, m));
			if (text != null)
			{
				app.Staged = text;
				app.Problem = null;
				SaveStaged();
				Set(app, Phase.Ready);
			}
		}
	}

	private static string Follow(string root)
	{
		for (int i = 0; i < 3; i++)
		{
			string text = ReadManifest(Path.Combine(root, Dock.Sub)).Item1?.MovedTo.Trim();
			if (text == null || text.Length <= 0 || string.Equals(text, root, StringComparison.OrdinalIgnoreCase))
			{
				return root;
			}
			root = text;
			SetRoot(text);
		}
		return root;
	}

	private static (UpdateManifest?, string?) ReadManifest(string folder)
	{
		string path = Path.Combine(folder, "tabby-update.json");
		try
		{
			if (!File.Exists(path))
			{
				return (null, Directory.Exists(folder) ? "Nothing published there yet." : "Can't reach the update folder.");
			}
			UpdateManifest updateManifest = JsonSerializer.Deserialize<UpdateManifest>(File.ReadAllText(path), Json);
			return ((UpdateManifest?, string?))(((object)updateManifest == null) ? (null, "The update file there is empty.") : (updateManifest, null));
		}
		catch (Exception)
		{
			return (null, "The update file there can't be read.");
		}
	}

	private static string? Download(AppUpdate app, string folder, UpdateManifest m)
	{
		try
		{
			string text = Path.Combine(Staging, app.Sub);
			if (Directory.Exists(text))
			{
				Directory.Delete(text, recursive: true);
			}
			Directory.CreateDirectory(text);
			string path = Path.Combine(folder, m.Zip);
			if (!File.Exists(path))
			{
				Fail(app, "The new version is still arriving in the folder. Tried again soon.");
				return null;
			}
			string text2 = Path.Combine(text, "download.zip");
			using (FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1048576))
			{
				using FileStream fileStream2 = new FileStream(text2, FileMode.Create, FileAccess.Write, FileShare.None, 1048576);
				using IncrementalHash incrementalHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
				long num = ((m.Size > 0) ? m.Size : fileStream.Length);
				long num2 = 0L;
				byte[] array = new byte[1048576];
				int num3 = 0;
				int num4;
				while ((num4 = fileStream.Read(array, 0, array.Length)) > 0)
				{
					fileStream2.Write(array, 0, num4);
					incrementalHash.AppendData(array, 0, num4);
					num2 += num4;
					if (++num3 % 4 == 0)
					{
						Report(app, (num > 0) ? ((double)num2 / (double)num) : 0.0);
					}
				}
				if (m.Sha256.Length > 0 && !Convert.ToHexString(incrementalHash.GetHashAndReset()).Equals(m.Sha256, StringComparison.OrdinalIgnoreCase))
				{
					Fail(app, "The new version is still arriving in the folder. Tried again soon.");
					return null;
				}
			}
			string text3 = Path.Combine(text, "files");
			ZipFile.ExtractToDirectory(text2, text3, overwriteFiles: true);
			File.Delete(text2);
			string text4 = "Tabby.Dock.exe";
			string text5 = Directory.EnumerateFiles(text3, text4, SearchOption.AllDirectories).FirstOrDefault();
			if (text5 == null)
			{
				Fail(app, "The new version's zip has no " + text4 + ".");
				return null;
			}
			Report(app, 1.0);
			return text5;
		}
		catch (Exception ex)
		{
			App.Log(ex);
			Fail(app, "The new version couldn't be copied down. Tried again soon.");
			return null;
		}
	}

	public static void Install()
	{
		if (!Dock.Ready)
		{
			return;
		}
		string processPath = Environment.ProcessPath;
		if (processPath == null)
		{
			return;
		}
		string text = Path.Combine(Path.GetDirectoryName(processPath), "Tabby.Dock.old.exe");
		try
		{
			if (File.Exists(text))
			{
				File.Delete(text);
			}
			File.Move(processPath, text);
			try
			{
				File.Copy(Dock.Staged, processPath);
			}
			catch
			{
				File.Move(text, processPath);
				throw;
			}
		}
		catch (Exception ex)
		{
			App.Log(ex);
			Fail(Dock, "The update couldn't be installed here. Run “Install Tabby Dock” from the update folder instead.");
			return;
		}
		App.Reload();
	}

	public static void Dismiss(DockSettings s)
	{
		if (Ready)
		{
			s.UpdateDismissed = Signature;
			s.Save();
			Changed?.Invoke();
		}
	}

	private static void LoadStaged()
	{
		try
		{
			if (!File.Exists(StagedFile))
			{
				return;
			}
			Dictionary<string, StagedEntry> dictionary = JsonSerializer.Deserialize<Dictionary<string, StagedEntry>>(File.ReadAllText(StagedFile)) ?? new Dictionary<string, StagedEntry>();
			foreach (AppUpdate app in Apps)
			{
				if (dictionary.TryGetValue(app.Sub, out var value) && value.Version != app.Installed && app.Installed != null && Path.Exists(value.Path))
				{
					app.Staged = value.Path;
					app.Offer = new UpdateManifest(value.Version, "", "", 0L);
					app.State = Phase.Ready;
				}
			}
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
	}

	private static void SaveStaged()
	{
		try
		{
			Directory.CreateDirectory(Staging);
			Dictionary<string, StagedEntry> value = Apps.Where((AppUpdate a) => a.Ready).ToDictionary((AppUpdate a) => a.Sub, (AppUpdate a) => new StagedEntry(a.Offer.Version, a.Staged));
			File.WriteAllText(StagedFile, JsonSerializer.Serialize(value));
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
	}

	private static void CleanUp()
	{
		Task.Run(async () =>
		{
			string dir = Path.GetDirectoryName(Environment.ProcessPath);
			for (int i = 0; i < 20 && dir != null; i++)
			{
				try
				{
					string path = Path.Combine(dir, "Tabby.Dock.old.exe");
					if (File.Exists(path))
					{
						File.Delete(path);
					}
				}
				catch (Exception)
				{
					await Task.Delay(3000);
					continue;
				}
				break;
			}
			try
			{
				Dictionary<string, StagedEntry> dictionary = (File.Exists(StagedFile) ? (JsonSerializer.Deserialize<Dictionary<string, StagedEntry>>(File.ReadAllText(StagedFile)) ?? new Dictionary<string, StagedEntry>()) : new Dictionary<string, StagedEntry>());
				foreach (AppUpdate app in Apps)
				{
					string path2 = Path.Combine(Staging, app.Sub);
					if ((!dictionary.TryGetValue(app.Sub, out var value) || !(value.Version != app.Installed) || app.Installed == null) && Directory.Exists(path2))
					{
						Directory.Delete(path2, recursive: true);
					}
				}
			}
			catch (Exception)
			{
			}
			try
			{
				using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\Tabby Dock", writable: true);
				if (registryKey?.GetValue("InstallLocation") is string path3 && dir != null && string.Equals(Path.GetFullPath(path3).TrimEnd('\\'), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
				{
					registryKey.SetValue("DisplayVersion", Short(DockVersion));
				}
			}
			catch (Exception)
			{
			}
		});
	}

	private static void Report(AppUpdate app, double p)
	{
		OnUi(() =>
		{
			app.Progress = p;
			Changed?.Invoke();
		});
	}

	private static void Fail(AppUpdate app, string? why)
	{
		OnUi(() =>
		{
			app.Problem = why;
			if (app.State != Phase.Ready)
			{
				app.State = Phase.Failed;
			}
			Changed?.Invoke();
		});
	}

	private static void Set(AppUpdate app, Phase p)
	{
		OnUi(() =>
		{
			app.State = p;
			Changed?.Invoke();
		});
	}

	private static void OnUi(Action a)
	{
		Dispatcher dispatcher = Application.Current?.Dispatcher;
		if (dispatcher != null)
		{
			if (dispatcher.CheckAccess())
			{
				a();
			}
			else
			{
				dispatcher.BeginInvoke(a);
			}
		}
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetCurrentPackageFullName(ref int length, char[]? name);

	private static bool Packaged()
	{
		try
		{
			int length = 0;
			return GetCurrentPackageFullName(ref length, null) != 15700;
		}
		catch (Exception)
		{
			return false;
		}
	}
}
