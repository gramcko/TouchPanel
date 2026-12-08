using System.Windows;
using TouchPanel.Tests.TestSupport;
using TouchPanel.Theme;

namespace TouchPanel.Tests.Theme;

/// <summary>
/// Theme-scoped <c>DotIcons</c> flag (user-requested Nothing dot-matrix icons): only the two Nothing
/// themes enable it, every system theme and the shared dark source keep it false, and the flag is a
/// real Boolean resource so the presenter can bind it dynamically.
/// </summary>
public sealed class DotIconsThemeFlagTests
{
    [Fact]
    public async Task DotIcons_IsTrueOnlyInTheNothingThemes()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            foreach (var themeId in new[] { ThemeIds.Nothing, ThemeIds.NothingLight })
            {
                Assert.True(
                    LoadFlag(themeId),
                    $"Theme '{themeId}' should enable dot-matrix icons.");
            }

            foreach (var themeId in new[]
                     {
                         ThemeIds.Dark, ThemeIds.Light, ThemeIds.HighContrast,
                         ThemeIds.Midnight, ThemeIds.Nord, ThemeIds.Oled,
                     })
            {
                Assert.False(
                    LoadFlag(themeId),
                    $"Theme '{themeId}' must keep the smooth icon rendering.");
            }

            var darkSource = Load("/TouchPanel;component/Theme/Colors.xaml");
            Assert.False(Assert.IsType<bool>(Resolve(darkSource, "DotIcons")));
        });
    }

    [Fact]
    public async Task MissingDotIconsFlag_ReadsAsFalseWithoutThrowing()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            // Styles.xaml deliberately has no DotIcons key; a missing flag must fall back to the
            // DP default (smooth rendering), never throw.
            var styles = Load("/TouchPanel;component/Theme/Styles.xaml");
            Assert.Null(Resolve(styles, "DotIcons"));
        });
    }

    private static bool LoadFlag(string themeId)
    {
        Assert.True(ThemeIds.TryGetResourceUri(themeId, out var uri));
        var theme = Assert.IsType<ResourceDictionary>(Application.LoadComponent(uri));
        return Assert.IsType<bool>(Resolve(theme, "DotIcons"));
    }

    private static ResourceDictionary Load(string componentUri) =>
        Assert.IsType<ResourceDictionary>(
            Application.LoadComponent(new Uri(componentUri, UriKind.Relative)));

    private static object? Resolve(ResourceDictionary dictionary, object key)
    {
        if (dictionary.Contains(key))
        {
            return dictionary[key];
        }

        foreach (var merged in dictionary.MergedDictionaries)
        {
            if (Resolve(merged, key) is { } value)
            {
                return value;
            }
        }

        return null;
    }
}
