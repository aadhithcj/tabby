using System;
using System.CodeDom.Compiler;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Text.RegularExpressions.Generated;

namespace Tabby.Dock;

public static class QuickMath
{
	private sealed class Parser(string s)
	{
		private int _i;

		public bool Done => _i >= s.Length;

		public void Skip()
		{
			while (_i < s.Length && char.IsWhiteSpace(s[_i]))
			{
				_i++;
			}
		}

		private bool Eat(params char[] cs)
		{
			Skip();
			if (_i < s.Length && cs.Contains(s[_i]))
			{
				_i++;
				return true;
			}
			return false;
		}

		private char Peek()
		{
			Skip();
			if (_i >= s.Length)
			{
				return '\0';
			}
			return s[_i];
		}

		public (double, bool) Expr()
		{
			var (num, item) = Term();
			while (true)
			{
				char c = Peek();
				if ((c != '+' && c != '-') || 1 == 0)
				{
					break;
				}
				bool flag = s[_i++] == '+';
				(double, bool) tuple2 = Term();
				var (num2, _) = tuple2;
				if (tuple2.Item2)
				{
					num2 = num * num2;
				}
				num = (flag ? (num + num2) : (num - num2));
				item = false;
			}
			return (num, item);
		}

		private (double, bool) Term()
		{
			var (num, item) = Power();
			while (true)
			{
				bool flag;
				switch (Peek())
				{
				case '*':
				case '/':
				case 'X':
				case 'x':
				case '×':
				case '÷':
					flag = true;
					break;
				default:
					flag = false;
					break;
				}
				if (!flag)
				{
					break;
				}
				char c = s[_i++];
				double item2 = Power().Item1;
				flag = ((c == '/' || c == '÷') ? true : false);
				num = (flag ? (num / item2) : (num * item2));
				item = false;
			}
			return (num, item);
		}

		private (double, bool) Power()
		{
			var (num, item) = Unary();
			if (!Eat('^'))
			{
				return (num, item);
			}
			double item2 = Power().Item1;
			return (Math.Pow(num, item2), false);
		}

		private (double, bool) Unary()
		{
			if (Eat('-'))
			{
				var (num, item) = Unary();
				return (0.0 - num, item);
			}
			if (Eat('+'))
			{
				return Unary();
			}
			double num2 = Atom();
			if (!Eat('%'))
			{
				return (num2, false);
			}
			return (num2 / 100.0, true);
		}

		private double Atom()
		{
			if (Eat('('))
			{
				double item = Expr().Item1;
				if (!Eat(')'))
				{
					throw new FormatException();
				}
				return item;
			}
			Skip();
			int i = _i;
			while (_i < s.Length && (char.IsAsciiDigit(s[_i]) || s[_i] == '.'))
			{
				_i++;
			}
			if (_i == i)
			{
				throw new FormatException();
			}
			if (!double.TryParse(s.AsSpan(i, _i - i), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var result))
			{
				throw new FormatException();
			}
			return result;
		}
	}

	public static bool TryEval(string text, out double value)
	{
		value = 0.0;
		string text2 = text.Trim().TrimStart('=').Trim();
		if (text2.Length < 2 || text2.Length > 120 || !text2.Any(char.IsAsciiDigit))
		{
			return false;
		}
		text2 = Thousands().Replace(text2, "$1$2");
		Match match = PercentOf().Match(text2);
		if (match != null && match.Success)
		{
			text2 = $"({match.Groups[1].Value}/100)*({match.Groups[2].Value})";
		}
		if (!text2.Any((char c) =>
		{
			switch (c)
			{
			case '%':
			case '(':
			case '*':
			case '+':
			case '-':
			case '/':
			case 'X':
			case '^':
			case 'x':
			case '×':
			case '÷':
				return true;
			default:
				return false;
			}
		}))
		{
			return false;
		}
		Parser parser = new Parser(text2);
		try
		{
			double item = parser.Expr().Item1;
			parser.Skip();
			if (!parser.Done || double.IsNaN(item) || double.IsInfinity(item))
			{
				return false;
			}
			value = item;
			return true;
		}
		catch (FormatException)
		{
			return false;
		}
	}

	public static string Show(double v)
	{
		return Clean(v).ToString("#,0.##########", CultureInfo.CurrentCulture);
	}

	public static string Copy(double v)
	{
		return Clean(v).ToString("0.##########", CultureInfo.CurrentCulture);
	}

	private static double Clean(double v)
	{
		if (!(Math.Abs(v) < 1000000000000000.0))
		{
			return v;
		}
		return Math.Round(v, 10);
	}

	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.504")]
	private static Regex Thousands()
	{
		return _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Thousands_2.Instance;
	}

	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.504")]
	private static Regex PercentOf()
	{
		return _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__PercentOf_3.Instance;
	}
}
