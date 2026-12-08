using TouchPanel.Config;
using TouchPanel.Services.Config;
using TouchPanel.Tests.TestSupport;
using TouchPanel.ViewModels.Settings;

namespace TouchPanel.Tests.ViewModels;

/// <summary>
/// Pager counter checkbox plumbing (user-requested addition): seeded from the running window
/// section, applied live through the same single-writer settings path as the other appearance
/// controls, and reverted with the other controls when the apply fails.
/// </summary>
public sealed class PageCounterSettingsViewModelTests
{
    [Fact]
    public void SeededValue_DoesNotTriggerAnApply()
    {
        var settings = new FakeSettingsService();
        var window = new WindowConfig { ShowPageCounter = false };

        var viewModel = new AppearanceEditorViewModel(
            settings,
            () => new AppearanceConfig(),
            currentWindow: () => window);

        Assert.False(viewModel.ShowPageCounter);
        Assert.Empty(settings.Changes);
    }

    [Fact]
    public async Task HidingTheCounter_AppliesThroughTheSingleWriter()
    {
        var settings = new FakeSettingsService();
        var viewModel = new AppearanceEditorViewModel(
            settings,
            () => new AppearanceConfig(),
            currentWindow: () => new WindowConfig { ShowPageCounter = true });

        viewModel.ShowPageCounter = false;
        await viewModel.ApplySelectionInternalAsync();

        var change = Assert.Single(settings.Changes);
        Assert.False(change.ShowPageCounter);
        Assert.NotNull(change.Appearance);
        Assert.Null(change.AlwaysOnTop);
        Assert.Null(change.StartWithWindows);
        Assert.False(viewModel.StatusIsError);

        // A freshly constructed editor seeds the persisted value without a redundant save.
        var applied = settings.Changes.Count;
        var reloaded = new AppearanceEditorViewModel(
            settings,
            () => new AppearanceConfig(),
            currentWindow: () => new WindowConfig { ShowPageCounter = false });
        Assert.False(reloaded.ShowPageCounter);
        Assert.Equal(applied, settings.Changes.Count);
    }

    [Fact]
    public async Task ShowingTheCounterAgain_AppliesTrue()
    {
        var settings = new FakeSettingsService();
        var viewModel = new AppearanceEditorViewModel(
            settings,
            () => new AppearanceConfig(),
            currentWindow: () => new WindowConfig { ShowPageCounter = false });

        viewModel.ShowPageCounter = true;
        await viewModel.ApplySelectionInternalAsync();

        var change = Assert.Single(settings.Changes);
        Assert.True(change.ShowPageCounter);
    }

    [Fact]
    public async Task FailedApply_RevertsTheCheckbox()
    {
        var settings = new FakeSettingsService
        {
            Handler = _ => SettingsApplyResult.Failure("settings.saveFailed", "The appearance could not be saved."),
        };
        var viewModel = new AppearanceEditorViewModel(
            settings,
            () => new AppearanceConfig(),
            currentWindow: () => new WindowConfig { ShowPageCounter = true });

        viewModel.ShowPageCounter = false;
        await viewModel.ApplySelectionInternalAsync();

        Assert.True(viewModel.ShowPageCounter);
        Assert.True(viewModel.StatusIsError);
        Assert.Equal("The appearance could not be saved.", viewModel.StatusMessage);
    }
}
