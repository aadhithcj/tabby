using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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

	public sealed record Item(uint Id, string App, string Title, string Body, DateTime Time);

	public static async Task<(AccessState State, List<Item> Items)> ReadAsync()
	{
		try
		{
			UserNotificationListener listener = UserNotificationListener.Current;
			UserNotificationListenerAccessStatus status = await listener.RequestAccessAsync();
			if (status != UserNotificationListenerAccessStatus.Allowed)
			{
				return ((status == UserNotificationListenerAccessStatus.Denied) ? AccessState.Denied : AccessState.Unavailable, new List<Item>());
			}
			IReadOnlyList<UserNotification> raw = await listener.GetNotificationsAsync(NotificationKinds.Toast);
			List<Item> list = new List<Item>(raw.Count);
			foreach (UserNotification n in raw.OrderByDescending(x => x.CreationTime))
			{
				string app = "";
				try
				{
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
				list.Add(new Item(n.Id, app, title, body, n.CreationTime.LocalDateTime));
			}
			return (AccessState.Allowed, list);
		}
		catch (UnauthorizedAccessException)
		{
			return (AccessState.Denied, new List<Item>());
		}
		catch (Exception)
		{
			return (AccessState.Unavailable, new List<Item>());
		}
	}

	public static void Remove(uint id)
	{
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
		try
		{
			UserNotificationListener.Current.ClearNotifications();
		}
		catch (Exception)
		{
		}
	}
}
