namespace MapPerformanceAnalyser.Core.Models;

/// <summary>
/// A single spatial performance sample captured while driving through a map.
/// </summary>
public sealed record HotspotSample(
    double ElapsedSeconds,
    float WorldX,
    float WorldY,
    float WorldZ,
    float Fps,
    float FrameTimeMs,
    float ManagedHeapMb,
    int ActiveRenderers);

/// <summary>
/// A spatially clustered performance drop hotspot aggregated from nearby drive samples.
/// </summary>
public sealed record HotspotCluster(
    float CenterX,
    float CenterY,
    float CenterZ,
    float MinFps,
    float AvgFps,
    float PeakFrameTimeMs,
    int SampleCount);

/// <summary>
/// A recorded frame-time stutter spike event.
/// </summary>
public sealed record StutterSpikeEvent(
    DateTime TimestampUtc,
    string SceneName,
    float FrameTimeMs,
    float BaselineMs,
    float WorldX,
    float WorldY,
    float WorldZ);

/// <summary>
/// Aggregated statistics for a completed or in-progress drive profiling session.
/// </summary>
public sealed record DriveSessionSummary(
    string SceneName,
    DateTime StartedAtUtc,
    double DurationSeconds,
    int SampleCount,
    float AverageFps,
    float MinFps,
    float MaxFps,
    float OnePercentLowFps,
    float PeakFrameTimeMs,
    IReadOnlyList<HotspotCluster> WorstHotspots,
    IReadOnlyList<HotspotSample> Samples);
