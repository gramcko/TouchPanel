namespace TouchPanel.Config;

/// <summary>
/// The visual presentation an icon pack applies to resolved icons (user-requested pack-aware
/// presentation). Glyph ids keep their existing pack glyph-override behavior; vectors are
/// pack-independent in their path data but follow the active pack's presentation:
/// <list type="bullet">
/// <item><description><c>default</c>/<c>filled</c>: solid fill at full opacity.</description></item>
/// <item><description><c>outline</c>: filled vectors render as a 1.6-unit stroked outline.</description></item>
/// <item><description><c>duotone</c>: vectors and glyphs render at 0.72 opacity for a muted two-tone look.</description></item>
/// <item><description><c>dots</c>: glyphs and vectors render as a sampled dot matrix in every theme.</description></item>
/// </list>
/// </summary>
/// <param name="IsOutline">Whether the vector should render as a stroked outline instead of a fill.</param>
/// <param name="Opacity">The opacity applied to the rendered vector in <c>[0,1]</c>.</param>
/// <param name="DotMatrix">Whether the icon should render as a dot matrix (the <c>dots</c> style pack).</param>
public readonly record struct IconPackPresentation(bool IsOutline, double Opacity, bool DotMatrix = false)
{
    /// <summary>The outline pen width in the 24-unit catalog viewbox.</summary>
    public const double OutlineStrokeUnits = 1.6d;

    /// <summary>The muted opacity used by the <c>duotone</c> pack.</summary>
    public const double DuotoneOpacity = 0.72d;

    /// <summary>The neutral presentation used by the default and filled packs.</summary>
    public static IconPackPresentation Solid { get; } = new(IsOutline: false, Opacity: 1d);

    /// <summary>
    /// Resolves the presentation for an active icon pack, normalizing unknown/missing ids to the
    /// default pack (M3-RF-847).
    /// </summary>
    /// <param name="iconPackId">The active icon-pack id.</param>
    /// <returns>The presentation to apply to vector icons.</returns>
    public static IconPackPresentation For(string? iconPackId) =>
        IconPackIds.Normalize(iconPackId) switch
        {
            IconPackIds.Outline => new IconPackPresentation(IsOutline: true, Opacity: 1d),
            IconPackIds.Duotone => new IconPackPresentation(IsOutline: false, DuotoneOpacity),
            IconPackIds.Dots => Solid with { DotMatrix = true },
            _ => Solid,
        };
}

/// <summary>
/// The renderable form of one resolved icon id: either a font glyph (existing MDL2 entries) or a
/// monochrome vector path (brand and line-art icons). Exactly one of the two is set for a known id.
/// </summary>
/// <param name="Glyph">The MDL2 glyph to render, or <see langword="null"/>.</param>
/// <param name="PathData">The 24x24 vector path to render, or <see langword="null"/>.</param>
/// <param name="Stroke">Whether the vector path is line art drawn with a stroked outline.</param>
/// <param name="StrokeUnits">The stroke pen width in the 24-unit viewbox for a stroked vector.</param>
/// <param name="Presentation">The active pack's presentation for a vector icon.</param>
public readonly record struct IconVisual(
    string? Glyph,
    string? PathData,
    bool Stroke = false,
    double StrokeUnits = 0,
    IconPackPresentation Presentation = default)
{
    /// <summary>Gets a value indicating whether the resolved visual can be rendered.</summary>
    public bool HasIcon => Glyph is not null || PathData is not null;

    /// <summary>Gets a value indicating whether the visual is a vector path rather than a glyph.</summary>
    public bool IsVector => PathData is not null;

    /// <summary>
    /// Gets a value indicating whether the active pack presents this vector as a stroked outline
    /// (filled brand silhouettes become hollow, line-art vectors stay stroked).
    /// </summary>
    public bool IsOutline => Presentation.IsOutline;

    /// <summary>
    /// Gets a value indicating whether the active pack presents this icon as a dot matrix (the
    /// <c>dots</c> style pack). The flag is independent of the theme-scoped Nothing dot flag.
    /// </summary>
    public bool DotMatrix => Presentation.DotMatrix;

    /// <summary>
    /// Gets the opacity for the resolved vector, or <c>1</c> when no presentation was resolved.
    /// </summary>
    public double Opacity =>
        double.IsFinite(Presentation.Opacity) && Presentation.Opacity > 0d
            ? Math.Min(Presentation.Opacity, 1d)
            : 1d;
}

/// <summary>
/// Resolves a configured widget icon id to the visual a template renders (user-requested addition).
/// Both the primary <see cref="WidgetConfig.Icon"/> and the label-replacing
/// <see cref="WidgetConfig.LabelIcon"/> go through this single entry point, so the active icon-pack
/// overrides, default-pack fallback, and the glyph-or-vector decision behave identically for both,
/// and the view-model property surface does not have to change again when another id family is
/// introduced.
/// </summary>
public static class WidgetIconResolver
{
    /// <summary>
    /// Resolves one icon id to a glyph or vector path (user-requested brand and line-art icons).
    /// Vector ids are checked first: their path data is pack-independent (no glyph and no glyph
    /// override), but the active pack contributes a <see cref="IconPackPresentation"/> so vectors
    /// visibly follow <c>default</c>/<c>filled</c> (solid), <c>outline</c> (stroked), and
    /// <c>duotone</c> (muted). Glyph ids keep the full pack behavior: a pack override wins, an id the
    /// pack does not list falls back to the default-pack catalog glyph, and an unknown/missing id
    /// yields <see langword="false"/>. A glyph cannot be stroked, but <c>duotone</c> still mutes it.
    /// </summary>
    /// <param name="iconPackId">The active icon-pack id; unknown/missing falls back to the default pack.</param>
    /// <param name="iconId">The stable icon id, or <see langword="null"/> when no icon is configured.</param>
    /// <param name="visual">The resolved glyph or vector path when the id is known.</param>
    /// <returns><see langword="true"/> when a visual was resolved.</returns>
    public static bool TryResolve(string? iconPackId, string? iconId, out IconVisual visual)
    {
        visual = default;
        if (string.IsNullOrWhiteSpace(iconId))
        {
            return false;
        }

        // Brand/line-art vector ids are not part of the glyph-pack namespace, so their path data is
        // identical in every pack; the active pack only changes how that path is presented.
        if (IconCatalog.TryGet(iconId, out var option) && option.IsVector)
        {
            var presentation = IconPackPresentation.For(iconPackId);
            visual = new IconVisual(
                Glyph: null,
                PathData: option.PathData,
                Stroke: option.Stroke,
                StrokeUnits: presentation.IsOutline && !option.Stroke
                    ? IconPackPresentation.OutlineStrokeUnits
                    : option.StrokeUnits,
                Presentation: presentation);
            return true;
        }

        if (IconPackCatalog.TryGetGlyph(iconPackId, iconId, out var glyph))
        {
            // Glyph ids keep their pack override/fallback glyph, so outline cannot be represented
            // as a font stroke. Duotone can still mute the glyph; the override itself always wins.
            var presentation = IconPackPresentation.For(iconPackId);
            visual = new IconVisual(
                glyph,
                PathData: null,
                Presentation: presentation.IsOutline
                    ? presentation with { IsOutline = false }
                    : presentation);
            return true;
        }

        return false;
    }

    /// <summary>Resolves the renderable glyph for an icon id, or <see langword="null"/> when the id is unset/unknown/vector.</summary>
    /// <param name="iconPackId">The active icon-pack id.</param>
    /// <param name="iconId">The stable icon id.</param>
    /// <returns>The resolved glyph, or <see langword="null"/>.</returns>
    public static string? ResolveGlyph(string? iconPackId, string? iconId) =>
        TryResolve(iconPackId, iconId, out var visual) ? visual.Glyph : null;

    /// <summary>Resolves the renderable vector path for an icon id, or <see langword="null"/> when the id is unset/unknown/glyph.</summary>
    /// <param name="iconPackId">The active icon-pack id; vector ids are pack-independent.</param>
    /// <param name="iconId">The stable icon id.</param>
    /// <returns>The resolved 24x24 path data, or <see langword="null"/>.</returns>
    public static string? ResolvePathData(string? iconPackId, string? iconId) =>
        TryResolve(iconPackId, iconId, out var visual) ? visual.PathData : null;

    /// <summary>
    /// Resolves the renderable glyph for a stable icon id through the active icon pack
    /// (M3-RF-844/M3-RF-845): a pack override wins, an id the pack does not list falls back to the
    /// default-pack catalog glyph, and an unknown/missing id yields <see langword="false"/>.
    /// </summary>
    /// <param name="iconPackId">The active icon-pack id; unknown/missing falls back to the default pack.</param>
    /// <param name="iconId">The stable icon id, or <see langword="null"/> when no icon is configured.</param>
    /// <param name="glyph">The resolved glyph when the id is known.</param>
    /// <returns><see langword="true"/> when a glyph was resolved.</returns>
    public static bool TryGetGlyph(string? iconPackId, string? iconId, out string glyph) =>
        IconPackCatalog.TryGetGlyph(iconPackId, iconId, out glyph);
}
