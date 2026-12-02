using System;

namespace Tabby.Dock;

public sealed record Metrics(double Bar, double Pad, double Island, double Radius, double AppButton, double Icon, double Ring, double Gap, double Font)
{
	public const double MinIcon = 12.0;

	public const double MinFont = 9.0;

	public const double MaxFont = 18.0;

	public const double MinIsland = 26.0;

	public const double MaxIsland = 80.0;

	public const double MaxBar = 100.0;

	public const double MinWidth = 40.0;

	public static double WidthOf(IDockLayout s)
	{
		if (!(s.Layout == "Floating") && !(s.BarWidth <= 0.0) && !(s.BarWidth >= 100.0))
		{
			return Math.Clamp(s.BarWidth, 40.0, 100.0) / 100.0;
		}
		return 1.0;
	}

	public static Metrics For(IDockLayout s)
	{
		string size = s.Size;
		(double, double, double, double) tuple;
		if (size == "S")
		{
			tuple = (42.0, 5.0, 5.0, 12.5);
		}
		else
		{
			tuple = ((!(size == "L")) ? (46.0, 5.0, 6.0, 13.0) : (52.0, 5.0, 7.0, 14.0));
		}
		(double, double, double, double) tuple2 = tuple;
		double dip = tuple2.Item1;
		double item = tuple2.Item2;
		double item2 = tuple2.Item3;
		double font = tuple2.Item4;
		size = s.IconSize;
		double num;
		if (size == "S")
		{
			num = 0.55;
		}
		else
		{
			num = ((!(size == "L")) ? 0.64 : 0.72);
		}
		double num2 = num;
		size = s.IconSize;
		if (size == "S")
		{
			num = 0.68;
		}
		else
		{
			num = ((!(size == "L")) ? 0.76 : 0.82);
		}
		double num3 = num;
		if (s.IslandPx > 0.0)
		{
			dip = Math.Clamp(s.IslandPx, 26.0, 80.0);
		}
		dip = Ui.Px(dip);
		item = ((s.BarPx > 0.0) ? ((Ui.Px(Math.Clamp(s.BarPx, dip + 2.0, 100.0)) - dip) / 2.0) : Ui.Px(item));
		double num4 = ((s.IconPx > 0.0) ? Ui.Px(Math.Clamp(s.IconPx, 12.0, dip - 6.0)) : Ui.Px(dip * num2));
		double ring = ((s.IconPx > 0.0) ? Ui.Px(Math.Clamp(num4 * 1.22, 18.0, dip - 4.0)) : Ui.Px(dip * num3));
		if (s.FontPx > 0.0)
		{
			font = Math.Clamp(s.FontPx, 9.0, 18.0);
		}
		return new Metrics(dip + item * 2.0, item, dip, Math.Round(dip * 0.3), Ui.Px(num4 + dip * 0.38), num4, ring, item2, font);
	}
}
