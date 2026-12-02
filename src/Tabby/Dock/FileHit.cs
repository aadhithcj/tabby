using System;

namespace Tabby.Dock;

public sealed record FileHit(string Path, string Name, bool Folder, DateTime Modified);
