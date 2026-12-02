using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using System.Xml.Linq;

namespace Tabby.Dock;

internal static class PackagedIcon
{
	public static BitmapSource? For(string parsingName, int pixels)
	{
		if (!parsingName.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		string[] array = parsingName.Substring("shell:AppsFolder\\".Length).Split('!');
		if (array != null && array.Length == 2)
		{
			string text = array[0];
			string text2 = array[1];
			if (text.Length != 0 && text2.Length != 0)
			{
				try
				{
					string? text3 = PackageFolder(text);
					if (text3 == null)
					{
						return null;
					}
					string? text4 = LogoOf(Path.Combine(text3, "AppxManifest.xml"), text2);
					if (text4 == null)
					{
						return null;
					}
					string? text5 = Unplated(Path.Combine(text3, text4), pixels);
					return (text5 == null) ? null : Load(text5, pixels);
				}
				catch (Exception)
				{
					return null;
				}
			}
		}
		return null;
	}

	public static BitmapSource? ForPackageExe(string exePath, int pixels)
	{
		if (!Path.IsPathFullyQualified(exePath) || !exePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		try
		{
			string? dir = Path.GetDirectoryName(exePath);
			for (int i = 0; i < 4 && !string.IsNullOrEmpty(dir); i++)
			{
				string manifest = Path.Combine(dir, "AppxManifest.xml");
				if (File.Exists(manifest))
				{
					string relExe = Path.GetRelativePath(dir, exePath);
					string? logo = LogoForExecutable(manifest, relExe, Path.GetFileName(exePath));
					if (logo == null)
					{
						return null;
					}
					string? iconFile = Unplated(Path.Combine(dir, logo), pixels);
					return (iconFile == null) ? null : Load(iconFile, pixels);
				}
				string name = Path.GetFileName(dir);
				if (string.Equals(name, "WindowsApps", StringComparison.OrdinalIgnoreCase))
				{
					break;
				}
				dir = Path.GetDirectoryName(dir);
			}
		}
		catch (Exception)
		{
		}
		return null;
	}

	private static string? PackageFolder(string family)
	{
		uint count = 0u;
		uint bufferLength = 0u;
		if (GetPackagesByPackageFamily(family, ref count, null, ref bufferLength, null) != 122 || count == 0)
		{
			return null;
		}
		nint[] fullNames = new nint[count];
		char[] array = new char[bufferLength];
		if (GetPackagesByPackageFamily(family, ref count, fullNames, ref bufferLength, array) != 0)
		{
			return null;
		}
		string[] array2 = new string(array, 0, (int)Math.Min(bufferLength, (uint)array.Length)).Split('\0', StringSplitOptions.RemoveEmptyEntries);
		foreach (string fullName in array2)
		{
			uint length = 0u;
			if (GetPackagePathByFullName(fullName, ref length, null) != 122 || length == 0)
			{
				continue;
			}
			char[] array3 = new char[length];
			if (GetPackagePathByFullName(fullName, ref length, array3) == 0)
			{
				string text = new string(array3).TrimEnd('\0');
				if (Directory.Exists(text))
				{
					return text;
				}
			}
		}
		return null;
	}

	private static string? LogoOf(string manifest, string appId)
	{
		if (!File.Exists(manifest))
		{
			return null;
		}
		XDocument doc = XDocument.Load(manifest);
		XElement? app = doc.Descendants().FirstOrDefault((XElement e) => e.Name.LocalName == "Application" && string.Equals((string?)e.Attribute("Id"), appId, StringComparison.OrdinalIgnoreCase));
		return ExtractLogo(doc, app);
	}

	private static string? LogoForExecutable(string manifest, string relExe, string fileName)
	{
		XDocument doc = XDocument.Load(manifest);
		var apps = doc.Descendants().Where((XElement e) => e.Name.LocalName == "Application").ToList();
		XElement? app = apps.FirstOrDefault((XElement e) =>
		{
			string? exe = (string?)e.Attribute("Executable");
			return exe != null && (string.Equals(exe, relExe, StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetFileName(exe), fileName, StringComparison.OrdinalIgnoreCase));
		}) ?? apps.FirstOrDefault();
		return ExtractLogo(doc, app);
	}

	private static string? ExtractLogo(XDocument doc, XElement? app)
	{
		XElement? visual = app?.Descendants().FirstOrDefault((XElement e) => e.Name.LocalName == "VisualElements");
		string? logo = (string?)visual?.Attribute("Square44x44Logo") ?? (string?)visual?.Attribute("Square150x150Logo");
		if (!string.IsNullOrWhiteSpace(logo))
		{
			return logo;
		}
		return doc.Descendants().FirstOrDefault((XElement e) => e.Name.LocalName == "Logo" && e.Parent?.Name.LocalName == "Properties")?.Value;
	}

	private static string? Unplated(string logo, int pixels)
	{
		string? directoryName = Path.GetDirectoryName(logo);
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(logo);
		string extension = Path.GetExtension(logo);
		if (string.IsNullOrEmpty(directoryName) || !Directory.Exists(directoryName))
		{
			return null;
		}
		(string Path, int Size, int Tier)? best = null;
		foreach (string item in Directory.EnumerateFiles(directoryName, "*" + extension, SearchOption.AllDirectories))
		{
			string fileName = Path.GetFileName(item);
			if (!fileName.StartsWith(fileNameWithoutExtension + ".", StringComparison.OrdinalIgnoreCase) && !fileName.StartsWith(fileNameWithoutExtension + "_", StringComparison.OrdinalIgnoreCase) && !fileName.Equals(fileNameWithoutExtension + extension, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			string text = Path.GetRelativePath(directoryName, item).ToLowerInvariant();
			if (text.Contains("contrast-"))
			{
				continue;
			}
			int tier = (text.Contains("lightunplated") ? 1 : (text.Contains("unplated") ? 0 : 2));
			int? num = Number(text, "targetsize-");
			int num2;
			if (num.HasValue)
			{
				num2 = num.Value;
			}
			else
			{
				num = Number(text, "scale-");
				num2 = (num.HasValue ? (44 * num.Value / 100) : 44);
			}
			if (!best.HasValue)
			{
				best = (item, num2, tier);
				continue;
			}
			var prev = best.Value;
			bool better;
			if (prev.Tier != tier)
			{
				better = tier < prev.Tier;
			}
			else if ((num2 >= pixels) != (prev.Size >= pixels))
			{
				better = num2 >= pixels;
			}
			else
			{
				better = ((num2 >= pixels) ? (num2 < prev.Size) : (num2 > prev.Size));
			}
			if (better)
			{
				best = (item, num2, tier);
			}
		}
		return best?.Path;
	}

	private static int? Number(string text, string key)
	{
		int num = text.IndexOf(key, StringComparison.Ordinal);
		if (num < 0)
		{
			return null;
		}
		num += key.Length;
		int i;
		for (i = num; i < text.Length && char.IsDigit(text[i]); i++)
		{
		}
		if (i <= num || !int.TryParse(text.AsSpan(num, i - num), out var result))
		{
			return null;
		}
		return result;
	}

	private static BitmapSource? Load(string file, int pixels)
	{
		BitmapImage bitmapImage = new BitmapImage();
		bitmapImage.BeginInit();
		bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
		bitmapImage.UriSource = new Uri(file);
		bitmapImage.EndInit();
		if ((double)bitmapImage.PixelWidth > (double)pixels * 1.5)
		{
			bitmapImage = new BitmapImage();
			bitmapImage.BeginInit();
			bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage.DecodePixelWidth = pixels;
			bitmapImage.UriSource = new Uri(file);
			bitmapImage.EndInit();
		}
		bitmapImage.Freeze();
		return bitmapImage;
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetPackagesByPackageFamily(string family, ref uint count, [Out] nint[]? fullNames, ref uint bufferLength, [Out] char[]? buffer);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetPackagePathByFullName(string fullName, ref uint length, [Out] char[]? path);
}
