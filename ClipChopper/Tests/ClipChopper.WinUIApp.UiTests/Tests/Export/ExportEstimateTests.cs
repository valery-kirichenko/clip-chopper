using ClipChopper.Editing;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Export;

public sealed class ExportEstimateTests
{
    public ExportEstimateTests()
    {
    }

    [Fact]
    public void AShortTrimCanFinishWithoutAnEstimateOrAFalseCompletion()
    {
        var estimate = new ExportEstimate(ExportStage.Trimming);
        Assert.Null(estimate.Read(TimeSpan.Zero).Percent);

        estimate.Report(new ExportProgress(ExportStage.Trimming, 99.8), TimeSpan.FromMilliseconds(50));
        var running = estimate.Read(TimeSpan.FromMilliseconds(60));
        Assert.Equal(99, running.Percent);
        Assert.Null(running.Remaining);
        Assert.False(running.IsOverdue);

        estimate.Report(new ExportProgress(ExportStage.Trimming, 100), TimeSpan.FromMilliseconds(80));
        var finishing = estimate.Read(TimeSpan.FromSeconds(1));
        Assert.True(finishing.IsFinishing);
        Assert.Null(finishing.Percent);
        Assert.Null(finishing.Remaining);
    }

    [Fact]
    public void EncodingStartsFreshAndExcludesTheTimeSpentProbing()
    {
        var estimate = new ExportEstimate(ExportStage.Trimming);
        estimate.Report(new ExportProgress(ExportStage.Trimming, 10), TimeSpan.Zero);
        estimate.Report(new ExportProgress(ExportStage.Trimming, 90), TimeSpan.FromSeconds(8));
        estimate.Report(new ExportProgress(ExportStage.Encoding, null), TimeSpan.FromSeconds(10));
        estimate.Report(new ExportProgress(ExportStage.Trimming, 100), TimeSpan.FromSeconds(11));

        var probing = estimate.Read(TimeSpan.FromSeconds(20));
        Assert.Equal(ExportStage.Encoding, probing.Stage);
        Assert.Null(probing.Percent);
        Assert.Null(probing.Remaining);
        Assert.False(probing.IsOverdue);

        estimate.Report(new ExportProgress(ExportStage.Encoding, 20), TimeSpan.FromSeconds(22));
        estimate.Report(new ExportProgress(ExportStage.Encoding, 40), TimeSpan.FromSeconds(24));
        Assert.Equal(TimeSpan.FromSeconds(6), estimate.Read(TimeSpan.FromSeconds(24)).Remaining);
    }

    [Fact]
    public void ABriefBurstOrAnInvalidSampleCannotPredictTheEnd()
    {
        var estimate = new ExportEstimate(ExportStage.Encoding);
        estimate.Report(new ExportProgress(ExportStage.Encoding, 10), TimeSpan.Zero);
        estimate.Report(new ExportProgress(ExportStage.Encoding, 60), TimeSpan.FromMilliseconds(300));
        estimate.Report(new ExportProgress(ExportStage.Encoding, double.PositiveInfinity), TimeSpan.FromSeconds(2));

        var status = estimate.Read(TimeSpan.FromSeconds(3));
        Assert.Equal(60, status.Percent);
        Assert.Null(status.Remaining);
        Assert.False(status.IsOverdue);
    }

    [Fact]
    public void AStalledEncodeRunsPastItsEstimateAndRecoversOnProgress()
    {
        var estimate = new ExportEstimate(ExportStage.Encoding);
        estimate.Report(new ExportProgress(ExportStage.Encoding, 0), TimeSpan.Zero);
        estimate.Report(new ExportProgress(ExportStage.Encoding, 50), TimeSpan.FromSeconds(5));
        Assert.Equal(TimeSpan.FromSeconds(2), estimate.Read(TimeSpan.FromSeconds(8)).Remaining);

        estimate.Report(new ExportProgress(ExportStage.Encoding, 50), TimeSpan.FromSeconds(9));
        estimate.Report(new ExportProgress(ExportStage.Encoding, 49), TimeSpan.FromSeconds(10));
        Assert.False(estimate.Read(TimeSpan.FromSeconds(10.1)).IsOverdue);
        var stalled = estimate.Read(TimeSpan.FromSeconds(11));
        Assert.Equal(50, stalled.Percent);
        Assert.True(stalled.IsOverdue);
        Assert.Null(stalled.Remaining);

        estimate.Report(new ExportProgress(ExportStage.Encoding, 75), TimeSpan.FromSeconds(12));
        var resumed = estimate.Read(TimeSpan.FromSeconds(12));
        Assert.False(resumed.IsOverdue);
        Assert.Equal(TimeSpan.FromSeconds(4), resumed.Remaining);
    }
}
