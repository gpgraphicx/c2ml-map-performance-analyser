using MapPerformanceAnalyser.Core.Models;

namespace MapPerformanceAnalyser.Core.Profiling;

/// <summary>
/// Records spatial performance samples during a drive session and clusters
/// worst-FPS map coordinates so map makers can locate exact bottleneck corners.
/// </summary>
public sealed class HotspotRecorder
{
    private readonly List<HotspotSample> _samples = new();
    private readonly object _sync = new();
    private DateTime _startedAtUtc;
    private double _lastSampleElapsed = double.NegativeInfinity;
    private string _sceneName = "Unknown";

    public bool IsRecording { get; private set; }
    public double SampleIntervalSeconds { get; set; } = 0.5;
    public int MaxSamples { get; set; } = 7200; // 1 hour at 0.5s intervals

    public void Start(string sceneName)
    {
        lock (_sync)
        {
            _samples.Clear();
            _sceneName = string.IsNullOrWhiteSpace(sceneName) ? "Unknown" : sceneName;
            _startedAtUtc = DateTime.UtcNow;
            _lastSampleElapsed = double.NegativeInfinity;
            IsRecording = true;
        }
    }

    public DriveSessionSummary Stop(float clusterRadiusMeters = 25f, int maxClusters = 10)
    {
        lock (_sync)
        {
            IsRecording = false;
            return BuildSummaryUnlocked(clusterRadiusMeters, maxClusters);
        }
    }

    /// <summary>
    /// Attempts to record a spatial sample if recording is active and the sample interval has elapsed.
    /// </summary>
    public bool TryRecordSample(
        double elapsedSeconds,
        float worldX,
        float worldY,
        float worldZ,
        float fps,
        float frameTimeMs,
        float managedHeapMb,
        int activeRenderers)
    {
        lock (_sync)
        {
            if (!IsRecording)
                return false;

            if (elapsedSeconds - _lastSampleElapsed < SampleIntervalSeconds)
                return false;

            if (_samples.Count >= MaxSamples)
                return false;

            _lastSampleElapsed = elapsedSeconds;
            _samples.Add(new HotspotSample(
                elapsedSeconds,
                worldX,
                worldY,
                worldZ,
                fps,
                frameTimeMs,
                managedHeapMb,
                activeRenderers));
            return true;
        }
    }

    public DriveSessionSummary GetCurrentSummary(float clusterRadiusMeters = 25f, int maxClusters = 10)
    {
        lock (_sync)
        {
            return BuildSummaryUnlocked(clusterRadiusMeters, maxClusters);
        }
    }

    public int SampleCount
    {
        get
        {
            lock (_sync) { return _samples.Count; }
        }
    }

    private DriveSessionSummary BuildSummaryUnlocked(float clusterRadiusMeters, int maxClusters)
    {
        if (_samples.Count == 0)
        {
            return new DriveSessionSummary(
                _sceneName,
                _startedAtUtc,
                0.0,
                0,
                0f,
                0f,
                0f,
                0f,
                0f,
                Array.Empty<HotspotCluster>(),
                Array.Empty<HotspotSample>());
        }

        double duration = _samples[^1].ElapsedSeconds - _samples[0].ElapsedSeconds;
        float sumFps = 0f;
        float minFps = float.MaxValue;
        float maxFps = float.MinValue;
        float peakMs = 0f;

        var frameTimes = new float[_samples.Count];
        for (int i = 0; i < _samples.Count; i++)
        {
            var s = _samples[i];
            sumFps += s.Fps;
            if (s.Fps < minFps) minFps = s.Fps;
            if (s.Fps > maxFps) maxFps = s.Fps;
            if (s.FrameTimeMs > peakMs) peakMs = s.FrameTimeMs;
            frameTimes[i] = s.FrameTimeMs;
        }

        Array.Sort(frameTimes);
        int tailCount = Math.Max(1, (int)Math.Ceiling(frameTimes.Length * 0.01));
        float tailSum = 0f;
        for (int i = frameTimes.Length - tailCount; i < frameTimes.Length; i++)
            tailSum += frameTimes[i];
        float onePercentLowFps = tailSum > 0f ? 1000f / (tailSum / tailCount) : 0f;

        var clusters = ClusterWorstHotspots(_samples, Math.Max(5f, clusterRadiusMeters), Math.Max(1, maxClusters));

        return new DriveSessionSummary(
            _sceneName,
            _startedAtUtc,
            Math.Max(0.0, duration),
            _samples.Count,
            sumFps / _samples.Count,
            minFps,
            maxFps,
            onePercentLowFps,
            peakMs,
            clusters,
            _samples.ToArray());
    }

    /// <summary>
    /// Greedy spatial clustering sorted by lowest FPS first so each reported hotspot
    /// represents a distinct location on the track.
    /// </summary>
    public static IReadOnlyList<HotspotCluster> ClusterWorstHotspots(
        IReadOnlyList<HotspotSample> samples,
        float radiusMeters = 25f,
        int maxClusters = 10)
    {
        if (samples.Count == 0)
            return Array.Empty<HotspotCluster>();

        float radiusSq = radiusMeters * radiusMeters;
        var sorted = samples.OrderBy(s => s.Fps).ToList();
        var used = new bool[sorted.Count];
        var clusters = new List<HotspotCluster>();

        for (int i = 0; i < sorted.Count && clusters.Count < maxClusters; i++)
        {
            if (used[i])
                continue;

            var seed = sorted[i];
            used[i] = true;

            double sumX = seed.WorldX;
            double sumY = seed.WorldY;
            double sumZ = seed.WorldZ;
            double sumFps = seed.Fps;
            float minFps = seed.Fps;
            float peakMs = seed.FrameTimeMs;
            int count = 1;

            for (int j = i + 1; j < sorted.Count; j++)
            {
                if (used[j])
                    continue;

                var other = sorted[j];
                float dx = other.WorldX - seed.WorldX;
                float dy = other.WorldY - seed.WorldY;
                float dz = other.WorldZ - seed.WorldZ;
                if (dx * dx + dy * dy + dz * dz <= radiusSq)
                {
                    used[j] = true;
                    sumX += other.WorldX;
                    sumY += other.WorldY;
                    sumZ += other.WorldZ;
                    sumFps += other.Fps;
                    if (other.Fps < minFps) minFps = other.Fps;
                    if (other.FrameTimeMs > peakMs) peakMs = other.FrameTimeMs;
                    count++;
                }
            }

            clusters.Add(new HotspotCluster(
                (float)(sumX / count),
                (float)(sumY / count),
                (float)(sumZ / count),
                minFps,
                (float)(sumFps / count),
                peakMs,
                count));
        }

        return clusters;
    }
}
