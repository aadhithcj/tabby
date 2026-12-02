using System.Collections.Generic;

namespace Tabby.Dock;

public sealed record PresetUndo(DockPreset Main, Dictionary<string, ScreenDock> Screens, SavedLook? Yours);
