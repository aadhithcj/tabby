using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Tabby.Dock;

public static class TodoParse
{
	private const RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

	private static readonly string[] Days = new string[7] { "sunday", "monday", "tuesday", "wednesday", "thursday", "friday", "saturday" };

	private static readonly string[] Months = new string[12]
	{
		"jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct",
		"nov", "dec"
	};

	private const string DayName = "(?:sun|mon|tues?|wed(?:nes)?|thu(?:rs?)?|fri|sat(?:ur)?)(?:day)?";

	private const string FullDay = "(?:sunday|monday|tuesday|wednesday|thursday|friday|saturday)";

	private const string MonthName = "(?:jan(?:uary)?|feb(?:ruary)?|mar(?:ch)?|apr(?:il)?|may|june?|july?|aug(?:ust)?|sep(?:t(?:ember)?)?|oct(?:ober)?|nov(?:ember)?|dec(?:ember)?)";

	private const string B = "(?<![\\p{L}\\d])";

	private const string E = "(?![\\p{L}\\d'’])";

	private static readonly Regex Repeat = new Regex("(?<![\\p{L}\\d])(?:every\\s+(?<u>day|week|month|weekday|(?:sunday|monday|tuesday|wednesday|thursday|friday|saturday)|(?:sun|mon|tues?|wed(?:nes)?|thu(?:rs?)?|fri|sat(?:ur)?)(?:day)?)|(?<u>daily|weekly|monthly|weekdays)|כל\\s+(?<he>יום|שבוע|חודש))(?![\\p{L}\\d'’])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly Regex In = new Regex("(?<![\\p{L}\\d])in\\s+(?<n>\\d{1,3}|an?|one|two|three)\\s+(?<u>min(?:ute)?s?|h(?:ou)?rs?|hours?|days?|weeks?|months?)(?![\\p{L}\\d'’])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly Regex Word = new Regex("(?<![\\p{L}\\d])(?<w>today|tonight|tomorrow|tmrw|tmr|tomorow|day after tomorrow|next week|this weekend|on the weekend|היום|הערב|מחרתיים|מחר)(?![\\p{L}\\d'’])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly Regex NextDay = new Regex("(?<![\\p{L}\\d])(?:(?<next>next|this|on)\\s+)?(?<d>(?:sunday|monday|tuesday|wednesday|thursday|friday|saturday)|(?:sun|mon|tues?|wed(?:nes)?|thu(?:rs?)?|fri|sat(?:ur)?)(?:day)?)(?![\\p{L}\\d'’])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly Regex Numeric = new Regex("(?<![\\p{L}\\d])(?:(?<d>\\d{1,2})/(?<m>\\d{1,2})(?:/(?<y>\\d{2,4}))?|(?<d>\\d{1,2})\\.(?<m>\\d{1,2})\\.(?<y>\\d{2,4}))(?![\\p{L}\\d'’])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly Regex DayMonth = new Regex("(?<![\\p{L}\\d])(?:on\\s+)?(?:(?<d>\\d{1,2})(?:st|nd|rd|th)?\\s+(?<m>(?:jan(?:uary)?|feb(?:ruary)?|mar(?:ch)?|apr(?:il)?|may|june?|july?|aug(?:ust)?|sep(?:t(?:ember)?)?|oct(?:ober)?|nov(?:ember)?|dec(?:ember)?))|(?<m>(?:jan(?:uary)?|feb(?:ruary)?|mar(?:ch)?|apr(?:il)?|may|june?|july?|aug(?:ust)?|sep(?:t(?:ember)?)?|oct(?:ober)?|nov(?:ember)?|dec(?:ember)?))\\s+(?<d>\\d{1,2})(?:st|nd|rd|th)?)(?![\\p{L}\\d'’])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly Regex Clock = new Regex("(?<![\\p{L}\\d])(?:at\\s+|@\\s*|ב-?)?(?<h>\\d{1,2})(?::(?<min>\\d{2}))?\\s*(?<ap>am|pm|a\\.m\\.|p\\.m\\.)(?![\\p{L}\\d'’])|(?<![\\p{L}\\d])(?:at\\s+|@\\s*|ב-?)?(?<h>\\d{1,2}):(?<min>\\d{2})(?![\\p{L}\\d'’])|(?<![\\p{L}\\d])(?:at|@)\\s*(?<h>\\d{1,2})(?![\\p{L}\\d'’])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly Regex Part = new Regex("(?<![\\p{L}\\d])(?:at\\s+|in the\\s+|this\\s+)?(?<p>noon|midnight|morning|afternoon|evening|בבוקר|בצהריים|בערב)(?![\\p{L}\\d'’])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly Regex Bang = new Regex("(?<=\\s)!{1,3}(?=\\s)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	public static TodoParsed Parse(string raw, ICollection<string>? ignore = null, DateTime? now = null)
	{
		DateTime t = now ?? DateTime.Now;
		string s = " " + raw.Trim() + " ";
		bool important = false;
		string text = null;
		DateTime? dateTime = null;
		int? num = null;
		int? num2 = null;
		bool flag = false;
		if (on("important") && Bang.IsMatch(s))
		{
			important = true;
			s = Bang.Replace(s, " ");
		}
		List<string> kept = new List<string>();
		if (!on("repeat"))
		{
			s = Repeat.Replace(s, Keep);
		}
		if (on("repeat"))
		{
			Match match = Take(ref s, Repeat);
			if (match != null)
			{
				string text2 = (match.Groups["u"].Success ? match.Groups["u"].Value : match.Groups["he"].Value).ToLowerInvariant();
				string text3;
				switch (text2)
				{
				case "day":
				case "יום":
				case "daily":
					text3 = "day";
					break;
				case "week":
				case "שבוע":
				case "weekly":
					text3 = "week";
					break;
				case "month":
				case "חודש":
				case "monthly":
					text3 = "month";
					break;
				case "weekday":
				case "weekdays":
					text3 = "weekday";
					break;
				default:
				{
					int? num3 = DayIndex(text2);
					text3 = ((!num3.HasValue) ? null : ("week:" + num3.GetValueOrDefault()));
					break;
				}
				}
				text = text3;
				if (text != null && text.StartsWith("week:"))
				{
					dateTime = NextWeekday(t.Date, int.Parse(text.Substring(5)), allowToday: true);
				}
			}
		}
		if (on("date"))
		{
			Match match2 = Take(ref s, In);
			if (match2 != null)
			{
				string text4 = match2.Groups["n"].Value.ToLowerInvariant();
				int num4;
				switch (text4)
				{
				case "a":
				case "an":
				case "one":
					num4 = 1;
					break;
				case "two":
					num4 = 2;
					break;
				case "three":
					num4 = 3;
					break;
				default:
					num4 = int.Parse(text4, CultureInfo.InvariantCulture);
					break;
				}
				int num5 = num4;
				string text5 = match2.Groups["u"].Value.ToLowerInvariant();
				if (text5.StartsWith("min"))
				{
					DateTime dateTime2 = t.AddMinutes(num5);
					dateTime = dateTime2.Date;
					num = dateTime2.Hour;
					num2 = dateTime2.Minute;
				}
				else if (!text5.StartsWith('h'))
				{
					if (text5.StartsWith("day"))
					{
						dateTime = t.Date.AddDays(num5);
					}
					else
					{
						dateTime = ((!text5.StartsWith("week")) ? new DateTime?(t.Date.AddMonths(num5)) : new DateTime?(t.Date.AddDays(7 * num5)));
					}
				}
				else
				{
					DateTime dateTime3 = t.AddHours(num5);
					dateTime = dateTime3.Date;
					num = dateTime3.Hour;
					num2 = dateTime3.Minute;
				}
			}
			if (!dateTime.HasValue || text != null)
			{
				Match match3 = Take(ref s, Word);
				if (match3 != null)
				{
					switch (match3.Groups["w"].Value.ToLowerInvariant())
					{
					case "היום":
					case "today":
						dateTime = t.Date;
						break;
					case "הערב":
					case "tonight":
						dateTime = t.Date;
						if (!num.HasValue)
						{
							num = 20;
							num2 = 0;
							flag = true;
						}
						break;
					case "מחרתיים":
					case "day after tomorrow":
						dateTime = t.Date.AddDays(2.0);
						break;
					case "next week":
						dateTime = NextWeekday(t.Date.AddDays(1.0), 1, allowToday: true);
						break;
					case "this weekend":
					case "on the weekend":
						dateTime = NextWeekday(t.Date, 6, allowToday: true);
						break;
					default:
						dateTime = t.Date.AddDays(1.0);
						break;
					}
				}
				else
				{
					Match match4 = Take(ref s, DayMonth);
					if (match4 != null)
					{
						int? num3 = Month(match4.Groups["m"].Value);
						if (num3.HasValue)
						{
							int valueOrDefault = num3.GetValueOrDefault();
							if (int.TryParse(match4.Groups["d"].Value, out var result) && Valid(t.Year, valueOrDefault, result))
							{
								dateTime = Ahead(new DateTime(t.Year, valueOrDefault, result), t);
								goto IL_098f;
							}
						}
					}
					Match match5 = Take(ref s, Numeric, (Match m2) => Valid(Year(m2, t), int.Parse(m2.Groups["m"].Value), int.Parse(m2.Groups["d"].Value)));
					if (match5 != null)
					{
						DateTime dateTime4 = new DateTime(Year(match5, t), int.Parse(match5.Groups["m"].Value), int.Parse(match5.Groups["d"].Value));
						dateTime = (match5.Groups["y"].Success ? dateTime4 : Ahead(dateTime4, t));
					}
					else
					{
						Match match6 = Take(ref s, NextDay, (Match m3) => m3.Groups["next"].Success || Regex.IsMatch(m3.Groups["d"].Value, "(?:sunday|monday|tuesday|wednesday|thursday|friday|saturday)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) || IsLastWord(s, m3));
						if (match6 != null)
						{
							int valueOrDefault2 = DayIndex(match6.Groups["d"].Value.ToLowerInvariant()).GetValueOrDefault();
							dateTime = NextWeekday(t.Date, valueOrDefault2, allowToday: false);
						}
					}
				}
			}
			goto IL_098f;
		}
		goto IL_0bba;
		IL_098f:
		Match match7 = Take(ref s, Clock);
		if (match7 != null)
		{
			int num6 = int.Parse(match7.Groups["h"].Value, CultureInfo.InvariantCulture);
			int num7 = (match7.Groups["min"].Success ? int.Parse(match7.Groups["min"].Value, CultureInfo.InvariantCulture) : 0);
			string text6 = match7.Groups["ap"].Value.ToLowerInvariant().Replace(".", "");
			if (text6 == "pm" && num6 < 12)
			{
				num6 += 12;
			}
			if (text6 == "am" && num6 == 12)
			{
				num6 = 0;
			}
			if (text6.Length == 0 && !match7.Groups["min"].Success && num6 >= 1 && num6 <= 7)
			{
				num6 += 12;
			}
			if (num6 >= 0 && num6 < 24 && num7 >= 0 && num7 < 60)
			{
				num = num6;
				num2 = num7;
			}
		}
		else
		{
			Match match8 = Take(ref s, Part);
			if (match8 != null)
			{
				flag = true;
				(int, int) tuple;
				switch (match8.Groups["p"].Value.ToLowerInvariant())
				{
				case "noon":
				case "בצהריים":
					tuple = (12, 0);
					break;
				case "midnight":
					tuple = (23, 59);
					break;
				case "morning":
				case "בבוקר":
					tuple = (9, 0);
					break;
				case "afternoon":
					tuple = (15, 0);
					break;
				default:
					tuple = (19, 0);
					break;
				}
				(int, int) tuple2 = tuple;
				int? num3 = tuple2.Item1;
				int? num8 = tuple2.Item2;
				num = num3;
				num2 = num8;
			}
		}
		goto IL_0bba;
		IL_0bba:
		string input = Regex.Replace(s, "\\s{2,}", " ").Trim().TrimEnd(new char[3] { ',', '-', '–' })
			.Trim();
		input = Regex.Replace(input, "\u0001([a-z])\u0001", (Match m) => kept[m.Groups[1].Value[0] - 97]);
		if (input.Length == 0)
		{
			return new TodoParsed(raw.Trim(), null, HasTime: false, Important: false, null);
		}
		DateTime? dateTime5 = null;
		if (dateTime.HasValue || num.HasValue)
		{
			dateTime5 = (dateTime ?? t.Date).AddHours(num.GetValueOrDefault()).AddMinutes(num2.GetValueOrDefault());
			if (!dateTime.HasValue && dateTime5 < t)
			{
				dateTime5 = dateTime5.Value.AddDays(1.0);
			}
			if (flag)
			{
				DateTime? dateTime6 = dateTime5;
				DateTime dateTime7 = t;
				if (dateTime6.HasValue && dateTime6.GetValueOrDefault() < dateTime7 && dateTime5.Value.Date == t.Date)
				{
					dateTime5 = t.Date;
					num = null;
				}
			}
			if (text == "weekday")
			{
				while (true)
				{
					DayOfWeek dayOfWeek = dateTime5.Value.DayOfWeek;
					if ((dayOfWeek != DayOfWeek.Sunday && dayOfWeek != DayOfWeek.Saturday) || 1 == 0)
					{
						break;
					}
					dateTime5 = dateTime5.Value.AddDays(1.0);
				}
			}
		}
		if (text != null && !dateTime5.HasValue)
		{
			dateTime5 = t.Date;
		}
		return new TodoParsed(input, dateTime5, num.HasValue, important, text);
		string Keep(Match m)
		{
			kept.Add(m.Value);
			return $"\u0001{(char)(ushort)(97 + kept.Count - 1)}\u0001";
		}
		bool on(string kind)
		{
			if (ignore != null)
			{
				return !ignore.Contains(kind);
			}
			return true;
		}
	}

	public static DateTime Next(DateTime from, string repeat, bool hasTime)
	{
		DateTime now = DateTime.Now;
		DateTime dateTime = step(from);
		while (hasTime ? (dateTime <= now) : (dateTime.Date <= now.Date))
		{
			dateTime = step(dateTime);
		}
		return dateTime;
		DateTime step(DateTime d)
		{
			return repeat switch
			{
				"day" => d.AddDays(1.0), 
				"month" => d.AddMonths(1), 
				"weekday" => d.AddDays((d.DayOfWeek == DayOfWeek.Friday) ? 3 : ((d.DayOfWeek != DayOfWeek.Saturday) ? 1 : 2)), 
				_ => d.AddDays(7.0), 
			};
		}
	}

	public static string Describe(DateTime due, bool hasTime)
	{
		DateTime today = DateTime.Today;
		string text;
		switch ((due.Date - today).Days)
		{
		case 0:
			text = "Today";
			break;
		case 1:
			text = "Tomorrow";
			break;
		case -1:
			text = "Yesterday";
			break;
		case 2:
		case 3:
		case 4:
		case 5:
		case 6:
			text = due.ToString("dddd", CultureInfo.CurrentCulture);
			break;
		default:
			text = due.ToString((due.Year == today.Year) ? "ddd d MMM" : "d MMM yyyy", CultureInfo.CurrentCulture);
			break;
		}
		string text2 = text;
		if (!hasTime)
		{
			return text2;
		}
		return text2 + ", " + due.ToString("t", CultureInfo.CurrentCulture);
	}

	public static string DescribeRepeat(string repeat)
	{
		switch (repeat)
		{
		case "day":
			return "Every day";
		case "week":
			return "Every week";
		case "month":
			return "Every month";
		case "weekday":
			return "Weekdays";
		default:
		{
			if (repeat.StartsWith("week:") && int.TryParse(repeat.Substring(5), out var result))
			{
				return "Every " + CultureInfo.CurrentCulture.DateTimeFormat.GetDayName((DayOfWeek)result);
			}
			return "Repeats";
		}
		}
	}

	private static Match? Take(ref string s, Regex rx, Func<Match, bool>? accept = null)
	{
		foreach (Match item in rx.Matches(s))
		{
			if (accept == null || accept(item))
			{
				s = s.Substring(0, item.Index) + " " + s.Substring(item.Index + item.Length);
				return item;
			}
		}
		return null;
	}

	private static bool IsLastWord(string s, Match m)
	{
		return s.Substring(m.Index + m.Length).Trim().TrimEnd('!')
			.Trim()
			.Length == 0;
	}

	private static int? DayIndex(string word)
	{
		word = word.ToLowerInvariant();
		for (int i = 0; i < 7; i++)
		{
			if (Days[i].StartsWith(word.Substring(0, Math.Min(3, word.Length))))
			{
				return i;
			}
		}
		return null;
	}

	private static int? Month(string word)
	{
		string text = word.ToLowerInvariant();
		for (int i = 0; i < 12; i++)
		{
			if (text.StartsWith(Months[i]))
			{
				return i + 1;
			}
		}
		return null;
	}

	private static int Year(Match m, DateTime t)
	{
		if (!m.Groups["y"].Success)
		{
			return t.Year;
		}
		int num = int.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture);
		if (num >= 100)
		{
			return num;
		}
		return 2000 + num;
	}

	private static bool Valid(int y, int m, int d)
	{
		if (m >= 1 && m <= 12 && d >= 1 && y > 2000 && y < 2200)
		{
			return d <= DateTime.DaysInMonth(y, m);
		}
		return false;
	}

	private static DateTime Ahead(DateTime d, DateTime t)
	{
		if (!(d.Date < t.Date))
		{
			return d;
		}
		return d.AddYears(1);
	}

	private static DateTime NextWeekday(DateTime from, int day, bool allowToday)
	{
		int num = (int)(day - from.DayOfWeek + 7) % 7;
		if (num == 0 && !allowToday)
		{
			num = 7;
		}
		return from.AddDays(num);
	}
}
