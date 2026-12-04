using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Tabby.Dock;

internal static class SettingsBackup
{
	public const string Extension = ".tabbybackup";

	private const string Format = "tabby-backup";

	private const int FormatVersion = 1;

	private static readonly string PendingPath = Path.Combine(DataFolder.Path, "settings.restore.json");

	private static readonly string SettingsPath = Path.Combine(DataFolder.Path, "settings.json");

	private static readonly string PinsPath = Path.Combine(DataFolder.Path, "Pins");

	private static readonly JsonSerializerOptions Indented = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	public static bool Restored { get; private set; }

	public static string DefaultFileName()
	{
		return $"Tabby backup {DateTime.Now:yyyy-MM-dd}{Extension}";
	}

	public static void Export(DockSettings s, string path)
	{
		JsonObject files = new JsonObject();
		if (Directory.Exists(PinsPath))
		{
			foreach (string file in Directory.GetFiles(PinsPath))
			{
				files["Pins/" + Path.GetFileName(file)] = Convert.ToBase64String(File.ReadAllBytes(file));
			}
		}
		JsonObject root = new JsonObject
		{
			["Format"] = Format,
			["Version"] = FormatVersion,
			["Created"] = DateTime.Now.ToString("o"),
			["Machine"] = Environment.MachineName,
			["Settings"] = JsonNode.Parse(s.ToJson()),
			["Files"] = files
		};
		string tmp = path + ".tmp";
		File.WriteAllText(tmp, root.ToJsonString(Indented));
		File.Move(tmp, path, overwrite: true);
	}

	public static string? Stage(string path)
	{
		JsonObject root;
		try
		{
			root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
		}
		catch (Exception)
		{
			return "That file isn't a Tabby backup.";
		}
		if (root == null || (string?)root["Format"] != Format || root["Settings"] is not JsonObject settings)
		{
			return "That file isn't a Tabby backup.";
		}
		if (((int?)root["Version"] ?? 0) > FormatVersion)
		{
			return "That backup was made by a newer Tabby. Update Tabby, then try again.";
		}
		try
		{
			if (JsonSerializer.Deserialize<DockSettings>(settings.ToJsonString()) == null)
			{
				return "The settings in that backup are damaged.";
			}
		}
		catch (Exception)
		{
			return "The settings in that backup are damaged.";
		}
		Directory.CreateDirectory(DataFolder.Path);
		File.WriteAllText(PendingPath, root.ToJsonString());
		return null;
	}

	public static void ApplyPending()
	{
		if (!File.Exists(PendingPath))
		{
			return;
		}
		try
		{
			JsonObject root = (JsonObject)JsonNode.Parse(File.ReadAllText(PendingPath));
			if (File.Exists(SettingsPath))
			{
				File.Copy(SettingsPath, SettingsPath + ".before-restore", overwrite: true);
			}
			string tmp = SettingsPath + ".tmp";
			File.WriteAllText(tmp, root["Settings"].ToJsonString(Indented));
			File.Move(tmp, SettingsPath, overwrite: true);
			if (root["Files"] is JsonObject files)
			{
				foreach (KeyValuePair<string, JsonNode?> file in files)
				{
					string name = file.Key.StartsWith("Pins/", StringComparison.Ordinal) ? file.Key.Substring(5) : "";
					if (name.Length == 0 || name != Path.GetFileName(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || file.Value == null)
					{
						continue;
					}
					Directory.CreateDirectory(PinsPath);
					File.WriteAllBytes(Path.Combine(PinsPath, name), Convert.FromBase64String((string)file.Value));
				}
			}
			Restored = true;
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
		finally
		{
			try
			{
				File.Delete(PendingPath);
			}
			catch (Exception)
			{
			}
		}
	}
}
