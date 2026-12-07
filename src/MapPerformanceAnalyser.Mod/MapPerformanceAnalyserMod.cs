using System.Diagnostics;
using System.Reflection;
using C2ML.API.Attributes;
using C2ML.API.Core;
using C2ML.API.Keybinds;
using MapPerformanceAnalyser.Core.Export;
using MapPerformanceAnalyser.Core.Models;
using MapPerformanceAnalyser.Core.Profiling;
using MapPerformanceAnalyser.Mod.Runtime;
using MapPerformanceAnalyser.Mod.UI;
using UnityEngine;

namespace MapPerformanceAnalyser.Mod;

/// <summary>
/// C2ML Map Performance Analyser mod entry point for CarX Drift Racing Online 2.
/// Provides real-time frame-time telemetry, on-demand deep scene/VRAM/collider audits,
/// spatial drive hotspot recording, and HTML/JSON/CSV report export.
/// </summary>
[C2MLMeta("Map Performance Analyser", "1.0.0", "WrapWorkX")]
public sealed class MapPerformanceAnalyserMod : BaseMod
{
    public const string ModVersion = "1.0.0";
    private const string KeyToggleHud = "Toggle Floating HUD";
    private const string KeyRunAudit = "Run Deep Map Audit";
    private const string KeyToggleRec = "Toggle Drive Recorder";

    private readonly FrameTimeTracker _tracker = new(capacity: 600, maxSpikeLog: 40);
    private readonly HotspotRecorder _recorder = new();
    private readonly AnalyserMenuRenderer _menuRenderer = new();
    private readonly Stopwatch _sessionClock = Stopwatch.StartNew();

    private SceneAuditSnapshot? _lastAudit;
    private PerformanceEvaluation? _lastEvaluation;
    private DriveSessionSummary? _lastDriveSession;
    private ExportBundleResult? _lastExport;
    private string? _statusMessage;

    private int _lastSampledFrame = -1;
    private string _lastSceneName = string.Empty;
    private bool _prevHudKeyDown;
    private bool _prevAuditKeyDown;
    private bool _prevRecKeyDown;

    public bool ShowFloatingHud { get; private set; }
    public bool AutoAuditOnSceneChange { get; private set; }
    public float StutterThresholdMs { get; private set; } = 33.3f;
    public float RecorderSampleIntervalSeconds { get; private set; } = 0.5f;

    public FrameTimeTracker Tracker => _tracker;
    public bool IsRecordingDrive => _recorder.IsRecording;
    public int RecordedSampleCount => _recorder.SampleCount;

    public override string GetModGUID() => "com.wrapworkx.c2ml.mapperformanceanalyser";

    public override byte[] GetModIcon()
    {
        using Stream? stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("C2ML.MapPerformanceAnalyser.icon.png");
        if (stream == null)
            return null!;

        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    public override void OnLoad()
    {
        ShowFloatingHud = Config.GetBool("show_hud", false);
        AutoAuditOnSceneChange = Config.GetBool("auto_audit_on_scene", false);
        StutterThresholdMs = Math.Clamp(Config.GetFloat("stutter_threshold_ms", 33.3f), 16f, 100f);
        RecorderSampleIntervalSeconds = Math.Clamp(Config.GetFloat("recorder_interval_s", 0.5f), 0.2f, 2.0f);

        _tracker.StutterThresholdMs = StutterThresholdMs;
        _recorder.SampleIntervalSeconds = RecorderSampleIntervalSeconds;

        KeybindManager.RegisterKeybind(Meta.Name, KeyToggleHud, (int)VirtualKey.F7);
        KeybindManager.RegisterKeybind(Meta.Name, KeyRunAudit, (int)VirtualKey.F8);
        KeybindManager.RegisterKeybind(Meta.Name, KeyToggleRec, (int)VirtualKey.F9);

        Logger.LogSuccess($"Map Performance Analyser v{ModVersion} loaded.");
    }

    public override void OnUnload()
    {
        if (_recorder.IsRecording)
            _lastDriveSession = _recorder.Stop();

        Config.Save();
        Logger.Log("Map Performance Analyser unloaded.");
    }

    public override void ShowMenu()
    {
        TickFrameOnce();
        PollKeybinds();

        string sceneName = UnitySceneAuditor.GetActiveSceneName();
        double heapMb = GC.GetTotalMemory(false) / (1024.0 * 1024.0);
        var telemetry = _tracker.GetSnapshot(heapMb);

        // Always draw standalone floating HUD when enabled
        if (ShowFloatingHud)
        {
            bool hudOpen = ShowFloatingHud;
            FloatingHudRenderer.Draw(
                ref hudOpen,
                sceneName,
                telemetry,
                _lastAudit,
                _lastEvaluation,
                _recorder.IsRecording,
                _recorder.SampleCount);
            if (hudOpen != ShowFloatingHud)
                SetShowFloatingHud(hudOpen);
        }

        switch (CurrentSubPage)
        {
            case "Telemetry":
                _menuRenderer.DrawTelemetryPage(this, telemetry);
                return;
            case "Meshes":
                _menuRenderer.DrawMeshesPage(this, _lastAudit);
                return;
            case "Textures":
                _menuRenderer.DrawTexturesPage(this, _lastAudit);
                return;
            case "Colliders":
                _menuRenderer.DrawCollidersPage(this, _lastAudit);
                return;
            case "Lighting":
                _menuRenderer.DrawLightingPage(this, _lastAudit);
                return;
            case "Recorder":
                var activeOrLast = _recorder.IsRecording ? _recorder.GetCurrentSummary() : _lastDriveSession;
                _menuRenderer.DrawRecorderPage(this, activeOrLast, _lastExport);
                return;
            case "Settings":
                _menuRenderer.DrawSettingsPage(this);
                return;
        }

        _menuRenderer.DrawMainDashboard(
            this,
            sceneName,
            telemetry,
            _lastAudit,
            _lastEvaluation,
            _lastDriveSession,
            _lastExport,
            _statusMessage);
    }

    public void TriggerDeepAudit()
    {
        try
        {
            _lastAudit = UnitySceneAuditor.RunDeepAudit();
            var telemetry = _tracker.GetSnapshot(_lastAudit.ManagedHeapMb);
            _lastEvaluation = PerformanceGrader.Evaluate(_lastAudit, telemetry);
            _statusMessage = $"Audit complete: Grade {_lastEvaluation.Grade} ({_lastEvaluation.Score}/100) in {_lastAudit.ScanDurationMs:F1} ms.";
            Logger.LogSuccess($"[Audit] {_lastAudit.SceneName}: Grade {_lastEvaluation.Grade} ({_lastEvaluation.Score}/100), {_lastAudit.TotalTriangles:N0} tris, {_lastAudit.TotalEstimatedTextureVramMb:F1} MB VRAM.");
        }
        catch (Exception ex)
        {
            _statusMessage = $"Audit failed: {ex.Message}";
            Logger.LogError($"Deep audit error: {ex}");
        }
    }

    public void ToggleDriveRecording()
    {
        if (_recorder.IsRecording)
        {
            _lastDriveSession = _recorder.Stop();
            _statusMessage = $"Drive recording stopped ({_lastDriveSession.SampleCount} samples, min {_lastDriveSession.MinFps:F1} FPS).";
            Logger.LogSuccess(_statusMessage);
        }
        else
        {
            string sceneName = UnitySceneAuditor.GetActiveSceneName();
            _recorder.Start(sceneName);
            _statusMessage = $"Recording drive hotspots on '{sceneName}'...";
            Logger.Log(_statusMessage);
        }
    }

    public void ExportReportBundle()
    {
        try
        {
            if (_lastAudit == null)
                TriggerDeepAudit();

            double heapMb = GC.GetTotalMemory(false) / (1024.0 * 1024.0);
            var telemetry = _tracker.GetSnapshot(heapMb);
            var session = _recorder.IsRecording ? _recorder.GetCurrentSummary() : _lastDriveSession;

            var report = new MapPerformanceReport(
                ModVersion,
                DateTime.UtcNow,
                _lastAudit,
                _lastEvaluation,
                telemetry,
                session,
                _tracker.GetRecentSpikes());

            string reportsDir = GetReportsDirectory();
            _lastExport = ReportExporter.WriteBundle(reportsDir, report);
            _statusMessage = $"Report exported to {Path.GetFileName(_lastExport.HtmlPath)}";
            Logger.LogSuccess($"Exported report bundle to {_lastExport.OutputDirectory}");
        }
        catch (Exception ex)
        {
            _statusMessage = $"Export failed: {ex.Message}";
            Logger.LogError($"Report export error: {ex}");
        }
    }

    public void SetShowFloatingHud(bool value)
    {
        ShowFloatingHud = value;
        Config.Set("show_hud", value);
    }

    public void SetAutoAuditOnSceneChange(bool value)
    {
        AutoAuditOnSceneChange = value;
        Config.Set("auto_audit_on_scene", value);
    }

    public void SetStutterThresholdMs(float value)
    {
        StutterThresholdMs = Math.Clamp(value, 16f, 100f);
        _tracker.StutterThresholdMs = StutterThresholdMs;
        Config.Set("stutter_threshold_ms", StutterThresholdMs);
    }

    public void SetRecorderSampleInterval(float value)
    {
        RecorderSampleIntervalSeconds = Math.Clamp(value, 0.2f, 2.0f);
        _recorder.SampleIntervalSeconds = RecorderSampleIntervalSeconds;
        Config.Set("recorder_interval_s", RecorderSampleIntervalSeconds);
    }

    private void OnBeforeRenderTick()
    {
        TickFrameOnce();
        PollKeybinds();
    }

    private void TickFrameOnce()
    {
        try
        {
            int frame = Time.frameCount;
            if (frame == _lastSampledFrame)
                return;
            _lastSampledFrame = frame;

            string sceneName = UnitySceneAuditor.GetActiveSceneName();
            Vector3 pos = UnitySceneAuditor.GetActiveCameraPosition();
            float dt = Time.unscaledDeltaTime;

            _tracker.RecordFrame(dt, sceneName, pos.x, pos.y, pos.z);

            if (!string.Equals(sceneName, _lastSceneName, StringComparison.Ordinal))
            {
                _lastSceneName = sceneName;
                if (AutoAuditOnSceneChange && !string.IsNullOrWhiteSpace(sceneName))
                    TriggerDeepAudit();
            }

            if (_recorder.IsRecording && dt > 0f)
            {
                float ms = dt * 1000f;
                float fps = 1000f / Math.Max(0.1f, ms);
                float heapMb = (float)(GC.GetTotalMemory(false) / (1024.0 * 1024.0));
                int renderers = _lastAudit?.TotalActiveRenderers ?? 0;
                _recorder.TryRecordSample(_sessionClock.Elapsed.TotalSeconds, pos.x, pos.y, pos.z, fps, ms, heapMb, renderers);
            }
        }
        catch
        {
            // Never throw inside a per-frame render callback
        }
    }

    private void PollKeybinds()
    {
        bool hudDown = KeybindManager.IsKeyPressed(KeybindManager.GetKeybind(Meta.Name, KeyToggleHud));
        if (hudDown && !_prevHudKeyDown)
            SetShowFloatingHud(!ShowFloatingHud);
        _prevHudKeyDown = hudDown;

        bool auditDown = KeybindManager.IsKeyPressed(KeybindManager.GetKeybind(Meta.Name, KeyRunAudit));
        if (auditDown && !_prevAuditKeyDown)
            TriggerDeepAudit();
        _prevAuditKeyDown = auditDown;

        bool recDown = KeybindManager.IsKeyPressed(KeybindManager.GetKeybind(Meta.Name, KeyToggleRec));
        if (recDown && !_prevRecKeyDown)
            ToggleDriveRecording();
        _prevRecKeyDown = recDown;
    }

    private static string GetReportsDirectory()
    {
        // Write alongside C2ML\Reports\MapPerformanceAnalyser when running in game
        string baseDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "C2ML", "Reports", "MapPerformanceAnalyser");
        return baseDir;
    }
}
