using FlowTrans.Infrastructure.Configuration;
using FlowTrans.Infrastructure.Input;
using System.Threading.Tasks;
using Xunit;

namespace FlowTrans.Tests.Configuration;

public class ConfigManagerTests
{
    [Fact]
    public void CurrentConfig_ShouldReturnDefaults()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"config_test_{Guid.NewGuid():N}.db");
        var dbManager = new FlowTrans.Infrastructure.Data.DatabaseManager(dbPath);
        var logger = Microsoft.Extensions.Logging.Abstractions.NullLogger<ConfigManager>.Instance;

        using var configManager = new ConfigManager(dbManager, logger);

        var config = configManager.CurrentConfig;
        Assert.Equal("auto", config.SourceLanguage);
        Assert.Equal("zh", config.TargetLanguage);
        Assert.Equal("DeepL", config.PreferredEngine);
        Assert.Equal(500, config.DetectionIntervalMs);
        Assert.True(config.FirstRun);
    }

    [Fact]
    public async Task UpdateAndSave_ShouldPersistAndFireEvent()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"config_test_{Guid.NewGuid():N}.db");
        var dbManager = new FlowTrans.Infrastructure.Data.DatabaseManager(dbPath);
        var logger = Microsoft.Extensions.Logging.Abstractions.NullLogger<ConfigManager>.Instance;

        using var configManager = new ConfigManager(dbManager, logger);

        var eventFired = false;
        configManager.ConfigChanged += (_, _) => eventFired = true;

        await configManager.UpdateAsync(c =>
        {
            c.TargetLanguage = "en";
            c.FirstRun = false;
        });

        Assert.Equal("en", configManager.CurrentConfig.TargetLanguage);
        Assert.False(configManager.CurrentConfig.FirstRun);
        Assert.True(eventFired);
    }
}

public class HotkeyCombinationTests
{
    [Fact]
    public void FromString_ShouldParseCorrectly()
    {
        var combo = HotkeyCombination.FromString("Ctrl+Shift+T");

        Assert.Equal(System.Windows.Input.Key.T, combo.Key);
        Assert.Equal(
            System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Shift,
            combo.Modifiers);
    }

    [Fact]
    public void FromString_WithAlt_ShouldParse()
    {
        var combo = HotkeyCombination.FromString("Alt+F4");

        Assert.Equal(System.Windows.Input.Key.F4, combo.Key);
        Assert.Equal(System.Windows.Input.ModifierKeys.Alt, combo.Modifiers);
    }

    [Fact]
    public void Matches_SameCombo_ShouldReturnTrue()
    {
        var combo = HotkeyCombination.FromString("Ctrl+Shift+T");

        var matches = combo.Matches(
            System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Shift,
            System.Windows.Input.Key.T);

        Assert.True(matches);
    }

    [Fact]
    public void Matches_DifferentMods_ShouldReturnFalse()
    {
        var combo = HotkeyCombination.FromString("Ctrl+Shift+T");

        var matches = combo.Matches(
            System.Windows.Input.ModifierKeys.Control,
            System.Windows.Input.Key.T);

        Assert.False(matches);
    }

    [Fact]
    public void ToString_ShouldRoundtrip()
    {
        var original = "Ctrl+Shift+T";
        var combo = HotkeyCombination.FromString(original);
        var result = combo.ToString();

        Assert.Equal("Ctrl+Shift+T", result);
    }
}
