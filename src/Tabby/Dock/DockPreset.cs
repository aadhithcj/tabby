using System;

namespace Tabby.Dock;

public sealed record DockPreset(string Name, DockLayout Layout, SavedLook? Colors = null, string LookName = "", bool LookEdited = false, PresetText? Text = null, DateTime? Saved = null);
