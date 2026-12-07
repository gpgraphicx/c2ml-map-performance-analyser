using MapPerformanceAnalyser.Core.Profiling;

namespace MapPerformanceAnalyser.Tests;

public sealed class HotspotRecorderTests
{
    [Fact]
    public void Recorder_ThrottlesByIntervalAndClustersDistinctCorners()
    {
        var recorder = new HotspotRecorder { SampleIntervalSeconds = 0.5 };
        recorder.Start("Kurokawa");

        // Corner A (low FPS around x=100, z=100)
        Assert.True(recorder.TryRecordSample(0.0, 100f, 0f, 100f, 34f, 29.4f, 200f, 500));
        Assert.False(recorder.TryRecordSample(0.2, 101f, 0f, 101f, 33f, 30.3f, 200f, 500)); // throttled
        Assert.True(recorder.TryRecordSample(0.6, 106f, 0f, 104f, 31f, 32.2f, 201f, 510));

        // Straightaway (high FPS)
        Assert.True(recorder.TryRecordSample(1.2, 250f, 0f, 100f, 85f, 11.7f, 202f, 310));

        // Corner B (medium-low FPS around x=-150, z=-200)
        Assert.True(recorder.TryRecordSample(1.8, -150f, 0f, -200f, 42f, 23.8f, 203f, 440));

        var summary = recorder.Stop(clusterRadiusMeters: 25f, maxClusters: 5);

        Assert.False(recorder.IsRecording);
        Assert.Equal(4, summary.SampleCount);
        Assert.Equal(31f, summary.MinFps);
        Assert.Equal(85f, summary.MaxFps);
        Assert.Equal(3, summary.WorstHotspots.Count);
        // Worst hotspot should be Corner A (merged 2 samples)
        Assert.Equal(2, summary.WorstHotspots[0].SampleCount);
        Assert.Equal(31f, summary.WorstHotspots[0].MinFps);
    }
}
