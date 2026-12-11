using TouchPanel.Config;
using TouchPanel.Services.Appearance;
using TouchPanel.ViewModels;

namespace TouchPanel.Tests.ViewModels;

/// <summary>
/// Live pack-aware presentation for widget view models (user-requested fix): the base icon, label
/// icon, and toggle on-icon expose the resolved outline/opacity style and re-resolve it when the
/// active pack changes, without rebuilding the widget.
/// </summary>
public sealed class WidgetIconPackStyleTests
{
    [Fact]
    public void BaseVectorIcon_ExposesAndLiveUpdatesThePackPresentation()
    {
        var state = new AppearanceState();
        using var button = new ButtonWidgetViewModel(new ButtonWidgetConfig
        {
            Id = "style-1",
            Icon = "steam",
            Width = 160,
            Height = 60,
        });

        var changes = new List<string?>();
        button.PropertyChanged += (_, args) => changes.Add(args.PropertyName);

        button.AttachAppearanceSource(state);

        Assert.False(button.IconIsOutline);
        Assert.Equal(1d, button.IconOpacity, precision: 3);

        state.SetIconPack(IconPackIds.Outline);

        Assert.True(button.IconIsOutline);
        Assert.Equal(1d, button.IconOpacity, precision: 3);
        Assert.Equal(IconPackPresentation.OutlineStrokeUnits, button.IconStrokeUnits, precision: 3);
        Assert.Contains(nameof(ButtonWidgetViewModel.IconIsOutline), changes);

        state.SetIconPack(IconPackIds.Duotone);

        Assert.False(button.IconIsOutline);
        Assert.Equal(IconPackPresentation.DuotoneOpacity, button.IconOpacity, precision: 3);
        Assert.Contains(nameof(ButtonWidgetViewModel.IconOpacity), changes);

        state.SetIconPack(IconPackIds.Default);

        Assert.False(button.IconIsOutline);
        Assert.Equal(1d, button.IconOpacity, precision: 3);
    }

    [Fact]
    public void LabelVectorIcon_ExposesAndLiveUpdatesThePackPresentation()
    {
        var state = new AppearanceState();
        using var bar = new BarWidgetViewModel(new BarWidgetConfig
        {
            Id = "style-2",
            Label = "Discord",
            LabelIcon = "discord",
            Width = 240,
            Height = 64,
        });

        bar.AttachAppearanceSource(state);

        Assert.False(bar.LabelIconIsOutline);
        Assert.Equal(1d, bar.LabelIconOpacity, precision: 3);

        state.SetIconPack(IconPackIds.Outline);

        Assert.True(bar.LabelIconIsOutline);
        Assert.Equal(IconPackPresentation.OutlineStrokeUnits, bar.LabelIconStrokeUnits, precision: 3);

        state.SetIconPack(IconPackIds.Duotone);

        Assert.False(bar.LabelIconIsOutline);
        Assert.Equal(IconPackPresentation.DuotoneOpacity, bar.LabelIconOpacity, precision: 3);
    }

    [Fact]
    public void ToggleOnVectorIcon_ProjectsThePackPresentationForTheDisplayedIcon()
    {
        var state = new AppearanceState();
        using var toggle = new ToggleWidgetViewModel(new ToggleWidgetConfig
        {
            Id = "style-3",
            Label = "Discord",
            Icon = "steam",
            OnIcon = "discord",
            InitialOn = true,
            Width = 160,
            Height = 60,
        });

        toggle.AttachAppearanceSource(state);

        Assert.True(toggle.UsesOnIcon);
        Assert.False(toggle.DisplayIconIsOutline);
        Assert.Equal(1d, toggle.DisplayIconOpacity, precision: 3);

        state.SetIconPack(IconPackIds.Outline);

        Assert.True(toggle.DisplayIconIsOutline);

        state.SetIconPack(IconPackIds.Duotone);

        Assert.False(toggle.DisplayIconIsOutline);
        Assert.Equal(IconPackPresentation.DuotoneOpacity, toggle.DisplayIconOpacity, precision: 3);
    }

    [Fact]
    public void GlyphDuotone_MutesTheIconWithoutChangingTheGlyph()
    {
        var state = new AppearanceState();
        using var button = new ButtonWidgetViewModel(new ButtonWidgetConfig
        {
            Id = "style-4",
            Icon = "microphone",
            Width = 160,
            Height = 60,
        });

        button.AttachAppearanceSource(state);
        var glyph = button.IconGlyph;

        state.SetIconPack(IconPackIds.Duotone);

        Assert.Equal(glyph, button.IconGlyph);
        Assert.False(button.IconIsOutline);
        Assert.Equal(IconPackPresentation.DuotoneOpacity, button.IconOpacity, precision: 3);
    }
}
