using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Tabby.Dock;

internal sealed class StatusChipIsland : IslandButton, IDisposable
{
	private readonly Metrics _m;

	private readonly Ellipse _dot;

	private readonly TextBlock _glyph;

	private readonly TextBlock _label;

	private readonly DispatcherTimer _expiry;

	private string? _copiedLabel;

	private long _copiedUntil;

	public StatusChipIsland(Metrics m)
		: base(m)
	{
		_m = m;
		_dot = new Ellipse
		{
			Width = 6.0,
			Height = 6.0,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
		};
		_glyph = Ui.Icon("\ue720", Math.Round(m.Icon * 0.68), "Text");
		_glyph.VerticalAlignment = VerticalAlignment.Center;
		_glyph.Margin = new Thickness(0.0, 0.0, 6.0, 0.0);
		_label = Ui.DockLabel("", m.Font - 1.5, "Text", bold: true);
		_label.VerticalAlignment = VerticalAlignment.Center;
		_label.MaxWidth = 136.0;
		StackPanel row = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(Math.Round(m.Island * 0.24), 0.0, Math.Round(m.Island * 0.24), 0.0),
			IsHitTestVisible = false
		};
		row.Children.Add(_dot);
		row.Children.Add(_glyph);
		row.Children.Add(_label);
		Body.Children.Add(row);
		ToolTipService.SetInitialShowDelay(this, 600);
		_expiry = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(5L)
		};
		_expiry.Tick += (_, _) => Update();
		PrivacyWatch.Changed += Update;
		Notifications.OtpChanged += Update;
		Update();
	}

	private void Update()
	{
		Notifications.OtpCode? otp = Notifications.LatestOtp;
		if (otp != null && DateTime.Now >= otp.ExpiresAt)
		{
			Notifications.ClearExpiredOtp();
			otp = null;
		}
		long now = Environment.TickCount64;
		if (_copiedLabel != null && now < _copiedUntil)
		{
			Brush okBrush = Frozen("#34D399");
			_dot.Fill = okBrush;
			_glyph.Text = "\ue73e";
			_glyph.Foreground = okBrush;
			_label.Text = _copiedLabel;
			ShowChip(true);
			_expiry.Start();
			return;
		}
		_copiedLabel = null;
		if (otp != null)
		{
			Brush otpBrush = Frozen("#4CC3FF");
			_dot.Fill = otpBrush;
			_glyph.Text = "\ue8d7";
			_glyph.Foreground = otpBrush;
			_label.Text = otp.Display;
			ToolTip = Ui.Tip("Copy code " + otp.Display, "From " + otp.App, "Click to copy");
			ShowChip(true);
			_expiry.Start();
			return;
		}
		PrivacyWatch.State priv = PrivacyWatch.Current;
		if (priv.HasAny)
		{
			bool cam = priv.Camera.Count > 0;
			bool mic = priv.Microphone.Count > 0;
			Brush privBrush = Frozen(cam ? "#34D399" : "#F59E0B");
			_dot.Fill = privBrush;
			_glyph.Text = (cam && !mic) ? "\ue714" : "\ue720";
			_glyph.Foreground = privBrush;
			List<string> apps = priv.Camera.Concat(priv.Microphone).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			string who = apps.Count > 0 ? apps[0] : (cam ? "Camera" : "Mic");
			if (apps.Count > 1)
			{
				who += $" +{apps.Count - 1}";
			}
			_label.Text = who;
			string kind = (cam && mic) ? "Camera & microphone in use" : (cam ? "Camera in use" : "Microphone in use");
			ToolTip = Ui.Tip(kind, string.Join(", ", apps), "Click to open privacy settings");
			ShowChip(true);
			_expiry.Stop();
			return;
		}
		_expiry.Stop();
		ShowChip(false);
	}

	private void ShowChip(bool on)
	{
		Visibility want = on ? Visibility.Visible : Visibility.Collapsed;
		Thickness wantMargin = (on && !ThemeManager.MinimalFor(this)) ? new Thickness(_m.Gap, 0.0, 0.0, 0.0) : new Thickness(0.0);
		if (Margin != wantMargin)
		{
			Margin = wantMargin;
		}
		if (Visibility != want)
		{
			Visibility = want;
		}
	}

	private static Brush Frozen(string hex)
	{
		SolidColorBrush brush = new SolidColorBrush(ThemeManager.Hex(hex));
		brush.Freeze();
		return brush;
	}

	protected override void OnClick()
	{
		Notifications.OtpCode? otp = Notifications.LatestOtp;
		if (otp != null)
		{
			try
			{
				Clipboard.SetText(otp.Raw);
				_copiedLabel = "Copied " + otp.Display;
				_copiedUntil = Environment.TickCount64 + 1400;
			}
			catch (Exception)
			{
			}
			Notifications.DismissOtp();
			Update();
			return;
		}
		PrivacyWatch.State priv = PrivacyWatch.Current;
		if (priv.HasAny)
		{
			SystemState.Open(priv.Camera.Count > 0 && priv.Microphone.Count == 0
				? "ms-settings:privacy-webcam"
				: "ms-settings:privacy-microphone");
		}
	}

	public void Dispose()
	{
		_expiry.Stop();
		PrivacyWatch.Changed -= Update;
		Notifications.OtpChanged -= Update;
	}
}
