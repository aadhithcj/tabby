using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.504")]
internal sealed class _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__PercentOf_3 : Regex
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
				if (num <= inputSpan.Length - 6 && num == 0)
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
				int num3 = 0;
				int num4 = 0;
				int num5 = 0;
				int num6 = 0;
				int num7 = 0;
				int num8 = 0;
				int num9 = 0;
				int num10 = 0;
				int num11 = 0;
				int num12 = 0;
				int num13 = 0;
				int num14 = 0;
				int num15 = 0;
				ReadOnlySpan<char> span = inputSpan.Slice(num);
				if (num != 0)
				{
					UncaptureUntil(0);
					return false;
				}
				num8 = num;
				int i;
				for (i = 0; (uint)i < (uint)span.Length && char.IsWhiteSpace(span[i]); i++)
				{
				}
				span = span.Slice(i);
				num += i;
				num9 = num;
				while (true)
				{
					num4 = Crawlpos();
					num2 = num;
					num10 = num;
					int j;
					for (j = 0; (uint)j < (uint)span.Length; j++)
					{
						char c;
						if (!(((c = span[j]) < '\u0080') ? (("\0\0䀀Ͽ\0\0\0\0"[(int)c >> 4] & (1 << (c & 0xF))) != 0) : RegexRunner.CharInClass(c, "\0\u0002\u0001./\t")))
						{
							break;
						}
					}
					if (j != 0)
					{
						span = span.Slice(j);
						num += j;
						num11 = num;
						num10++;
						while (true)
						{
							num5 = Crawlpos();
							Capture(1, num2, num);
							int k;
							for (k = 0; (uint)k < (uint)span.Length && char.IsWhiteSpace(span[k]); k++)
							{
							}
							span = span.Slice(k);
							num += k;
							if (!span.IsEmpty && span[0] == '%')
							{
								int l;
								for (l = 1; (uint)l < (uint)span.Length && char.IsWhiteSpace(span[l]); l++)
								{
								}
								span = span.Slice(l);
								num += l;
								if ((uint)span.Length >= 2u && span.StartsWith("of", StringComparison.OrdinalIgnoreCase))
								{
									num += 2;
									span = inputSpan.Slice(num);
									num12 = num;
									int m;
									for (m = 0; (uint)m < (uint)span.Length && char.IsWhiteSpace(span[m]); m++)
									{
									}
									if (m != 0)
									{
										span = span.Slice(m);
										num += m;
										num13 = num;
										num12++;
										while (true)
										{
											num6 = Crawlpos();
											num3 = num;
											num14 = num;
											int num16 = span.IndexOf('\n');
											if (num16 < 0)
											{
												num16 = span.Length;
											}
											if (num16 != 0)
											{
												span = span.Slice(num16);
												num += num16;
												num15 = num;
												num14++;
												while (true)
												{
													num7 = Crawlpos();
													Capture(2, num3, num);
													if (num < inputSpan.Length - 1 || ((uint)num < (uint)inputSpan.Length && inputSpan[num] != '\n'))
													{
														UncaptureUntil(num7);
														if (_003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Utilities.s_hasTimeout)
														{
															CheckTimeout();
														}
														if (num14 >= num15)
														{
															break;
														}
														num = --num15;
														span = inputSpan.Slice(num);
														continue;
													}
													runtextpos = num;
													Capture(0, start, num);
													return true;
												}
											}
											UncaptureUntil(num6);
											if (_003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Utilities.s_hasTimeout)
											{
												CheckTimeout();
											}
											if (num12 >= num13 || (num13 = inputSpan.Slice(num12, num13 - num12).LastIndexOfAnyExcept('\n')) < 0)
											{
												break;
											}
											num13 += num12;
											num = num13;
											span = inputSpan.Slice(num);
										}
									}
								}
							}
							UncaptureUntil(num5);
							if (_003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Utilities.s_hasTimeout)
							{
								CheckTimeout();
							}
							if (num10 >= num11)
							{
								break;
							}
							num = --num11;
							span = inputSpan.Slice(num);
						}
					}
					UncaptureUntil(num4);
					if (_003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Utilities.s_hasTimeout)
					{
						CheckTimeout();
					}
					if (num8 >= num9)
					{
						break;
					}
					num = --num9;
					span = inputSpan.Slice(num);
				}
				UncaptureUntil(0);
				return false;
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

	internal static readonly _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__PercentOf_3 Instance = new _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__PercentOf_3();

	private _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__PercentOf_3()
	{
		pattern = "^\\s*([\\d.]+)\\s*%\\s*of\\s+(.+)$";
		roptions = RegexOptions.IgnoreCase;
		Regex.ValidateMatchTimeout(_003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Utilities.s_defaultTimeout);
		internalMatchTimeout = _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Utilities.s_defaultTimeout;
		factory = new RunnerFactory();
		capsize = 3;
	}
}
