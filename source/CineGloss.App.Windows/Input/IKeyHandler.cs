using Windows.System;

namespace CineGloss.App.Windows.Input;

/// <summary>A page's own keyboard shortcuts, shared by real key presses and the test input pipe.</summary>
internal interface IKeyHandler
{
    /// <summary>Handles one key press; returns whether the page used it.</summary>
    bool HandleKey(VirtualKey key, bool control);
}
