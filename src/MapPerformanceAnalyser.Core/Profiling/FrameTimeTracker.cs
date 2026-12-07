using MapPerformanceAnalyser.Core.Models;

namespace MapPerformanceAnalyser.Core.Profiling;

/// <summary>
/// Immutable telemetry snapshot computed from the rolling frame-time buffer.
/// </summary>
public sealed record FrameTimeSnapshot(
    int SampleCount,
    float InstantFps,
    float AverageFps,
    float AverageFrameTimeMs,
    float OnePercentLowFps,
    float PointOnePercentLowFps,
    float MinFrameTimeMs,
    float MaxFrameTimeMs,
    float JitterMs,
    int TotalSpikeCount,
    double ManagedHeapMb);

/// <summary>
/// Allocation-minimal ring-buffer frame-time tracker with 1% / 0.1% lows, jitter,
/// stutter spike logging, and ASCII sparkline rendering.
/// </summary>
public sealed class FrameTimeTracker
{
    private readonly float[] _samplesMs;
    private readonly float[] _scratchSorted;
    private readonly List<StutterSpikeEvent> _recentSpikes = new();
    private readonly int _maxSpikeLog;
    private readonly object _sync = new();

    private int _writeIndex;
    private int _count;
    private int _totalSpikes;
    private float _lastFrameMs;

    /// <summary>
    /// Frame time threshold (ms) above which a frame is flagged as a stutter spike
    /// (provided it also exceeds 1.5x the rolling average, or exceeds 2x this threshold unconditionally).
    /// </summary>
    public float StutterThresholdMs { get; set; } = 33.3f;

    public FrameTimeTracker(int capacity = 600, int maxSpikeLog = 40)
    {
        if (capacity < 10)
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be at least 10.");
        if (maxSpikeLog < 1)
            throw new ArgumentOutOfRangeException(nameof(maxSpikeLog), "Max spike log must be at least 1.");

        _samplesMs = new float[capacity];
        _scratchSorted = new float[capacity];
        _maxSpikeLog = maxSpikeLog;
    }

    public int Capacity => _samplesMs.Length;

    /// <summary>
    /// Records a single frame's unscaled delta time (in seconds).
    /// </summary>
    public void RecordFrame(
        float unscaledDeltaSeconds,
        string sceneName = "",
        float worldX = 0f,
        float worldY = 0f,
        float worldZ = 0f)
    {
        if (float.IsNaN(unscaledDeltaSeconds) || float.IsInfinity(unscaledDeltaSeconds) || unscaledDeltaSeconds <= 0f)
            return;

        // Clamp absurd pause/alt-tab gaps (> 2000ms) so metrics remain meaningful
        float ms = Math.Clamp(unscaledDeltaSeconds * 1000f, 0.1f, 2000f);

        lock (_sync)
        {
            float baselineMs = _count >= 15 ? ComputeRollingAverageUnlocked() : 16.67f;

            _samplesMs[_writeIndex] = ms;
            _writeIndex = (_writeIndex + 1) % _samplesMs.Length;
            if (_count < _samplesMs.Length)
                _count++;
            _lastFrameMs = ms;

            bool isSpike = (ms >= StutterThresholdMs && ms >= baselineMs * 1.5f)
                        || (ms >= StutterThresholdMs * 2.0f);

            if (isSpike && _count >= 15)
            {
                _totalSpikes++;
                _recentSpikes.Add(new StutterSpikeEvent(
                    DateTime.UtcNow,
                    string.IsNullOrWhiteSpace(sceneName) ? "Unknown" : sceneName,
                    ms,
                    baselineMs,
                    worldX,
                    worldY,
                    worldZ));

                if (_recentSpikes.Count > _maxSpikeLog)
                    _recentSpikes.RemoveAt(0);
            }
        }
    }

    public void Reset()
    {
        lock (_sync)
        {
            Array.Clear(_samplesMs, 0, _samplesMs.Length);
            _writeIndex = 0;
            _count = 0;
            _totalSpikes = 0;
            _lastFrameMs = 0f;
            _recentSpikes.Clear();
        }
    }

    public FrameTimeSnapshot GetSnapshot(double managedHeapMb = 0.0)
    {
        lock (_sync)
        {
            if (_count == 0)
            {
                return new FrameTimeSnapshot(
                    0, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, _totalSpikes, managedHeapMb);
            }

            float sum = 0f;
            for (int i = 0; i < _count; i++)
            {
                float v = _samplesMs[i];
                _scratchSorted[i] = v;
                sum += v;
            }

            Array.Sort(_scratchSorted, 0, _count);

            float avgMs = sum / _count;
            float minMs = _scratchSorted[0];
            float maxMs = _scratchSorted[_count - 1];

            // Standard deviation (frame-time jitter)
            double varSum = 0.0;
            for (int i = 0; i < _count; i++)
            {
                double diff = _scratchSorted[i] - avgMs;
                varSum += diff * diff;
            }
            float jitterMs = (float)Math.Sqrt(varSum / _count);

            // 1% low = average of worst 1% frame times (highest ms values at top of sorted array)
            float p99Ms = AverageTopTail(_scratchSorted, _count, 0.01);
            float p999Ms = AverageTopTail(_scratchSorted, _count, 0.001);

            float instantFps = _lastFrameMs > 0f ? 1000f / _lastFrameMs : 0f;
            float avgFps = avgMs > 0f ? 1000f / avgMs : 0f;
            float low1Fps = p99Ms > 0f ? 1000f / p99Ms : 0f;
            float low01Fps = p999Ms > 0f ? 1000f / p999Ms : 0f;

            return new FrameTimeSnapshot(
                _count,
                instantFps,
                avgFps,
                avgMs,
                low1Fps,
                low01Fps,
                minMs,
                maxMs,
                jitterMs,
                _totalSpikes,
                managedHeapMb);
        }
    }

    public IReadOnlyList<StutterSpikeEvent> GetRecentSpikes()
    {
        lock (_sync)
        {
            return _recentSpikes.ToArray();
        }
    }

    /// <summary>
    /// Returns the most recent N frame times in chronological order (oldest -> newest).
    /// </summary>
    public float[] GetRecentFrameTimesMs(int maxSamples = 120)
    {
        lock (_sync)
        {
            if (_count == 0)
                return Array.Empty<float>();

            int take = Math.Min(_count, Math.Max(1, maxSamples));
            var result = new float[take];
            int start = (_writeIndex - take + _samplesMs.Length) % _samplesMs.Length;
            for (int i = 0; i < take; i++)
                result[i] = _samplesMs[(start + i) % _samplesMs.Length];
            return result;
        }
    }

    /// <summary>
    /// Renders a compact ASCII bar sparkline of recent frame times for ImGui monospace display.
    /// </summary>
    public string BuildAsciiSparkline(int width = 48, float scaleMaxMs = 50f)
    {
        const string blocks = " .:-=+*#%@";
        float[] recent = GetRecentFrameTimesMs(width);
        if (recent.Length == 0)
            return new string('.', width);

        var chars = new char[recent.Length];
        float maxScale = Math.Max(10f, scaleMaxMs);
        for (int i = 0; i < recent.Length; i++)
        {
            float normalized = Math.Clamp(recent[i] / maxScale, 0f, 1f);
            int idx = (int)Math.Round(normalized * (blocks.Length - 1));
            chars[i] = blocks[idx];
        }
        return new string(chars);
    }

    private float ComputeRollingAverageUnlocked()
    {
        float sum = 0f;
        for (int i = 0; i < _count; i++)
            sum += _samplesMs[i];
        return _count > 0 ? sum / _count : 16.67f;
    }

    private static float AverageTopTail(float[] sortedAsc, int count, double tailFraction)
    {
        int tailCount = Math.Max(1, (int)Math.Ceiling(count * tailFraction));
        float sum = 0f;
        for (int i = count - tailCount; i < count; i++)
            sum += sortedAsc[i];
        return sum / tailCount;
    }
}
