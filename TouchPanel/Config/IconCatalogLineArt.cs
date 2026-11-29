namespace TouchPanel.Config;

/// <summary>
/// The line-art vector group (user-requested catalog expansion): 24x24 stroked paths for the
/// headphones pair. They are drawn with a uniform 2-unit pen (~8% of the icon box) so the visual
/// weight matches the MDL2 glyphs instead of the heavier filled brand paths. Both ids are
/// pack-independent, exactly like the brand vectors.
/// </summary>
/// <remarks>
/// The microphones are deliberately <em>not</em> vectors: the normal microphone is the solid MDL2
/// glyph E720, and the muted variant resolves to the matching solid E720-family
/// <c>microphoneOff</c> glyph (EC54). The former stroked microphone path was removed so a Toggle
/// using microphone/microphoneMuted no longer mixes line art with a solid glyph.
/// </remarks>
public static partial class IconCatalog
{
    /// <summary>The shared line-art pen width in the 24-unit viewbox (~8.3% of the icon box).</summary>
    public const double LineArtStrokeUnits = 2d;

    private const string HeadphonesPath =
        "M4.5 15 V11 A7.5 7.5 0 0 1 19.5 11 V15 " +
        "M4.5 14.5 H3.25 A1.25 1.25 0 0 0 2 15.75 V19.75 A1.25 1.25 0 0 0 3.25 21 H4.5 Z " +
        "M19.5 14.5 H20.75 A1.25 1.25 0 0 1 22 15.75 V19.75 A1.25 1.25 0 0 1 20.75 21 H19.5 Z";

    private static IReadOnlyList<IconOption> CreateLineArtIcons() =>
    [
        new(
            "headphones",
            string.Empty,
            "Headphones",
            HeadphonesPath,
            Stroke: true,
            StrokeUnits: LineArtStrokeUnits),
        new(
            "headphonesMuted",
            string.Empty,
            "Headphones muted",
            HeadphonesPath + " M4 20 L20 4",
            Stroke: true,
            StrokeUnits: LineArtStrokeUnits),
    ];
}
