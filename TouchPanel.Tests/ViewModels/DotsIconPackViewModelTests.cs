using TouchPanel.Config;
using TouchPanel.Services.Appearance;
using TouchPanel.ViewModels;

namespace TouchPanel.Tests.ViewModels;

/// <summary>
/// Live <c>dots</c> pack exposure for widget view models (user-requested addition): the base icon,
/// label icon, and on-state icon report the dot presentation and re-resolve it when the active pack
/// changes, without rebuilding the widget.
/// </summary>
public sealed class DotsIconPackViewModelTests
{
    [Fact]
    public void BaseIcon_ExposesAndLiveUpdatesTheDotFlag()
    {
        var state = new AppearanceState();
        using var button = new ButtonWidgetViewModel(new ButtonWidgetConfig
        {
            Id = "dots-1",
            Icon = "power",
            Width = 160,
            Height = 60,
        });

        var changes = new List<string?>();
        button.PropertyChanged += (_, args) => changes.Add(args.PropertyName);

        button.AttachAppearanceSource(state);

        Assert.False(button.IconUseDots);

        state.SetIconPack(IconPackIds.Dots);

        Assert.True(button.IconUseDots);
        Assert.Contains(nameof(WidgetViewModelBase.IconUseDots), changes);
        Assert.False(button.IconIsOutline);
        Assert.Equal(1d, button.IconOpacity, precision: 3);

        state.SetIconPack(IconPackIds.Default);

        Assert.False(button.IconUseDots);
    }

    [Fact]
    public void LabelIcon_ExposesAndLiveUpdatesTheDotFlag()
    {
        var state = new AppearanceState();
        using var bar = new BarWidgetViewModel(new BarWidgetConfig
        {
            Id = "dots-2",
            Label = "Discord",
            LabelIcon = "discord",
            Width = 240,
            Height = 64,
        });

        var changes = new List<string?>();
        bar.PropertyChanged += (_, args) => changes.Add(args.PropertyName);

        bar.AttachAppearanceSource(state);

        Assert.False(bar.LabelIconUseDots);

        state.SetIconPack(IconPackIds.Dots);

        Assert.True(bar.LabelIconUseDots);
        Assert.Contains(nameof(WidgetViewModelBase.LabelIconUseDots), changes);

        state.SetIconPack(IconPackIds.Default);

        Assert.False(bar.LabelIconUseDots);
    }

    [Fact]
    public void ToggleOnIcon_ProjectsTheDotFlagForTheDisplayedIcon()
    {
        var state = new AppearanceState();
        using var toggle = new ToggleWidgetViewModel(new ToggleWidgetConfig
        {
            Id = "dots-3",
            Label = "Discord",
            Icon = "steam",
            OnIcon = "discord",
            InitialOn = true,
            Width = 160,
            Height = 60,
        });

        var changes = new List<string?>();
        toggle.PropertyChanged += (_, args) => changes.Add(args.PropertyName);

        toggle.AttachAppearanceSource(state);

        Assert.True(toggle.UsesOnIcon);
        Assert.False(toggle.DisplayIconUseDots);

        state.SetIconPack(IconPackIds.Dots);

        Assert.True(toggle.DisplayIconUseDots);
        Assert.Contains(nameof(ToggleWidgetViewModel.DisplayIconUseDots), changes);

        state.SetIconPack(IconPackIds.Default);

        Assert.False(toggle.DisplayIconUseDots);
    }

    [Fact]
    public void ImageButton_ProjectsTheDotFlagForTheDisplayedIcon()
    {
        var state = new AppearanceState();
        using var imageButton = new ImageButtonWidgetViewModel(new ImageButtonWidgetConfig
        {
            Id = "dots-4",
            Icon = "headphones",
            ShowLabel = false,
            Width = 80,
            Height = 80,
        });

        var changes = new List<string?>();
        imageButton.PropertyChanged += (_, args) => changes.Add(args.PropertyName);

        imageButton.AttachAppearanceSource(state);

        Assert.False(imageButton.DisplayIconUseDots);

        state.SetIconPack(IconPackIds.Dots);

        Assert.True(imageButton.DisplayIconUseDots);
        Assert.Contains(nameof(ImageButtonWidgetViewModel.DisplayIconUseDots), changes);
    }
}
