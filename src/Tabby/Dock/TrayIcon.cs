using System.Windows.Media;

namespace Tabby.Dock;

public sealed record TrayIcon(string Key, nint Window, uint Id, uint CallbackMessage, uint Version, string Tip, ImageSource? Image);
