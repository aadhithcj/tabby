using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.504")]
internal sealed class _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Inbox_1 : Regex
{
	private sealed class RunnerFactory : RegexRunnerFactory
	{
		private sealed class Runner : RegexRunner
		{
			protected override void Scan(ReadOnlySpan<char> inputSpan)
			{
				while (TryFindNextPossibleStartingPosition(inputSpan) && !TryMatchAtCurrentPosition(inputSpan) && runtextpos != inputSpan.Length)
				{
					runtextpos++;
					if (_003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Utilities.s_hasTimeout)
					{
						CheckTimeout();
					}
				}
			}

			private bool TryFindNextPossibleStartingPosition(ReadOnlySpan<char> inputSpan)
			{
				int num = runtextpos;
				if (num <= inputSpan.Length - 9)
				{
					int num2 = inputSpan.Slice(num).IndexOfAny(_003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Utilities.s_indexOfString_A333245986B9D317E312D82DD89971D36E829F67F2067A1504E196606A1D2884);
					if (num2 >= 0)
					{
						runtextpos = num + num2;
						return true;
					}
				}
				runtextpos = inputSpan.Length;
				return false;
			}

			private bool TryMatchAtCurrentPosition(ReadOnlySpan<char> inputSpan)
			{
				int num = runtextpos;
				int start = num;
				int num2 = 0;
				ReadOnlySpan<char> span = inputSpan.Slice(num);
				if (!_003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Utilities.IsPreWordCharBoundary(inputSpan, num))
				{
					UncaptureUntil(0);
					return false;
				}
				if (!span.StartsWith("Inbox ("))
				{
					UncaptureUntil(0);
					return false;
				}
				num += 7;
				span = inputSpan.Slice(num);
				num2 = num;
				int i;
				for (i = 0; i < 5 && (uint)i < (uint)span.Length && char.IsDigit(span[i]); i++)
				{
				}
				if (i == 0)
				{
					UncaptureUntil(0);
					return false;
				}
				span = span.Slice(i);
				num += i;
				Capture(1, num2, num);
				if (span.IsEmpty || span[0] != ')')
				{
					UncaptureUntil(0);
					return false;
				}
				Capture(0, start, runtextpos = num + 1);
				return true;
				[MethodImpl(MethodImplOptions.AggressiveInlining)]
				void UncaptureUntil(int capturePosition)
				{
					while (Crawlpos() > capturePosition)
					{
						Uncapture();
					}
				}
			}
		}

		protected override RegexRunner CreateInstance()
		{
			return new Runner();
		}
	}

	internal static readonly _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Inbox_1 Instance = new _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Inbox_1();

	private _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Inbox_1()
	{
		pattern = "\\bInbox \\((\\d{1,5})\\)";
		roptions = RegexOptions.None;
		Regex.ValidateMatchTimeout(_003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Utilities.s_defaultTimeout);
		internalMatchTimeout = _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Utilities.s_defaultTimeout;
		factory = new RunnerFactory();
		capsize = 2;
	}
}
