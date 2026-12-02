using System;
using System.Windows.Media;

namespace Tabby.Dock;

public sealed record MediaNow(string Title, string Artist, string App, bool Playing, ImageSource? Art, TimeSpan Position, TimeSpan Duration, DateTime At, bool CanPrevious, bool CanNext, bool CanSeek, string AppId = "")
{
	public TimeSpan PositionNow
	{
		get
		{
			TimeSpan timeSpan = (Playing ? (Position + (DateTime.Now - At)) : Position);
			if (!(Duration > TimeSpan.Zero) || !(timeSpan > Duration))
			{
				if (!(timeSpan < TimeSpan.Zero))
				{
					return timeSpan;
				}
				return TimeSpan.Zero;
			}
			return Duration;
		}
	}
}
