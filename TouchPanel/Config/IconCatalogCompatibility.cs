namespace TouchPanel.Config;

/// <summary>
/// Hidden compatibility aliases for catalog ids that changed representation but must keep working
/// in existing configurations. Aliases are first-class catalog entries (they resolve through
/// <see cref="IconCatalog.TryGet"/>, pass validation, persist unchanged and render like the
/// canonical entry) but carry <see cref="IconOption.HiddenFromPicker"/> so the pickers list the
/// canonical id only.
/// </summary>
public static partial class IconCatalog
{
    /// <summary>
    /// <c>microphoneMuted</c> used to be a line-art stroked vector. It is now an alias for the solid
    /// MDL2 <c>microphoneOff</c> glyph (U+EC54), the same solid family as the E720
    /// <c>microphone</c> glyph, so a Toggle using both shows one visual style. The canonical "Microphone
    /// off" tile remains visible; this alias never appears in a picker.
    /// </summary>
    private static IReadOnlyList<IconOption> CreateCompatibilityAliases() =>
    [
        new(
            "microphoneMuted",
            "\uEC54",
            "Microphone muted",
            HiddenFromPicker: true),
    ];
}
