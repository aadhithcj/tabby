namespace Tabby.Dock;

public sealed record WindowInfo(nint Handle, string Title, string? Path, bool Minimized, nint Monitor = 0, string? AppId = null);
