using TouchPanel.Config;

namespace TouchPanel.Tests.Config;

/// <summary>
/// Pack-aware presentation for vector icons (user-requested fix): brand and line-art ids keep their
/// pack-independent path data, while <c>outline</c> turns filled silhouettes into strokes and
/// <c>duotone</c> mutes both vectors and glyphs; glyph ids keep their existing pack glyph overrides.
/// </summary>
public sealed class IconPackPresentationTests
{
    private static readonly string[] UserVectorIds =
    [
        "headphones", "headphonesMuted", "steam", "discord", "brave", "whatsapp",
    ];

    [Theory]
    [InlineData(IconPackIds.Default, false, 1d)]
    [InlineData(IconPackIds.Filled, false, 1d)]
    [InlineData(IconPackIds.Outline, true, 1d)]
    [InlineData(IconPackIds.Duotone, false, IconPackPresentation.DuotoneOpacity)]
    public void BrandVector_FollowsThePackPresentation(string packId, bool expectedOutline, double expectedOpacity)
    {
        Assert.True(WidgetIconResolver.TryResolve(packId, "steam", out var visual));

        Assert.True(visual.IsVector);
        Assert.Null(visual.Glyph);
        Assert.Equal(IconCatalog.PathDataFor("steam"), visual.PathData);
        Assert.False(visual.Stroke);
        Assert.Equal(expectedOutline, visual.IsOutline);
        Assert.Equal(expectedOpacity, visual.Opacity, precision: 3);
        Assert.Equal(
            expectedOutline ? IconPackPresentation.OutlineStrokeUnits : 0d,
            visual.StrokeUnits,
            precision: 3);
    }

    [Fact]
    public void EveryUserVectorId_ChangesPresentationBetweenDefaultOutlineAndDuotone()
    {
        foreach (var id in UserVectorIds)
        {
            Assert.True(WidgetIconResolver.TryResolve(IconPackIds.Default, id, out var solid));
            Assert.True(WidgetIconResolver.TryResolve(IconPackIds.Outline, id, out var outline));
            Assert.True(WidgetIconResolver.TryResolve(IconPackIds.Duotone, id, out var duotone));

            // The path itself is pack-independent; only the presentation differs.
            Assert.Equal(solid.PathData, outline.PathData);
            Assert.Equal(solid.PathData, duotone.PathData);

            Assert.False(solid.IsOutline);
            Assert.Equal(1d, solid.Opacity, precision: 3);

            Assert.True(outline.IsOutline);
            Assert.Equal(1d, outline.Opacity, precision: 3);

            Assert.False(duotone.IsOutline);
            Assert.Equal(IconPackPresentation.DuotoneOpacity, duotone.Opacity, precision: 3);
        }
    }

    [Fact]
    public void LineArtIcons_StayStroked_InEveryPack()
    {
        foreach (var id in new[] { "headphones", "headphonesMuted" })
        {
            foreach (var pack in IconPackIds.All)
            {
                Assert.True(WidgetIconResolver.TryResolve(pack, id, out var visual));
                Assert.True(visual.Stroke);
                Assert.Equal(IconCatalog.LineArtStrokeUnits, visual.StrokeUnits);
                Assert.Equal(pack == IconPackIds.Outline, visual.IsOutline);
            }
        }
    }

    [Theory]
    [InlineData(IconPackIds.Filled, "power", "\uE7E8", 1d)]
    [InlineData(IconPackIds.Outline, "power", "\uE945", 1d)]
    [InlineData(IconPackIds.Duotone, "star", "\uE735", IconPackPresentation.DuotoneOpacity)]
    [InlineData(IconPackIds.Outline, "download", "\uE896", 1d)]
    [InlineData(IconPackIds.Duotone, "download", "\uE896", IconPackPresentation.DuotoneOpacity)]
    public void GlyphIds_KeepThePackOverrideOrDefaultFallback(
        string packId,
        string iconId,
        string expectedGlyph,
        double expectedOpacity)
    {
        Assert.True(WidgetIconResolver.TryResolve(packId, iconId, out var visual));

        Assert.Null(visual.PathData);
        Assert.Equal(expectedGlyph, visual.Glyph);
        Assert.Equal(expectedGlyph, IconPackCatalog.GlyphFor(packId, iconId));
        Assert.False(visual.Stroke);
        Assert.False(visual.IsOutline);
        Assert.Equal(expectedOpacity, visual.Opacity, precision: 3);
    }

    [Fact]
    public void DuotoneMutesTheUsersGlyphIds_WithoutChangingTheirGlyph()
    {
        foreach (var id in new[] { "microphone", "microphoneOff", "download" })
        {
            Assert.True(WidgetIconResolver.TryResolve(IconPackIds.Default, id, out var solid));
            Assert.True(WidgetIconResolver.TryResolve(IconPackIds.Duotone, id, out var duotone));

            Assert.Equal(solid.Glyph, duotone.Glyph);
            Assert.Equal(1d, solid.Opacity, precision: 3);
            Assert.Equal(IconPackPresentation.DuotoneOpacity, duotone.Opacity, precision: 3);
        }
    }

    [Fact]
    public void UnknownPack_NormalizesToTheDefaultPresentation()
    {
        Assert.True(WidgetIconResolver.TryResolve("hand-drawn", "discord", out var visual));
        Assert.False(visual.IsOutline);
        Assert.Equal(1d, visual.Opacity, precision: 3);
        Assert.Equal(IconPackPresentation.For(IconPackIds.Default), IconPackPresentation.For("hand-drawn"));
    }
}
