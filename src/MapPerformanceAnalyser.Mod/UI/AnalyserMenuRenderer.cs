using C2ML.API.Menu;
using MapPerformanceAnalyser.Core.Export;
using MapPerformanceAnalyser.Core.Models;
using MapPerformanceAnalyser.Core.Profiling;

namespace MapPerformanceAnalyser.Mod.UI;

/// <summary>
/// Draws the main C2ML dashboard and all 7 sub-pages using C2ML.API.Menu.ImGuiAPI.
/// Always pairs BeginXxx/EndXxx unconditionally to keep ImGui stack integrity.
/// </summary>
public sealed class AnalyserMenuRenderer
{
    private int _meshFilterIndex; // 0 = All, 1 = Shadow Casters, 2 = No LOD

    public void DrawMainDashboard(
        MapPerformanceAnalyserMod mod,
        string sceneName,
        FrameTimeSnapshot telemetry,
        SceneAuditSnapshot? audit,
        PerformanceEvaluation? eval,
        DriveSessionSummary? lastSession,
        ExportBundleResult? lastExport,
        string? statusMessage)
    {
        // Header telemetry card
        bool perfOpen = ImGuiAPI.BeginCard("##mpa_live_card");
        if (perfOpen)
        {
            ImGuiAPI.ColoredText($"<#c8ff00>// MAP:</color> {sceneName}");
            ImGuiAPI.SameLine(0f, 12f);
            if (eval != null)
            {
                var badgeKind = eval.Grade switch
                {
                    PerformanceGrade.S or PerformanceGrade.A => BadgeKind.Ok,
                    PerformanceGrade.B or PerformanceGrade.C => BadgeKind.Warning,
                    _ => BadgeKind.Problem
                };
                ImGuiAPI.Badge($"Grade {eval.Grade} ({eval.Score}/100)", badgeKind);
            }
            else
            {
                ImGuiAPI.Badge("Not Audited", BadgeKind.Info);
            }

            ImGuiAPI.Spacing();
            string fpsColor = telemetry.AverageFps >= 60f ? "#4ade80" : telemetry.AverageFps >= 40f ? "#facc15" : "#ff007f";
            ImGuiAPI.ColoredText(
                $"<{fpsColor}>FPS: {telemetry.InstantFps:F0}</color>  |  Avg: {telemetry.AverageFps:F1}  |  " +
                $"1% Low: {telemetry.OnePercentLowFps:F1}  |  0.1% Low: {telemetry.PointOnePercentLowFps:F1}");
            ImGuiAPI.Text(
                $"Frame: {telemetry.AverageFrameTimeMs:F2} ms  |  Jitter: {telemetry.JitterMs:F2} ms  |  " +
                $"Spikes: {telemetry.TotalSpikeCount}  |  Heap: {telemetry.ManagedHeapMb:F0} MB");
        }
        ImGuiAPI.EndCard();

        ImGuiAPI.Spacing();

        // Primary action row
        float rowW = ImGuiAPI.GetContentRegionAvailX();
        float btnW = Math.Max(80f, (rowW - 12f) / 3f);

        if (ImGuiAPI.PrimaryButton("Run Deep Audit", btnW))
            mod.TriggerDeepAudit();

        ImGuiAPI.SameLine(0f, 6f);
        if (mod.IsRecordingDrive)
        {
            if (ImGuiAPI.DangerButton($"Stop Rec ({mod.RecordedSampleCount})", btnW))
                mod.ToggleDriveRecording();
        }
        else
        {
            if (ImGuiAPI.SecondaryButton("Start Drive Rec", btnW))
                mod.ToggleDriveRecording();
        }

        ImGuiAPI.SameLine(0f, 6f);
        if (ImGuiAPI.Button("Export Report", btnW))
            mod.ExportReportBundle();

        if (!string.IsNullOrWhiteSpace(statusMessage))
        {
            ImGuiAPI.Spacing();
            ImGuiAPI.ColoredText($"<#c8ff00>{statusMessage}</color>");
        }

        ImGuiAPI.Spacing();
        ImGuiAPI.Separator();
        ImGuiAPI.Spacing();

        // Audit summary & top findings
        if (audit != null && eval != null)
        {
            bool sumOpen = ImGuiAPI.BeginGroupBox("##mpa_summary", $"Last Audit ({audit.ScanDurationMs:F1} ms)");
            if (sumOpen)
            {
                ImGuiAPI.Text($"Triangles: {audit.TotalTriangles:N0}   |   Renderers: {audit.TotalActiveRenderers:N0} (Shadows: {audit.ShadowCastingRenderers:N0})");
                ImGuiAPI.Text($"Textures: {audit.TotalTextures:N0} ({audit.TotalEstimatedTextureVramMb:F1} MB)   |   NPOT: {audit.NonPowerOfTwoTextureCount}   |   >2K: {audit.OversizedTextureCount}");
                ImGuiAPI.Text($"MeshColliders: {audit.MeshColliderCount:N0} ({audit.TotalMeshColliderTriangles:N0} tris)   |   Primitives: {audit.PrimitiveColliderCount:N0}");
                ImGuiAPI.Text($"RT Lights: {audit.RealtimeLightCount} (Shadows: {audit.ShadowCastingLightCount})   |   LOD Coverage: {audit.LodCoveragePercent:F1}%");

                if (eval.Findings.Count > 0)
                {
                    ImGuiAPI.Spacing();
                    ImGuiAPI.Separator();
                    ImGuiAPI.Spacing();
                    int preview = Math.Min(4, eval.Findings.Count);
                    for (int i = 0; i < preview; i++)
                    {
                        var f = eval.Findings[i];
                        var kind = f.Severity switch
                        {
                            DiagnosticSeverity.Critical => BadgeKind.Problem,
                            DiagnosticSeverity.Warning => BadgeKind.Warning,
                            _ => BadgeKind.Info
                        };
                        ImGuiAPI.Badge(f.Category, kind);
                        ImGuiAPI.SameLine(0f, 8f);
                        ImGuiAPI.Text(f.Title);
                    }
                }
            }
            ImGuiAPI.EndGroupBox();
            ImGuiAPI.Spacing();
        }

        // Sub-page navigation
        if (ImGuiAPI.NavButton("Live Telemetry & Stutter Log ->"))
            mod.CurrentSubPage = "Telemetry";
        if (ImGuiAPI.NavButton("Meshes, Shaders & Draw Calls ->"))
            mod.CurrentSubPage = "Meshes";
        if (ImGuiAPI.NavButton("Textures & VRAM Audit ->"))
            mod.CurrentSubPage = "Textures";
        if (ImGuiAPI.NavButton("Colliders & Physics Audit ->"))
            mod.CurrentSubPage = "Colliders";
        if (ImGuiAPI.NavButton("Lights, Terrain & Environment ->"))
            mod.CurrentSubPage = "Lighting";
        if (ImGuiAPI.NavButton("Drive Recorder & Report Export ->"))
            mod.CurrentSubPage = "Recorder";
        if (ImGuiAPI.NavButton("HUD & Analyser Settings ->"))
            mod.CurrentSubPage = "Settings";

        if (lastExport != null)
        {
            ImGuiAPI.Spacing();
            ImGuiAPI.TextWrapped($"Last export: {lastExport.HtmlPath}");
        }
    }

    public void DrawTelemetryPage(MapPerformanceAnalyserMod mod, FrameTimeSnapshot telemetry)
    {
        bool open = ImGuiAPI.BeginGroupBox("##mpa_tel_stats", "Rolling Frame-Time Telemetry");
        if (open)
        {
            ImGuiAPI.Text($"Samples: {telemetry.SampleCount}   |   Instant: {telemetry.InstantFps:F1} FPS   |   Average: {telemetry.AverageFps:F1} FPS");
            ImGuiAPI.Text($"1% Low: {telemetry.OnePercentLowFps:F1} FPS   |   0.1% Low: {telemetry.PointOnePercentLowFps:F1} FPS");
            ImGuiAPI.Text($"Avg Frame: {telemetry.AverageFrameTimeMs:F2} ms   |   Min: {telemetry.MinFrameTimeMs:F2} ms   |   Max: {telemetry.MaxFrameTimeMs:F2} ms");
            ImGuiAPI.Text($"Jitter (StdDev): {telemetry.JitterMs:F2} ms   |   Total Spikes: {telemetry.TotalSpikeCount}");
            ImGuiAPI.Spacing();
            ImGuiAPI.ColoredText($"<#c8ff00>Sparkline:</color> [{mod.Tracker.BuildAsciiSparkline(48)}]");
            ImGuiAPI.Spacing();
            if (ImGuiAPI.SecondaryButton("Reset Telemetry & Spike Log"))
                mod.Tracker.Reset();
        }
        ImGuiAPI.EndGroupBox();

        ImGuiAPI.Spacing();
        var spikes = mod.Tracker.GetRecentSpikes();
        bool logOpen = ImGuiAPI.BeginGroupBox("##mpa_spikes", $"Recent Stutter Spikes ({spikes.Count})");
        if (logOpen)
        {
            if (spikes.Count == 0)
            {
                ImGuiAPI.Text("No stutter spikes recorded.");
            }
            else
            {
                bool listOpen = ImGuiAPI.BeginListBox("##mpa_spike_list", 0f, 180f);
                if (listOpen)
                {
                    for (int i = spikes.Count - 1; i >= 0; i--)
                    {
                        var sp = spikes[i];
                        string line = $"[{sp.TimestampUtc:HH:mm:ss}] {sp.FrameTimeMs:F1} ms (avg {sp.BaselineMs:F1} ms) @ ({sp.WorldX:F0}, {sp.WorldY:F0}, {sp.WorldZ:F0})";
                        ImGuiAPI.ListItem(line + "##sp_" + i, false);
                    }
                }
                ImGuiAPI.EndListBox();
            }
        }
        ImGuiAPI.EndGroupBox();
    }

    public void DrawMeshesPage(MapPerformanceAnalyserMod mod, SceneAuditSnapshot? audit)
    {
        if (audit == null)
        {
            DrawAuditPrompt(mod);
            return;
        }

        ImGuiAPI.Text($"Total Triangles: {audit.TotalTriangles:N0}   |   Vertices: {audit.TotalVertices:N0}   |   Unique Meshes: {audit.UniqueMeshCount:N0}");
        ImGuiAPI.Text($"Active Renderers: {audit.TotalActiveRenderers:N0}   |   Static: {audit.StaticBatchableRenderers:N0}   |   Skinned: {audit.SkinnedMeshRenderers:N0}   |   LODs: {audit.LodCoveragePercent:F1}%");
        ImGuiAPI.Spacing();

        ImGuiAPI.AlignTextToFramePadding();
        ImGuiAPI.Text("Filter:");
        ImGuiAPI.SameLine(60f, -1f);
        ImGuiAPI.Dropdown("##mpa_mesh_filter", "All Top Meshes\nShadow Casters Only\nMissing LODGroup Only", ref _meshFilterIndex);

        ImGuiAPI.Spacing();
        bool listOpen = ImGuiAPI.BeginListBox("##mpa_meshes_list", 0f, 200f);
        if (listOpen)
        {
            int idx = 0;
            foreach (var m in audit.TopMeshes)
            {
                if (_meshFilterIndex == 1 && !m.CastsShadows) continue;
                if (_meshFilterIndex == 2 && m.HasLodGroup) continue;

                string flags = $"{(m.CastsShadows ? "SHD " : "")}{(m.HasLodGroup ? "LOD" : "NO-LOD")}";
                ImGuiAPI.ListItem($"{m.Triangles:N0} tris | {m.ObjectName} ({m.MeshName}) [{flags}]##m_{idx++}", false);
            }
        }
        ImGuiAPI.EndListBox();

        ImGuiAPI.Spacing();
        bool shaderOpen = ImGuiAPI.BeginGroupBox("##mpa_shaders", $"Top Shaders ({audit.UniqueShaderCount} unique, {audit.UniqueMaterialCount} materials)");
        if (shaderOpen)
        {
            foreach (var s in audit.ShaderBreakdown.Take(8))
            {
                ImGuiAPI.Text($"{s.RendererCount,4} rends | {s.MaterialInstanceCount,3} mats | {s.ShaderName}");
            }
        }
        ImGuiAPI.EndGroupBox();
    }

    public void DrawTexturesPage(MapPerformanceAnalyserMod mod, SceneAuditSnapshot? audit)
    {
        if (audit == null)
        {
            DrawAuditPrompt(mod);
            return;
        }

        ImGuiAPI.Text($"Total Textures (>=64px): {audit.TotalTextures:N0}   |   Est. VRAM: {audit.TotalEstimatedTextureVramMb:F1} MB");
        ImGuiAPI.Text($"Non-POT: {audit.NonPowerOfTwoTextureCount}   |   Oversized (>2K): {audit.OversizedTextureCount}   |   Uncompressed: {audit.UncompressedTextureCount}   |   Readable: {audit.ReadableTextureCount}");
        ImGuiAPI.Spacing();

        bool listOpen = ImGuiAPI.BeginListBox("##mpa_tex_list", 0f, 240f);
        if (listOpen)
        {
            int idx = 0;
            foreach (var t in audit.TopTextures)
            {
                double mb = t.EstimatedVramBytes / (1024.0 * 1024.0);
                string warn = (!t.IsPowerOfTwo ? " [NPOT]" : "")
                            + (!t.IsCompressed ? " [UNCOMP]" : "")
                            + (TextureVramEstimator.IsOversized(t.Width, t.Height) ? " [>2K]" : "");
                ImGuiAPI.ListItem($"{mb:F2} MB | {t.Width}x{t.Height} {t.FormatName} | {t.Name}{warn}##t_{idx++}", false);
            }
        }
        ImGuiAPI.EndListBox();
    }

    public void DrawCollidersPage(MapPerformanceAnalyserMod mod, SceneAuditSnapshot? audit)
    {
        if (audit == null)
        {
            DrawAuditPrompt(mod);
            return;
        }

        ImGuiAPI.Text($"Total Colliders: {audit.TotalColliders:N0}   |   MeshColliders: {audit.MeshColliderCount:N0} (Concave: {audit.ConcaveMeshColliderCount:N0})");
        ImGuiAPI.Text($"MeshCollider Tris: {audit.TotalMeshColliderTriangles:N0}   |   Primitives: {audit.PrimitiveColliderCount:N0}   |   Rigidbodies: {audit.ActiveRigidbodyCount:N0}");
        ImGuiAPI.Spacing();

        bool listOpen = ImGuiAPI.BeginListBox("##mpa_col_list", 0f, 240f);
        if (listOpen)
        {
            int idx = 0;
            foreach (var c in audit.TopMeshColliders)
            {
                string mode = c.IsConvex ? "Convex" : "Concave";
                ImGuiAPI.ListItem($"{c.TriangleCount:N0} tris | {mode} | {c.ObjectName} @ ({c.WorldX:F0},{c.WorldY:F0},{c.WorldZ:F0})##c_{idx++}", false);
            }
        }
        ImGuiAPI.EndListBox();
    }

    public void DrawLightingPage(MapPerformanceAnalyserMod mod, SceneAuditSnapshot? audit)
    {
        if (audit == null)
        {
            DrawAuditPrompt(mod);
            return;
        }

        ImGuiAPI.Text($"Active Lights: {audit.TotalActiveLights}   |   Realtime: {audit.RealtimeLightCount}   |   Shadow Casting: {audit.ShadowCastingLightCount}");
        ImGuiAPI.Text($"Active Terrains: {audit.ActiveTerrainCount}   |   ParticleSystems: {audit.ActiveParticleSystemCount}   |   Canvases: {audit.ActiveCanvasCount}");
        ImGuiAPI.Spacing();

        bool listOpen = ImGuiAPI.BeginListBox("##mpa_light_list", 0f, 220f);
        if (listOpen)
        {
            int idx = 0;
            foreach (var l in audit.ActiveLights)
            {
                string shd = l.CastsShadows ? "SHADOWS" : "NoShd";
                string rt = l.IsRealtime ? "RT" : "Baked";
                ImGuiAPI.ListItem($"{l.LightType} [{rt}/{shd}] Range:{l.Range:F0} Int:{l.Intensity:F1} | {l.ObjectName}##l_{idx++}", false);
            }
        }
        ImGuiAPI.EndListBox();
    }

    public void DrawRecorderPage(
        MapPerformanceAnalyserMod mod,
        DriveSessionSummary? session,
        ExportBundleResult? lastExport)
    {
        ImGuiAPI.TextWrapped("Record FPS and world coordinates while driving a lap to pinpoint exact corners causing frame drops, then export an interactive HTML + JSON + CSV report.");
        ImGuiAPI.Spacing();

        if (mod.IsRecordingDrive)
        {
            ImGuiAPI.Badge($"RECORDING ({mod.RecordedSampleCount} samples)", BadgeKind.Problem);
            ImGuiAPI.Spacing();
            if (ImGuiAPI.DangerButton("Stop Drive Recording"))
                mod.ToggleDriveRecording();
        }
        else
        {
            if (ImGuiAPI.PrimaryButton("Start Drive Recording"))
                mod.ToggleDriveRecording();
        }

        ImGuiAPI.Spacing();
        if (ImGuiAPI.SecondaryButton("Export HTML + JSON + CSV Bundle"))
            mod.ExportReportBundle();

        if (session is { SampleCount: > 0 })
        {
            ImGuiAPI.Spacing();
            bool sumOpen = ImGuiAPI.BeginGroupBox("##mpa_rec_sum", $"Session Summary ({session.SceneName})");
            if (sumOpen)
            {
                ImGuiAPI.Text($"Duration: {session.DurationSeconds:F1}s   |   Samples: {session.SampleCount}");
                ImGuiAPI.Text($"Avg FPS: {session.AverageFps:F1}   |   Min FPS: {session.MinFps:F1}   |   1% Low: {session.OnePercentLowFps:F1}   |   Peak: {session.PeakFrameTimeMs:F1} ms");
            }
            ImGuiAPI.EndGroupBox();

            if (session.WorstHotspots.Count > 0)
            {
                ImGuiAPI.Spacing();
                ImGuiAPI.Text("Worst Spatial Hotspots (X, Y, Z):");
                bool listOpen = ImGuiAPI.BeginListBox("##mpa_hotspots", 0f, 160f);
                if (listOpen)
                {
                    for (int i = 0; i < session.WorstHotspots.Count; i++)
                    {
                        var h = session.WorstHotspots[i];
                        ImGuiAPI.ListItem(
                            $"#{i + 1} Min {h.MinFps:F1} FPS (Avg {h.AvgFps:F1}) | Peak {h.PeakFrameTimeMs:F1}ms @ ({h.CenterX:F0}, {h.CenterY:F0}, {h.CenterZ:F0})##h_{i}",
                            false);
                    }
                }
                ImGuiAPI.EndListBox();
            }
        }

        if (lastExport != null)
        {
            ImGuiAPI.Spacing();
            ImGuiAPI.TextWrapped($"Exported to: {lastExport.OutputDirectory}");
        }
    }

    public void DrawSettingsPage(MapPerformanceAnalyserMod mod)
    {
        bool showHud = mod.ShowFloatingHud;
        ImGuiAPI.AlignTextToFramePadding();
        ImGuiAPI.Text("Compact Floating HUD:");
        ImGuiAPI.SameLine(180f, -1f);
        if (ImGuiAPI.ToggleSwitch("##mpa_hud_toggle", ref showHud))
            mod.SetShowFloatingHud(showHud);

        bool autoAudit = mod.AutoAuditOnSceneChange;
        ImGuiAPI.AlignTextToFramePadding();
        ImGuiAPI.Text("Auto-Audit on Map Load:");
        ImGuiAPI.SameLine(180f, -1f);
        if (ImGuiAPI.ToggleSwitch("##mpa_auto_audit", ref autoAudit))
            mod.SetAutoAuditOnSceneChange(autoAudit);

        ImGuiAPI.Spacing();
        float spikeMs = mod.StutterThresholdMs;
        if (ImGuiAPI.SliderFloat("Stutter Spike Threshold (ms)", ref spikeMs, 16f, 100f))
            mod.SetStutterThresholdMs(spikeMs);

        float interval = mod.RecorderSampleIntervalSeconds;
        if (ImGuiAPI.SliderFloat("Drive Sample Interval (s)", ref interval, 0.2f, 2.0f))
            mod.SetRecorderSampleInterval(interval);

        ImGuiAPI.Spacing();
        ImGuiAPI.Separator();
        ImGuiAPI.Spacing();
        ImGuiAPI.TextWrapped("Keybinds can be customized in C2ML's Keybinds tab (defaults: F7 Toggle HUD, F8 Run Deep Audit, F9 Start/Stop Drive Recorder).");
    }

    private static void DrawAuditPrompt(MapPerformanceAnalyserMod mod)
    {
        ImGuiAPI.TextWrapped("No scene audit has been captured yet for this map.");
        ImGuiAPI.Spacing();
        if (ImGuiAPI.PrimaryButton("Run Deep Map Audit Now"))
            mod.TriggerDeepAudit();
    }
}
