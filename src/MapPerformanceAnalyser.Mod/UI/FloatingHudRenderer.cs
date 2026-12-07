using MapPerformanceAnalyser.Core.Models;
using MapPerformanceAnalyser.Core.Profiling;
using C2ML.API.Menu;

namespace MapPerformanceAnalyser.Mod.UI;

/// <summary>
/// Compact, standalone ImGui floating HUD window (BeginWindow/EndWindow)
/// that displays live FPS, 1% low, frame time, map grade, and recording state.
/// </summary>
public static class FloatingHudRenderer
{
    public static void Draw(
        ref bool isOpen,
        string sceneName,
        FrameTimeSnapshot telemetry,
        SceneAuditSnapshot? lastAudit,
        PerformanceEvaluation? lastEval,
        bool isRecording,
        int recordedSamples)
    {
        if (!isOpen)
            return;

        bool visible = ImGuiAPI.BeginWindow("Map Perf HUD##c2ml_map_perf_hud", ref isOpen);
        if (visible)
        {
            string fpsColor = telemetry.AverageFps >= 60f
                ? "#4ade80"
                : telemetry.AverageFps >= 40f ? "#facc15" : "#ff007f";

            ImGuiAPI.ColoredText($"<{fpsColor}>FPS {telemetry.InstantFps:F0}</color>  |  Avg {telemetry.AverageFps:F1}  |  1% Low {telemetry.OnePercentLowFps:F1}");
            ImGuiAPI.Text($"Frame: {telemetry.AverageFrameTimeMs:F2} ms  |  Jitter: {telemetry.JitterMs:F2} ms  |  Spikes: {telemetry.TotalSpikeCount}");
            ImGuiAPI.Text($"Map: {sceneName}  |  Heap: {telemetry.ManagedHeapMb:F0} MB");

            if (lastAudit != null && lastEval != null)
            {
                string gradeColor = GetGradeColor(lastEval.Grade);
                ImGuiAPI.ColoredText(
                    $"Grade: <{gradeColor}>{lastEval.Grade}</color> ({lastEval.Score}/100)  |  " +
                    $"Tris: {lastAudit.TotalTriangles / 1000.0:F0}k  |  VRAM: {lastAudit.TotalEstimatedTextureVramMb:F0} MB");
            }

            if (isRecording)
            {
                ImGuiAPI.ColoredText($"<#ff007f>[REC]</color> Drive profiler active ({recordedSamples} samples)");
            }
        }
        ImGuiAPI.EndWindow();
    }

    public static string GetGradeColor(PerformanceGrade grade) => grade switch
    {
        PerformanceGrade.S => "#c8ff00",
        PerformanceGrade.A => "#4ade80",
        PerformanceGrade.B => "#38bdf8",
        PerformanceGrade.C => "#facc15",
        PerformanceGrade.D => "#fb923c",
        _ => "#ff007f"
    };
}
