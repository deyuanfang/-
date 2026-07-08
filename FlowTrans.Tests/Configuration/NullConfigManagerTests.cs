using FlowTrans.Core.Configuration;
using FlowTrans.Infrastructure.Configuration;
using Xunit;

namespace FlowTrans.Tests.Configuration;

public class NullConfigManagerTests
{
    [Fact]
    public void CurrentConfig_ShouldReturnDefaults()
    {
        IConfigManager configManager = new NullConfigManager();

        var config = configManager.CurrentConfig;

        Assert.Equal("auto", config.SourceLanguage);
        Assert.Equal("zh", config.TargetLanguage);
        Assert.Equal("DeepL", config.PreferredEngine);
        Assert.Equal(500, config.DetectionIntervalMs);
        Assert.True(config.FirstRun);
    }

    [Fact]
    public void CreateDefault_ShouldReturnIndependentInstances()
    {
        var config1 = AppConfig.CreateDefault();
        var config2 = AppConfig.CreateDefault();

        config1.TargetLanguage = "en";

        Assert.Equal("zh", config2.TargetLanguage);
        Assert.NotSame(config1, config2);
    }
}
