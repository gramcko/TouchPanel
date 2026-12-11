using System.Text.Json;
using TouchPanel.Config;
using TouchPanel.Config.Json;
using TouchPanel.Config.Validation;

namespace TouchPanel.Tests.Config;

/// <summary>
/// The <c>dots</c> style pack (user-requested addition): a selectable pack id that renders every
/// icon as a dot matrix without introducing glyph overrides. The id is lenient and stable, glyph ids
/// fall back to the default catalog, vectors keep their normal paths, and no other pack gains the
/// dot presentation.
/// </summary>
public sealed class DotsIconPackTests
{
    private const string BaseJson = """
        {
          "schemaVersion": 4,
          "activePageId": "main",
          "pages": [
            {
              "id": "main",
              "widgets": [
                { "type": "label", "id": "l1", "x": 0, "y": 0, "width": 100, "height": 40, "label": "Hi" }
              ]
            }
          ]{0}
        }
        """;

    [Fact]
    public void All_ListsDotsLastInUiOrder()
    {
        Assert.Equal(
            [IconPackIds.Default, IconPackIds.Filled, IconPackIds.Outline, IconPackIds.Duotone, IconPackIds.Dots],
            IconPackIds.All);
        Assert.Equal("dots", IconPackIds.Dots);
        Assert.Equal(IconPackIds.Dots, IconPackIds.All[^1]);
    }

    [Theory]
    [InlineData("dots", "dots", true)]
    [InlineData("DOTS", "dots", true)]
    [InlineData("  Dots  ", "dots", true)]
    [InlineData("filled", "filled", true)]
    [InlineData("hand-drawn", "default", false)]
    [InlineData("", "default", false)]
    [InlineData("   ", "default", false)]
    [InlineData(null, "default", false)]
    public void Normalize_IsLenientAndStable(string? input, string expected, bool known)
    {
        Assert.Equal(known, IconPackIds.TryNormalize(input, out var canonical));
        Assert.Equal(expected, canonical);
        Assert.Equal(expected, IconPackIds.Normalize(input));
        Assert.Equal(known, IconPackIds.IsKnown(input));
    }

    [Fact]
    public void DotsPack_IsNotAGlyphOverrideSet()
    {
        foreach (var id in new[] { "power", "download", "star", "microphone", "settings" })
        {
            Assert.Equal(IconCatalog.GlyphFor(id), IconPackCatalog.GlyphFor(IconPackIds.Dots, id));
        }

        Assert.True(IconPackCatalog.TryGetGlyph(IconPackIds.Dots, "power", out var glyph));
        Assert.Equal(IconCatalog.GlyphFor("power"), glyph);
    }

    [Fact]
    public void DotsPack_ResolvesGlyphsToTheDefaultCatalog_AndSetsDotMatrix()
    {
        foreach (var id in new[] { "power", "download", "star", "microphone" })
        {
            Assert.True(WidgetIconResolver.TryResolve(IconPackIds.Dots, id, out var visual));

            Assert.Null(visual.PathData);
            Assert.Equal(IconCatalog.GlyphFor(id), visual.Glyph);
            Assert.False(visual.Stroke);
            Assert.False(visual.IsOutline);
            Assert.Equal(1d, visual.Opacity, precision: 3);
            Assert.True(visual.DotMatrix);
        }
    }

    [Fact]
    public void DotsPack_ResolvesVectorsToTheirNormalPaths_AndSetsDotMatrix()
    {
        foreach (var id in new[] { "steam", "discord", "headphones", "headphonesMuted" })
        {
            Assert.True(WidgetIconResolver.TryResolve(IconPackIds.Default, id, out var normal));
            Assert.True(WidgetIconResolver.TryResolve(IconPackIds.Dots, id, out var dots));

            Assert.Equal(normal.PathData, dots.PathData);
            Assert.Equal(normal.Stroke, dots.Stroke);
            Assert.Equal(normal.StrokeUnits, dots.StrokeUnits);
            Assert.Equal(IconCatalog.PathDataFor(id), dots.PathData);
            Assert.False(dots.IsOutline);
            Assert.Equal(1d, dots.Opacity, precision: 3);
            Assert.True(dots.DotMatrix);
        }
    }

    [Theory]
    [InlineData(IconPackIds.Default)]
    [InlineData(IconPackIds.Filled)]
    [InlineData(IconPackIds.Outline)]
    [InlineData(IconPackIds.Duotone)]
    public void OtherPacks_DoNotSetDotMatrix(string packId)
    {
        Assert.True(WidgetIconResolver.TryResolve(packId, "power", out var glyph));
        Assert.True(WidgetIconResolver.TryResolve(packId, "steam", out var vector));

        Assert.False(glyph.DotMatrix);
        Assert.False(vector.DotMatrix);
    }

    [Fact]
    public void OutlineAndMuted_PresentOnlyForTheirOwnPacks()
    {
        Assert.True(WidgetIconResolver.TryResolve(IconPackIds.Dots, "steam", out var dots));
        Assert.False(dots.IsOutline);
        Assert.Equal(1d, dots.Opacity, precision: 3);

        Assert.True(WidgetIconResolver.TryResolve(IconPackIds.Outline, "steam", out var outline));
        Assert.True(outline.IsOutline);
        Assert.False(outline.DotMatrix);

        Assert.True(WidgetIconResolver.TryResolve(IconPackIds.Duotone, "steam", out var duotone));
        Assert.Equal(IconPackPresentation.DuotoneOpacity, duotone.Opacity, precision: 3);
        Assert.False(duotone.DotMatrix);
    }

    [Fact]
    public void UnknownPack_KeepsTheDefaultPresentationWithoutDots()
    {
        Assert.True(WidgetIconResolver.TryResolve("hand-drawn", "steam", out var visual));

        Assert.False(visual.IsOutline);
        Assert.Equal(1d, visual.Opacity, precision: 3);
        Assert.False(visual.DotMatrix);
        Assert.Equal(IconPackPresentation.For(IconPackIds.Default), IconPackPresentation.For("hand-drawn"));
        Assert.False(IconPackPresentation.For(IconPackIds.Dots).IsOutline);
        Assert.True(IconPackPresentation.For(IconPackIds.Dots).DotMatrix);
    }

    [Fact]
    public void Appearance_RoundTripsTheDotsPack()
    {
        var original = new PanelConfig
        {
            SchemaVersion = PanelConfig.CurrentSchemaVersion,
            ActivePageId = "main",
            Appearance = new AppearanceConfig { IconPack = IconPackIds.Dots },
            Pages = [new PageConfig { Id = "main" }],
        };

        var json = JsonSerializer.Serialize(original, ConfigJson.Options);
        var restored = JsonSerializer.Deserialize<PanelConfig>(json, ConfigJson.Options)!;

        Assert.Contains("\"iconPack\": \"dots\"", json, StringComparison.Ordinal);
        Assert.Equal(IconPackIds.Dots, restored.Appearance.IconPack);
    }

    [Fact]
    public void Validation_AcceptsDotsCaseInsensitivelyAndPersistsTheCanonicalId()
    {
        var config = Parse(BaseJson.Replace(
            "{0}",
            ",\n  \"appearance\": { \"iconPack\": \"DOTS\" }",
            StringComparison.Ordinal));

        var diagnostics = ConfigValidator.Validate(config);

        Assert.Equal(IconPackIds.Dots, config.Appearance.IconPack);
        Assert.DoesNotContain(
            diagnostics,
            diagnostic => diagnostic.Code.StartsWith("config.appearance", StringComparison.Ordinal));
    }

    [Fact]
    public void Validation_StillContainsAnUnknownPack()
    {
        var config = Parse(BaseJson.Replace(
            "{0}",
            ",\n  \"appearance\": { \"iconPack\": \"hand-drawn\" }",
            StringComparison.Ordinal));

        var diagnostics = ConfigValidator.Validate(config);

        Assert.Equal(IconPackIds.Default, config.Appearance.IconPack);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == "config.appearance.iconPack");
    }

    private static PanelConfig Parse(string json) =>
        JsonSerializer.Deserialize<PanelConfig>(json, ConfigJson.Options)!;
}
