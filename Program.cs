using Bassoon;

// The minimum is in the monitor's DIPs. Under --scale the content uses the override's DIPs
// instead, so a 100 % capture on a 150 % display would be clamped to 1.5x the minimum. A
// scaled run always sets an exact client size, so it goes without one.
var scaled = FidelityOptions.Current.Scale is not null;

ReactorApp.Run(_ =>
{
    ReactorApp.OpenWindow(new WindowSpec
    {
        Title = "Bassoon",
        Width = FidelityOptions.Current.ClientWidth,
        Height = FidelityOptions.Current.ClientHeight,
        MinWidth = scaled ? null : BassoonMetrics.MinWindowWidth,
        MinHeight = scaled ? null : BassoonMetrics.MinWindowHeight,
        StartPosition = WindowStartPosition.CenterOnPrimary,
        CornerStyle = WindowCornerStyle.Square,
        ExtendsContentIntoTitleBar = true,
        TitleBarHeight = WindowTitleBarHeight.Collapsed,
        Icon = WindowIcon.FromPath("Assets/AppIcon.png"),
    }, () => new App(), FidelityScale.Apply);
});
