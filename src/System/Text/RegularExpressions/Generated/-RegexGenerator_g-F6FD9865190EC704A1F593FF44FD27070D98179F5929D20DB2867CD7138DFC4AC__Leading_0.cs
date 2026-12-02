using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.504")]
internal sealed class _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Leading_0 : Regex
{
	private sealed class RunnerFactory : RegexRunnerFactory
	{
		private sealed class Runner : RegexRunner
		{
			protected override void Scan(ReadOnlySpan<char> inputSpan)
			{
				if (TryFindNextPossibleStartingPosition(inputSpan) && !TryMatchAtCurrentPosition(inputSpan))
				{
					runtextpos = inputSpan.Length;
				}
			}

			private bool TryFindNextPossibleStartingPosition(ReadOnlySpan<char> inputSpan)
			{
				int num = runtextpos;
				if (num <= inputSpan.Length - 4 && num == 0)
				{
					return true;
				}
				runtextpos = inputSpan.Length;
				return false;
			}

			private bool TryMatchAtCurrentPosition(ReadOnlySpan<char> inputSpan)
			{
				int num = runtextpos;
				int start = num;
				int num2 = 0;
				ReadOnlySpan<char> readOnlySpan = inputSpan.Slice(num);
				if (num != 0)
				{
					UncaptureUntil(0);
					return false;
				}
				char c;
				if (readOnlySpan.IsEmpty || (((c = readOnlySpan[0]) != '(') & (c != '[')))
				{
					UncaptureUntil(0);
					return false;
				}
				num++;
				readOnlySpan = inputSpan.Slice(num);
				num2 = num;
				int i;
				for (i = 0; i < 4 && (uint)i < (uint)readOnlySpan.Length && char.IsDigit(readOnlySpan[i]); i++)
				{
				}
				if (i == 0)
				{
					UncaptureUntil(0);
					return false;
				}
				readOnlySpan = readOnlySpan.Slice(i);
				num += i;
				Capture(1, num2, num);
				if (!readOnlySpan.IsEmpty && readOnlySpan[0] == '+')
				{
					readOnlySpan = readOnlySpan.Slice(1);
					num++;
				}
				if ((uint)readOnlySpan.Length < 2u || (((c = readOnlySpan[0]) != ')') & (c != ']')) || !char.IsWhiteSpace(readOnlySpan[1]))
				{
					UncaptureUntil(0);
					return false;
				}
				Capture(0, start, runtextpos = num + 2);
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

	internal static readonly _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Leading_0 Instance = new _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Leading_0();

	private _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Leading_0()
	{
		pattern = "^[\\(\\[](\\d{1,4})\\+?[\\)\\]]\\s";
		roptions = RegexOptions.None;
		Regex.ValidateMatchTimeout(_003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Utilities.s_defaultTimeout);
		internalMatchTimeout = _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Utilities.s_defaultTimeout;
		factory = new RunnerFactory();
		capsize = 2;
	}
}
