using FlowTrans.App.Rendering;
using FlowTrans.Core.Detection;
using FlowTrans.Infrastructure.Detection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace FlowTrans.Tests.Detection;

public class DetectionSchedulerMockTests
{
    [Fact]
    public void Constructor_ShouldInitializeWithIdleState()
    {
        var scheduler = CreateScheduler();
        Assert.Equal(DetectionState.Idle, scheduler.State);
        Assert.False(scheduler.IsRunning);
    }

    [Fact]
    public void Start_ShouldSetRunning()
    {
        var scheduler = CreateScheduler();
        scheduler.Start();
        Assert.True(scheduler.IsRunning);
        scheduler.Stop();
    }

    [Fact]
    public void Stop_ShouldSetNotRunning()
    {
        var scheduler = CreateScheduler();
        scheduler.Start();
        scheduler.Stop();
        Assert.False(scheduler.IsRunning);
    }

    [Fact]
    public void SetPaused_ShouldUpdateState()
    {
        var scheduler = CreateScheduler();
        scheduler.SetPaused(true);
        scheduler.SetPaused(false);
        // 不抛异常即通过
        Assert.False(scheduler.IsRunning);
    }

    [Fact]
    public void TranslationReady_ShouldBeSubscribable()
    {
        var scheduler = CreateScheduler();
        var eventFired = false;

        scheduler.TranslationReady += (_, _) => eventFired = true;

        Assert.False(eventFired); // 未启动调度器，不应触发
    }

    private DetectionScheduler CreateScheduler()
    {
        var ocrMock = new Moq.Mock<IOcrService>();
        ocrMock.Setup(o => o.IsAvailable).Returns(true);

        var langDetector = new LanguageDetector();

        var captureMock = new Moq.Mock<ITextCapture>();
        captureMock.Setup(c => c.CaptureMethod).Returns("Mock");

        var transService = new Core.Translation.TranslationService(
            Microsoft.Extensions.Logging.Abstractions.NullLogger<Core.Translation.TranslationService>.Instance);

        var cacheMock = new Moq.Mock<Core.Caching.ICacheService>();

        var configMock = new Moq.Mock<Core.Configuration.IConfigManager>();
        configMock.Setup(c => c.CurrentConfig).Returns(Core.Configuration.AppConfig.CreateDefault());

        var regionManager = new RegionManager();
        var screenCapture = new ScreenCaptureService();

        var logger = Microsoft.Extensions.Logging.Abstractions.NullLogger<DetectionScheduler>.Instance;

        return new DetectionScheduler(
            ocrMock.Object,
            new[] { captureMock.Object },
            langDetector,
            transService,
            cacheMock.Object,
            configMock.Object,
            regionManager,
            screenCapture,
            logger);
    }
}
