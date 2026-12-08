using System.IO;
using System.Text.Json;
using TouchPanel.Config;
using TouchPanel.Config.Json;
using TouchPanel.Config.Validation;
using TouchPanel.Services.Config;
using TouchPanel.Tests.TestSupport;

namespace TouchPanel.Tests.Config;

/// <summary>
/// Window pager-counter flag (user-requested addition): default-on, additive JSON under schema v4,
/// untouched by validation, applied through the shared settings coordinator without disturbing any
/// other section, and persisted through the single-writer path.
/// </summary>
public sealed class PageCounterConfigTests
{
    [Fact]
    public void ShowPageCounter_DefaultsToTrue_AndSurvivesAMissingJsonProperty()
    {
        Assert.True(new WindowConfig().ShowPageCounter);

        var config = JsonSerializer.Deserialize<PanelConfig>(
            "{\"schemaVersion\":4,\"pages\":[]}",
            ConfigJson.Options)!;

        Assert.True(config.Window.ShowPageCounter);
    }

    [Fact]
    public void ShowPageCounter_RoundTripsThroughJson()
    {
        var config = new PanelConfig
        {
            SchemaVersion = PanelConfig.CurrentSchemaVersion,
            Window = new WindowConfig { AlwaysOnTop = true, ShowPageCounter = false },
        };

        var json = JsonSerializer.Serialize(config, ConfigJson.Options);
        Assert.Contains("\"showPageCounter\": false", json, StringComparison.Ordinal);

        var reloaded = JsonSerializer.Deserialize<PanelConfig>(json, ConfigJson.Options)!;
        Assert.False(reloaded.Window.ShowPageCounter);
        Assert.True(reloaded.Window.AlwaysOnTop);
        Assert.Equal(PanelConfig.CurrentSchemaVersion, reloaded.SchemaVersion);
    }

    [Fact]
    public void Validation_DoesNotChangeTheCounterFlag_AndKeepsTheSchema()
    {
        var config = DefaultConfigGenerator.Create();
        config.Window.ShowPageCounter = false;

        var diagnostics = ConfigValidator.Validate(config);

        Assert.False(config.Window.ShowPageCounter);
        Assert.Equal(PanelConfig.CurrentSchemaVersion, config.SchemaVersion);
        Assert.DoesNotContain(
            diagnostics,
            diagnostic => diagnostic.Message.Contains("showPageCounter", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Coordinator_AppliesTheCounterFlag_AndPreservesEveryOtherSection()
    {
        var store = new RecordingConfigStore();
        var target = new RecordingPanelConfigApplyTarget();
        var startup = new FakeStartupRegistration();
        var current = DefaultConfigGenerator.Create();
        current.Window.AlwaysOnTop = true;
        current.Window.PageTransition = PageTransitionModes.Zoom;
        current.Startup.StartWithWindows = true;
        current.Telemetry.PollIntervalSeconds = 3.5;
        current.Appearance.Theme = "nothing";
        current.Monitor.Fallback = MonitorFallback.Primary;
        current.Hotkeys.Add(new HotkeyConfig { Id = "kept-hotkey", Key = "F5", Modifiers = ["Ctrl"] });

        var coordinator = new SettingsCoordinator(
            () => current,
            store,
            new PanelConfigApplier(target),
            startup,
            updated => current = updated);

        var result = await coordinator.ApplyAsync(new SettingsChange { ShowPageCounter = false });

        Assert.True(result.Succeeded);
        Assert.False(store.LastSavedConfig!.Window.ShowPageCounter);

        // The new flag is additive: every unrelated value and section is preserved.
        Assert.True(result.Config!.Window.AlwaysOnTop);
        Assert.Equal(PageTransitionModes.Zoom, result.Config.Window.PageTransition);
        Assert.True(result.Config.Startup.StartWithWindows);
        Assert.Equal(3.5, result.Config.Telemetry.PollIntervalSeconds);
        Assert.Equal("nothing", result.Config.Appearance.Theme);
        Assert.Equal(MonitorFallback.Primary, result.Config.Monitor.Fallback);
        Assert.Contains(result.Config.Hotkeys, hotkey => hotkey.Id == "kept-hotkey");
        Assert.Same(result.Config.Pages, current.Pages);
        Assert.Contains("window-options", target.Steps);
    }

    [Fact]
    public async Task Coordinator_LeavesTheCounterUntouched_WhenAnotherSettingChanges()
    {
        var store = new RecordingConfigStore();
        var target = new RecordingPanelConfigApplyTarget();
        var startup = new FakeStartupRegistration();
        var current = DefaultConfigGenerator.Create();
        current.Window.ShowPageCounter = false;

        var coordinator = new SettingsCoordinator(
            () => current,
            store,
            new PanelConfigApplier(target),
            startup,
            updated => current = updated);

        var result = await coordinator.ApplyAsync(new SettingsChange { AlwaysOnTop = true });

        Assert.True(result.Succeeded);
        Assert.False(result.Config!.Window.ShowPageCounter);
        Assert.True(result.Config.Window.AlwaysOnTop);
    }

    [Fact]
    public async Task SavingToDisk_PreservesTheFlag()
    {
        var directory = Path.Combine(Path.GetTempPath(), "touchpanel-page-counter-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "panel.json");
            var store = new JsonConfigStore(new ConfigPaths(directory));
            var config = DefaultConfigGenerator.Create();
            config.Window.ShowPageCounter = false;

            var saved = await store.SaveAsync(config);
            Assert.True(saved.Succeeded);
            Assert.True(File.Exists(path));

            var check = await store.LoadAsync();
            Assert.NotNull(check.Config);
            Assert.False(check.Config!.Window.ShowPageCounter);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
