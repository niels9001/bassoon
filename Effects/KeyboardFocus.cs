using Microsoft.UI.Xaml;

namespace Bassoon;

/// <summary>
/// Decides when a focus outline shows. WinUI's system focus visual also draws for the focus it
/// hands out at start-up, before any input, even while the control reports pointer focus. This
/// sample shows no outline until the keyboard is used, so controls turn the system visual off
/// and draw their own outline when this says so.
/// </summary>
internal static class KeyboardFocus
{
    /// <summary>
    /// The shell sets this from every key and pointer press in the window, including handled
    /// ones. It starts false, so focus given at start-up stays quiet.
    /// </summary>
    public static bool LastInputWasKeyboard { get; set; }

    /// <summary>Keyboard focus always shows; programmatic focus shows only after a key press.</summary>
    public static bool ShouldShow(UIElement element) => element.FocusState switch
    {
        FocusState.Keyboard => true,
        FocusState.Programmatic => LastInputWasKeyboard,
        _ => false,
    };
}
