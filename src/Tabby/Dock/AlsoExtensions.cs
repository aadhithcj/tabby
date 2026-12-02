using System;

namespace Tabby.Dock;

internal static class AlsoExtensions
{
	public static T Also<T>(this T value, Action<T> act)
	{
		act(value);
		return value;
	}
}
