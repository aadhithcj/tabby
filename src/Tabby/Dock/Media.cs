using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Tabby.Dock;

public static class Media
{
	private static GlobalSystemMediaTransportControlsSessionManager? _manager;

	private static GlobalSystemMediaTransportControlsSession? _session;

	private static bool _starting;

	private static string _artKey = "";

	private static ImageSource? _art;

	private static int _reading;

	public static MediaNow? Now { get; private set; }

	public static event Action? Changed;

	public static async void Start()
	{
		if ((object)_manager != null || _starting)
		{
			return;
		}
		_starting = true;
		try
		{
			_manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
			_manager.CurrentSessionChanged += (GlobalSystemMediaTransportControlsSessionManager _, CurrentSessionChangedEventArgs _) =>
			{
				OnUi(Pick);
			};
			_manager.SessionsChanged += (GlobalSystemMediaTransportControlsSessionManager _, SessionsChangedEventArgs _) =>
			{
				OnUi(Pick);
			};
			Pick();
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
		finally
		{
			_starting = false;
		}
	}

	private static void OnUi(Action a)
	{
		Application.Current?.Dispatcher.BeginInvoke(a);
	}

	private static void Pick()
	{
		if ((object)_manager == null)
		{
			return;
		}
		GlobalSystemMediaTransportControlsSession globalSystemMediaTransportControlsSession = null;
		try
		{
			IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions = _manager.GetSessions();
			globalSystemMediaTransportControlsSession = sessions.FirstOrDefault((GlobalSystemMediaTransportControlsSession x) =>
			{
				GlobalSystemMediaTransportControlsSessionPlaybackInfo playbackInfo = x.GetPlaybackInfo();
				return (object)playbackInfo != null && playbackInfo.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
			}) ?? _manager.GetCurrentSession() ?? sessions.FirstOrDefault();
		}
		catch (Exception)
		{
		}
		if ((object)globalSystemMediaTransportControlsSession != _session)
		{
			if ((object)_session != null)
			{
				_session.MediaPropertiesChanged -= OnProps;
				_session.PlaybackInfoChanged -= OnPlayback;
				_session.TimelinePropertiesChanged -= OnTimeline;
			}
			_session = globalSystemMediaTransportControlsSession;
			if ((object)_session != null)
			{
				_session.MediaPropertiesChanged += OnProps;
				_session.PlaybackInfoChanged += OnPlayback;
				_session.TimelinePropertiesChanged += OnTimeline;
			}
		}
		Read();
	}

	private static void OnProps(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs e)
	{
		OnUi(Read);
	}

	private static void OnPlayback(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs e)
	{
		OnUi(Pick);
	}

	private static void OnTimeline(GlobalSystemMediaTransportControlsSession s, TimelinePropertiesChangedEventArgs e)
	{
		OnUi(Read);
	}

	private static async void Read()
	{
		GlobalSystemMediaTransportControlsSession session = _session;
		int ticket = ++_reading;
		if ((object)session == null)
		{
			Set(null);
			return;
		}
		try
		{
			GlobalSystemMediaTransportControlsSessionMediaProperties globalSystemMediaTransportControlsSessionMediaProperties = await session.TryGetMediaPropertiesAsync();
			if (ticket != _reading)
			{
				return;
			}
			GlobalSystemMediaTransportControlsSessionPlaybackInfo info = session.GetPlaybackInfo();
			GlobalSystemMediaTransportControlsSessionTimelineProperties line = session.GetTimelineProperties();
			string title = globalSystemMediaTransportControlsSessionMediaProperties?.Title ?? "";
			string artist = globalSystemMediaTransportControlsSessionMediaProperties?.Artist ?? "";
			if (string.IsNullOrEmpty(artist))
			{
				artist = globalSystemMediaTransportControlsSessionMediaProperties?.AlbumArtist ?? "";
			}
			if (title.Length == 0 && artist.Length == 0)
			{
				Set(null);
				return;
			}
			string text = session.SourceAppUserModelId + "|" + title + "|" + artist;
			if (text != _artKey)
			{
				_artKey = text;
				_art = null;
				IRandomAccessStreamReference randomAccessStreamReference = globalSystemMediaTransportControlsSessionMediaProperties?.Thumbnail;
				if (randomAccessStreamReference != null)
				{
					try
					{
						using IRandomAccessStreamWithContentType stream = await randomAccessStreamReference.OpenReadAsync();
						using Stream read = stream.AsStreamForRead();
						MemoryStream copy = new MemoryStream();
						await read.CopyToAsync(copy);
						copy.Position = 0L;
						BitmapImage bitmapImage = new BitmapImage();
						bitmapImage.BeginInit();
						bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
						bitmapImage.DecodePixelWidth = 480;
						bitmapImage.StreamSource = copy;
						bitmapImage.EndInit();
						bitmapImage.Freeze();
						_art = bitmapImage;
					}
					catch (Exception)
					{
						_art = null;
					}
				}
				if (ticket != _reading)
				{
					return;
				}
			}
			GlobalSystemMediaTransportControlsSessionPlaybackControls globalSystemMediaTransportControlsSessionPlaybackControls = info?.Controls;
			TimeSpan timeSpan = (((object)line == null) ? TimeSpan.Zero : (line.EndTime - line.StartTime));
			Set(new MediaNow(title, artist, AppName(session.SourceAppUserModelId), (object)info != null && info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing, _art, line?.Position ?? TimeSpan.Zero, (timeSpan > TimeSpan.FromSeconds(1L)) ? timeSpan : TimeSpan.Zero, line?.LastUpdatedTime.LocalDateTime ?? DateTime.Now, globalSystemMediaTransportControlsSessionPlaybackControls?.IsPreviousEnabled ?? false, globalSystemMediaTransportControlsSessionPlaybackControls?.IsNextEnabled ?? false, globalSystemMediaTransportControlsSessionPlaybackControls?.IsPlaybackPositionEnabled ?? false, session.SourceAppUserModelId ?? ""));
		}
		catch (Exception)
		{
			if (ticket == _reading)
			{
				Set(null);
			}
		}
	}

	private static void Set(MediaNow? now)
	{
		Now = now;
		Changed?.Invoke();
	}

	public static async void PlayPause()
	{
		if ((object)_session == null)
		{
			return;
		}
		try
		{
			await _session.TryTogglePlayPauseAsync();
		}
		catch (Exception)
		{
		}
	}

	public static async void Next()
	{
		if ((object)_session == null)
		{
			return;
		}
		try
		{
			await _session.TrySkipNextAsync();
		}
		catch (Exception)
		{
		}
	}

	public static async void Previous()
	{
		if ((object)_session == null)
		{
			return;
		}
		try
		{
			await _session.TrySkipPreviousAsync();
		}
		catch (Exception)
		{
		}
	}

	public static async void Seek(TimeSpan to)
	{
		if ((object)_session == null)
		{
			return;
		}
		try
		{
			await _session.TryChangePlaybackPositionAsync(to.Ticks);
		}
		catch (Exception)
		{
		}
	}

	public static async Task<ImageSource?> AppIcon(string id)
	{
		if (id.Length == 0)
		{
			return null;
		}
		ImageSource imageSource = await IconCache.Get("shell:AppsFolder\\" + id);
		if (imageSource != null)
		{
			return imageSource;
		}
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(id.Contains('!') ? id.Substring(id.LastIndexOf('!') + 1) : id);
		string text = null;
		try
		{
			Process[] processesByName = Process.GetProcessesByName(fileNameWithoutExtension);
			foreach (Process process in processesByName)
			{
				try
				{
					if (text == null)
					{
						text = process.MainModule?.FileName;
					}
				}
				catch (Exception)
				{
				}
				process.Dispose();
			}
		}
		catch (Exception)
		{
		}
		return (text != null) ? (await IconCache.Get(text)) : null;
	}

	private static string AppName(string id)
	{
		string text = id ?? "";
		if (text.Contains('!'))
		{
			text = text.Substring(text.LastIndexOf('!') + 1);
		}
		text = Path.GetFileNameWithoutExtension(text);
		string text2 = text.ToLowerInvariant();
		if (text2.Contains("spotify"))
		{
			return "Spotify";
		}
		if (text2.Contains("chrome"))
		{
			return "Chrome";
		}
		if (text2.Contains("msedge") || text2 == "microsoftedge")
		{
			return "Edge";
		}
		if (text2.Contains("brave"))
		{
			return "Brave";
		}
		if (text2.Contains("firefox") || text2 == "308046b0af4a39cb")
		{
			return "Firefox";
		}
		if (text2.Contains("zunemusic") || text2.Contains("mediaplayer"))
		{
			return "Media Player";
		}
		if (text2.Contains("vlc"))
		{
			return "VLC";
		}
		if (text.Length > 24 || text.Length == 0)
		{
			return "";
		}
		return char.ToUpperInvariant(text[0]) + text.Substring(1);
	}
}
