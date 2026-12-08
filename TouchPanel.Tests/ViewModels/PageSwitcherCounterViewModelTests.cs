using TouchPanel.Config;
using TouchPanel.Tests.TestSupport;
using TouchPanel.ViewModels;

namespace TouchPanel.Tests.ViewModels;

/// <summary>
/// Live pager-counter state (user-requested addition): the flag seeds from the window section,
/// changing it notifies only the counter presentation (never rebuilds pages or resets the active
/// page), and a configuration refresh picks up the new value.
/// </summary>
public sealed class PageSwitcherCounterViewModelTests
{
    [Fact]
    public void DefaultsToVisible_AndShowsThePosition()
    {
        var viewModel = Create(active: "second");

        Assert.True(viewModel.ShowPageCounter);
        Assert.Equal("2 / 3", viewModel.PageIndicatorText);
    }

    [Fact]
    public void HidingTheCounter_ClearsTheText_ButKeepsThePagesAndActivePage()
    {
        var viewModel = Create(active: "second");
        var pages = viewModel.Pages;
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        viewModel.ShowPageCounter = false;

        Assert.False(viewModel.ShowPageCounter);
        Assert.Equal(string.Empty, viewModel.PageIndicatorText);
        Assert.Equal("second", viewModel.ActivePageId);
        Assert.Equal(1, viewModel.ActiveIndex);
        Assert.Same(pages, viewModel.Pages);
        Assert.True(viewModel.CanSwitch);
        Assert.Contains(nameof(PageSwitcherViewModel.ShowPageCounter), changed);
        Assert.Contains(nameof(PageSwitcherViewModel.PageIndicatorText), changed);

        viewModel.ShowPageCounter = true;
        Assert.Equal("2 / 3", viewModel.PageIndicatorText);
        Assert.Equal("second", viewModel.ActivePageId);
    }

    [Fact]
    public void SettingTheSameValue_DoesNotNotify()
    {
        var viewModel = Create(active: "second");
        var notifications = 0;
        viewModel.PropertyChanged += (_, _) => notifications++;

        viewModel.ShowPageCounter = true;

        Assert.Equal(0, notifications);
    }

    [Fact]
    public void ApplyingAConfiguration_RefreshesTheFlag_WithoutChangingTheActivePage()
    {
        var viewModel = Create(active: "second");
        var config = Config(active: "second", showCounter: false);

        viewModel.ApplyConfiguration(config);

        Assert.False(viewModel.ShowPageCounter);
        Assert.Equal(string.Empty, viewModel.PageIndicatorText);
        Assert.Equal("second", viewModel.ActivePageId);
        Assert.Equal(1, viewModel.ActiveIndex);

        viewModel.ApplyConfiguration(Config(active: "second", showCounter: true));
        Assert.True(viewModel.ShowPageCounter);
        Assert.Equal("2 / 3", viewModel.PageIndicatorText);
    }

    private static PageSwitcherViewModel Create(string active) =>
        new(Config(active, showCounter: true), new FakePageSwitchService());

    private static PanelConfig Config(string active, bool showCounter) => new()
    {
        SchemaVersion = PanelConfig.CurrentSchemaVersion,
        ActivePageId = active,
        Window = new WindowConfig { ShowPageCounter = showCounter },
        Pages =
        [
            new PageConfig { Id = "first", Widgets = [] },
            new PageConfig { Id = "second", Widgets = [] },
            new PageConfig { Id = "third", Widgets = [] },
        ],
    };
}
