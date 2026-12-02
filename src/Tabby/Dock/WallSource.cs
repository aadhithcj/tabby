using System.Windows.Media;

namespace Tabby.Dock;

internal readonly record struct WallSource(string? Path, string Style, Color Background, Win32.Rect Canvas, string Signature);
