using MapPerformanceAnalyser.Core.Profiling;

namespace MapPerformanceAnalyser.Tests;

public sealed class FrameTimeTrackerTests
{
    [Fact]
    public void Steady60Fps_ComputesAccurateMetricsWithoutSpikes()
    {
        var tracker = new FrameTimeTracker(capacity: 120);
        for (int i = 0; i < 100; i++)
            tracker.RecordFrame(1f / 60f, "Kurokawa");

        var snap = tracker.GetSnapshot(managedHeapMb: 128.5);

        Assert.Equal(100, snap.SampleCount);
        Assert.InRange(snap.AverageFps, 59.5f, 60.5f);
        Assert.InRange(snap.OnePercentLowFps, 59.5f, 60.5f);
        Assert.InRange(snap.JitterMs, 0f, 0.1f);
        Assert.Equal(0, snap.TotalSpikeCount);
        Assert.Equal(128.5, snap.ManagedHeapMb, 2);
    }

    [Fact]
    public void StutterSpike_IsDetectedAndLoggedWithCoordinates()
    {
        var tracker = new FrameTimeTracker(capacity: 120) { StutterThresholdMs = 30f };
        for (int i = 0; i < 40; i++)
            tracker.RecordFrame(1f / 60f, "Kurokawa", 10f, 2f, 20f);

        // Inject a 65ms stutter frame
        tracker.RecordFrame(0.065f, "Kurokawa", 142f, 5f, -88f);

        var snap = tracker.GetSnapshot();
        var spikes = tracker.GetRecentSpikes();

        Assert.Equal(1, snap.TotalSpikeCount);
        Assert.Single(spikes);
        Assert.Equal("Kurokawa", spikes[0].SceneName);
        Assert.Equal(142f, spikes[0].WorldX);
        Assert.True(snap.OnePercentLowFps < 20f);
    }

    [Fact]
    public void SparklineAndReset_WorkAsExpected()
    {
        var tracker = new FrameTimeTracker(capacity: 64);
        for (int i = 0; i < 20; i++)
            tracker.RecordFrame(0.016f);

        string spark = tracker.BuildAsciiSparkline(width: 16);
        Assert.Equal(16, spark.Length);

        tracker.Reset();
        var empty = tracker.GetSnapshot();
        Assert.Equal(0, empty.SampleCount);
        Assert.Empty(tracker.GetRecentSpikes());
    }
}
