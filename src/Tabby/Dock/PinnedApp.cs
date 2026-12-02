namespace Tabby.Dock;

public sealed record PinnedApp(string Name, string Launch, string? Path, string? AppId = null);
