namespace Tabby.Dock;

public sealed record UpdateManifest(string Version, string Zip, string Sha256 = "", long Size = 0L, string Notes = "", string MovedTo = "");
