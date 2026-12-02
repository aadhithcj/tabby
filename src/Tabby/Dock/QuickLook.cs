using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Tabby.Dock;

public static class QuickLook
{
	private const int Wide = 900;

	private static readonly HashSet<string> Pictures = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".tif", ".tiff", ".ico", ".jfif" };

	private static readonly HashSet<string> Texts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		".txt", ".md", ".log", ".csv", ".json", ".xml", ".yaml", ".yml", ".ini", ".cfg",
		".conf", ".toml", ".cs", ".xaml", ".csproj", ".sln", ".js", ".ts", ".tsx", ".jsx",
		".mjs", ".css", ".scss", ".html", ".htm", ".py", ".ps1", ".psm1", ".bat", ".cmd",
		".sh", ".sql", ".java", ".kt", ".c", ".h", ".cpp", ".hpp", ".go", ".rs",
		".rb", ".php", ".srt", ".env"
	};

	public static FrameworkElement Content(FileHit hit)
	{
		Grid grid = new Grid
		{
			ClipToBounds = true
		};
		string extension = Path.GetExtension(hit.Name);
		if (hit.Folder)
		{
			FillFolder(grid, hit.Path);
		}
		else if (Texts.Contains(extension))
		{
			FillText(grid, hit.Path);
		}
		else
		{
			FillPicture(grid, hit.Path, extension);
		}
		return grid;
	}

	public static async Task<string> FactsAsync(FileHit hit)
	{
		return await Task.Run(() =>
		{
			try
			{
				if (hit.Folder)
				{
					int num = 0;
					foreach (string item in Directory.EnumerateFileSystemEntries(hit.Path))
					{
						_ = item;
						if (++num > 9999)
						{
							break;
						}
					}
					string result = ((num == 0) ? "Empty folder" : ((num > 9999) ? "10,000+ items" : $"{num:N0} item{((num == 1) ? "" : "s")}"));
					return result;
				}
				FileInfo fileInfo = new FileInfo(hit.Path);
				if (!fileInfo.Exists)
				{
					return "Not there anymore";
				}
				return Size(fileInfo.Length) + " · changed " + fileInfo.LastWriteTime.ToString("d MMM yyyy, t", CultureInfo.CurrentCulture);
			}
			catch (Exception)
			{
				return "";
			}
		});
	}

	private static string Size(long b)
	{
		if (b >= 1024)
		{
			if (b >= 1048576)
			{
				if (b < 1073741824)
				{
					return $"{(double)b / 1048576.0:0.#} MB";
				}
				return $"{(double)b / 1073741824.0:0.##} GB";
			}
			return $"{(double)b / 1024.0:0.#} KB";
		}
		return $"{b} B";
	}

	private static async Task FillPicture(Grid host, string path, string ext)
	{
		ImageSource imageSource = null;
		try
		{
			if (Pictures.Contains(ext))
			{
				imageSource = await Task.Run(() => Decode(path));
			}
			else if (ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
			{
				imageSource = await Task.Run(() => PdfPage(path));
			}
		}
		catch (Exception)
		{
			imageSource = null;
		}
		if (imageSource == null)
		{
			imageSource = await IconCache.Thumbnail(path, 512);
		}
		if (imageSource == null)
		{
			Say(host, "No preview for this file");
			return;
		}
		Image image = new Image
		{
			Source = imageSource,
			Stretch = Stretch.Uniform,
			StretchDirection = StretchDirection.DownOnly,
			Opacity = 0.0,
			Margin = new Thickness(4.0)
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		host.Children.Add(image);
		Motion.Fade(image, 1.0, 180.0);
	}

	private static ImageSource Decode(string path)
	{
		Uri uri = new Uri(path);
		int pixelWidth = BitmapFrame.Create(uri, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).PixelWidth;
		BitmapImage bitmapImage = new BitmapImage();
		bitmapImage.BeginInit();
		bitmapImage.UriSource = uri;
		bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
		bitmapImage.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
		if (pixelWidth > 900)
		{
			bitmapImage.DecodePixelWidth = 900;
		}
		bitmapImage.EndInit();
		bitmapImage.Freeze();
		return bitmapImage;
	}

	private static async Task<ImageSource?> PdfPage(string path)
	{
		PdfDocument pdfDocument = await PdfDocument.LoadFromFileAsync(await StorageFile.GetFileFromPathAsync(path));
		if (pdfDocument.PageCount == 0)
		{
			return null;
		}
		using PdfPage page = pdfDocument.GetPage(0u);
		using InMemoryRandomAccessStream stream = new InMemoryRandomAccessStream();
		await page.RenderToStreamAsync(stream, new PdfPageRenderOptions
		{
			DestinationWidth = 900u
		});
		BitmapImage bitmapImage = new BitmapImage();
		bitmapImage.BeginInit();
		bitmapImage.StreamSource = stream.AsStream();
		bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
		bitmapImage.EndInit();
		bitmapImage.Freeze();
		return bitmapImage;
	}

	private static async Task FillText(Grid host, string path)
	{
		string text = await Task.Run(() =>
		{
			try
			{
				using FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
				byte[] array = new byte[8192];
				int count = fileStream.Read(array, 0, array.Length);
				if (Array.IndexOf(array, (byte)0, 0, count) < 0)
				{
					using StreamReader streamReader = new StreamReader(new MemoryStream(array, 0, count), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
					IEnumerable<string> source = streamReader.ReadToEnd().Replace("\t", "    ").Split('\n')
						.Take(40);
					return string.Join("\n", source.Select((string l) => l.TrimEnd('\r')));
				}
				return (string)null;
			}
			catch (Exception)
			{
				return (string)null;
			}
		});
		if (text == null)
		{
			FillPicture(host, path, "");
			return;
		}
		if (text.Trim().Length == 0)
		{
			Say(host, "Empty file");
			return;
		}
		TextBlock textBlock = new TextBlock
		{
			Text = text,
			FontFamily = new FontFamily("Cascadia Mono, Consolas"),
			FontSize = Ui.T(11.5),
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(8.0, 6.0, 8.0, 6.0),
			Opacity = 0.0
		}.Res(TextBlock.ForegroundProperty, "Text");
		host.Children.Add(textBlock);
		Motion.Fade(textBlock, 1.0);
	}

	private static async Task FillFolder(Grid host, string path)
	{
		List<(string, bool, string)> list = await Task.Run(() =>
		{
			try
			{
				return (from i in (from i in (from i in new DirectoryInfo(path).EnumerateFileSystemInfos()
							where (i.Attributes & (System.IO.FileAttributes.Hidden | System.IO.FileAttributes.System)) == 0
							select i).Take(400)
						orderby i is DirectoryInfo descending, i.LastWriteTime descending
						select i).Take(14)
					select (Name: i.Name, Folder: i is DirectoryInfo, FullName: i.FullName)).ToList();
			}
			catch (Exception)
			{
				return (List<(string Name, bool Folder, string FullName)>)null;
			}
		});
		if (list == null)
		{
			Say(host, "This folder can't be read");
			return;
		}
		if (list.Count == 0)
		{
			Say(host, "Empty folder");
			return;
		}
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(6.0, 4.0, 6.0, 4.0),
			Opacity = 0.0
		};
		foreach (var item4 in list)
		{
			string item = item4.Item1;
			bool item2 = item4.Item2;
			string item3 = item4.Item3;
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				Margin = new Thickness(0.0, 2.0, 0.0, 2.0)
			};
			Image image = new Image
			{
				Width = 18.0,
				Height = 18.0,
				Margin = new Thickness(0.0, 0.0, 9.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			};
			RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
			SetIcon(image, item3, item2);
			stackPanel2.Children.Add(image);
			TextBlock textBlock = Ui.Label(item, 12.5);
			textBlock.TextTrimming = TextTrimming.CharacterEllipsis;
			textBlock.VerticalAlignment = VerticalAlignment.Center;
			stackPanel2.Children.Add(textBlock);
			stackPanel.Children.Add(stackPanel2);
		}
		host.Children.Add(stackPanel);
		Motion.Fade(stackPanel, 1.0);
	}

	private static async Task SetIcon(Image icon, string path, bool folder)
	{
		icon.Source = await IconCache.ForFile(path, folder);
	}

	private static void Say(Grid host, string text)
	{
		TextBlock textBlock = Ui.Label(text, 12.5, "TextFaint");
		textBlock.HorizontalAlignment = HorizontalAlignment.Center;
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		host.Children.Add(textBlock);
	}
}
