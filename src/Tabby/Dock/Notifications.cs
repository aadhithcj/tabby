using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace Tabby.Dock;

internal static class Notifications
{
	public enum AccessState
	{
		Allowed,
		Denied,
		Unavailable
	}

	public sealed record Item(uint Id, string App, string Aumid, string Title, string Body, DateTime Time);

	public sealed record OtpCode(string Raw, string Display, string App, DateTime ExpiresAt, uint NotificationId);

	private static readonly Regex OtpKeywordRx = new Regex(@"\b(code|otp|passcode|verification|verify|2fa|two[- ]factor|login|security|pin)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex OtpDigitsRx = new Regex(@"(?<![\d/:-])([A-Za-z]-)?(\d{3}[\s-]\d{3}|\d{4,8})(?![\d/:-])", RegexOptions.Compiled);

	private static readonly object Gate = new object();

	private static AccessState _cachedState = AccessState.Unavailable;

	private static List<Item> _cachedItems = new List<Item>();

	private static bool _hasCache;

	private static long _lastReadAt;

	private static int _reading;

	private static int _listenerHooked;

	private static uint _dismissedOtpId;

	public static OtpCode? LatestOtp { get; private set; }

	public static event Action? OtpChanged;

	public static bool TryGetCached(out AccessState state, out List<Item> items)
	{
		lock (Gate)
		{
			state = _cachedState;
			items = new List<Item>(_cachedItems);
			return _hasCache;
		}
	}

	public static bool IsCacheFresh(int maxAgeMs = 1500)
	{
		lock (Gate)
		{
			return _hasCache && Environment.TickCount64 - _lastReadAt <= maxAgeMs;
		}
	}

	public static void Warm()
	{
		if (Interlocked.Exchange(ref _listenerHooked, 1) == 0)
		{
			_ = Task.Run(() =>
			{
				try
				{
					UserNotificationListener.Current.NotificationChanged += (_, _) =>
					{
						_ = ReadAsync();
					};
				}
				catch (Exception)
				{
				}
			});
		}
		_ = ReadAsync();
	}

	public static void DismissOtp()
	{
		OtpCode? cur = LatestOtp;
		if (cur != null)
		{
			_dismissedOtpId = cur.NotificationId;
			LatestOtp = null;
			Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Background, () => OtpChanged?.Invoke());
		}
	}

	public static void ClearExpiredOtp()
	{
		OtpCode? cur = LatestOtp;
		if (cur != null && DateTime.Now >= cur.ExpiresAt)
		{
			LatestOtp = null;
			Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Background, () => OtpChanged?.Invoke());
		}
	}

	public static async Task<(AccessState State, List<Item> Items)> ReadAsync()
	{
		if (Interlocked.CompareExchange(ref _reading, 1, 0) != 0)
		{
			await Task.Delay(60).ConfigureAwait(false);
			if (TryGetCached(out var cachedState, out var cachedItems))
			{
				return (cachedState, cachedItems);
			}
		}
		try
		{
			return await Task.Run(async () =>
			{
				try
				{
					UserNotificationListener listener = UserNotificationListener.Current;
					UserNotificationListenerAccessStatus status = await listener.RequestAccessAsync();
					if (status != UserNotificationListenerAccessStatus.Allowed)
					{
						AccessState deniedState = ((status == UserNotificationListenerAccessStatus.Denied) ? AccessState.Denied : AccessState.Unavailable);
						SaveCache(deniedState, new List<Item>());
						return (deniedState, new List<Item>());
					}
					IReadOnlyList<UserNotification> raw = await listener.GetNotificationsAsync(NotificationKinds.Toast);
					List<Item> list = new List<Item>(raw.Count);
					foreach (UserNotification n in raw.OrderByDescending(x => x.CreationTime))
					{
						string app = "";
						string aumid = "";
						try
						{
							aumid = n.AppInfo?.AppUserModelId ?? "";
							app = n.AppInfo?.DisplayInfo?.DisplayName ?? "";
						}
						catch (Exception)
						{
						}
						if (string.IsNullOrWhiteSpace(app))
						{
							app = "Windows";
						}
						List<string> lines = new List<string>();
						try
						{
							NotificationBinding? binding = n.Notification?.Visual?.GetBinding(KnownNotificationBindings.ToastGeneric);
							if (binding != null)
							{
								foreach (AdaptiveNotificationText el in binding.GetTextElements())
								{
									if (!string.IsNullOrWhiteSpace(el.Text))
									{
										lines.Add(el.Text.Trim());
									}
								}
							}
						}
						catch (Exception)
						{
						}
						string title = (lines.Count > 0 ? lines[0] : app);
						string body = (lines.Count > 1 ? string.Join(" · ", lines.Skip(1)) : "");
						list.Add(new Item(n.Id, app, aumid, title, body, n.CreationTime.LocalDateTime));
					}
					SaveCache(AccessState.Allowed, list);
					return (AccessState.Allowed, new List<Item>(list));
				}
				catch (UnauthorizedAccessException)
				{
					SaveCache(AccessState.Denied, new List<Item>());
					return (AccessState.Denied, new List<Item>());
				}
				catch (Exception)
				{
					SaveCache(AccessState.Unavailable, new List<Item>());
					return (AccessState.Unavailable, new List<Item>());
				}
			}).ConfigureAwait(false);
		}
		finally
		{
			Interlocked.Exchange(ref _reading, 0);
		}
	}

	private static void SaveCache(AccessState state, List<Item> items)
	{
		lock (Gate)
		{
			_cachedState = state;
			_cachedItems = new List<Item>(items);
			_hasCache = true;
			_lastReadAt = Environment.TickCount64;
		}
		DetectOtp(items);
	}

	private static void DetectOtp(List<Item> items)
	{
		DateTime now = DateTime.Now;
		OtpCode? next = null;
		foreach (Item item in items)
		{
			if (item.Id == _dismissedOtpId || now - item.Time > TimeSpan.FromMinutes(2))
			{
				continue;
			}
			string combined = item.Title + " " + item.Body;
			if (!OtpKeywordRx.IsMatch(combined))
			{
				continue;
			}
			Match m = OtpDigitsRx.Match(combined);
			if (!m.Success)
			{
				continue;
			}
			string digits = new string(m.Groups[2].Value.Where(char.IsDigit).ToArray());
			if (digits.Length < 4 || digits.Length > 8)
			{
				continue;
			}
			if (digits.Length == 4 && (digits.StartsWith("19") || digits.StartsWith("20")))
			{
				continue;
			}
			string display = digits.Length == 6 ? (digits.Substring(0, 3) + " " + digits.Substring(3, 3)) : digits;
			next = new OtpCode(digits, display, item.App, item.Time.AddMinutes(2), item.Id);
			break;
		}
		if (!Equals(next, LatestOtp))
		{
			LatestOtp = next;
			Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Background, () => OtpChanged?.Invoke());
		}
	}

	public static void OpenApp(Item item)
	{
		try
		{
			IReadOnlyList<WindowInfo>? windows = DockWindow.Current?.AllWindows;
			if (windows != null && windows.Count > 0)
			{
				WindowInfo? match = null;
				if (!string.IsNullOrWhiteSpace(item.Aumid))
				{
					match = windows.FirstOrDefault(w => string.Equals(w.AppId, item.Aumid, StringComparison.OrdinalIgnoreCase));
				}
				if ((object)match == null && !string.IsNullOrWhiteSpace(item.App) && !string.Equals(item.App, "Windows", StringComparison.OrdinalIgnoreCase))
				{
					string appLower = item.App.Trim();
					match = windows.FirstOrDefault(w =>
						(w.Path != null && AppsIsland.ProgramName(w.Path).Contains(appLower, StringComparison.OrdinalIgnoreCase))
						|| (w.Path != null && Path.GetFileNameWithoutExtension(w.Path).Equals(appLower, StringComparison.OrdinalIgnoreCase))
						|| w.Title.Contains(appLower, StringComparison.OrdinalIgnoreCase));
				}
				if ((object)match != null)
				{
					AppsIsland.Activate(match);
					return;
				}
			}
			if (!string.IsNullOrWhiteSpace(item.Aumid))
			{
				Process.Start(new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + item.Aumid)
				{
					UseShellExecute = true
				});
			}
		}
		catch (Exception)
		{
		}
	}

	public static void Remove(uint id)
	{
		lock (Gate)
		{
			_cachedItems.RemoveAll(x => x.Id == id);
		}
		try
		{
			UserNotificationListener.Current.RemoveNotification(id);
		}
		catch (Exception)
		{
		}
	}

	public static void ClearAll()
	{
		lock (Gate)
		{
			_cachedItems.Clear();
		}
		try
		{
			UserNotificationListener.Current.ClearNotifications();
		}
		catch (Exception)
		{
		}
	}
}
