using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TouchPanel.Config;
using TouchPanel.Tests.TestSupport;
using TouchPanel.ViewModels.Settings;
using TouchPanel.Views.Settings;

namespace TouchPanel.Tests.Views;

/// <summary>
/// Settings-window affordance for the pager counter (user-requested addition): a touch-sized
/// checkbox bound two-way to the appearance editor, so toggling it applies through the same
/// single-writer path as the theme and accent controls.
/// </summary>
public sealed class SettingsWindowPageCounterTests
{
    [Fact]
    public async Task ShowPageCounterCheckBox_IsTouchSized_AndBoundToTheEditor()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var config = DefaultConfigGenerator.Create();
            var settings = new SettingsViewModel(
                new FakeSettingsService(),
                () => config,
                importExport: null,
                new FakeConfigFilePicker(),
                "panel.json");
            var appearanceSettings = new FakeSettingsService();
            var appearance = new AppearanceEditorViewModel(
                appearanceSettings,
                () => config.Appearance,
                currentWindow: () => config.Window);

            var window = new SettingsWindow(settings, appearance: appearance);
            try
            {
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);

                var checkBox = Assert.IsType<CheckBox>(window.FindName("ShowPageCounterCheckBox"));
                var initial = appearance.ShowPageCounter;

                checkBox.IsChecked = false;
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);

                return (
                    checkBox.MinHeight,
                    Content: checkBox.Content as string,
                    Visible: window.FindName("AppearanceEditor") is StackPanel { Visibility: Visibility.Visible },
                    Initial: initial,
                    AfterToggle: appearance.ShowPageCounter,
                    Applied: appearanceSettings.Changes.Count > 0
                        && appearanceSettings.Changes[^1].ShowPageCounter == false);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.True(result.MinHeight >= 44);
        Assert.Equal("Show page number (n / N)", result.Content);
        Assert.True(result.Visible);
        Assert.True(result.Initial);
        Assert.False(result.AfterToggle);
        Assert.True(result.Applied);
    }
}
