using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MapPerformanceAnalyser.Core.Models;
using MapPerformanceAnalyser.Core.Profiling;

namespace MapPerformanceAnalyser.Core.Export;

/// <summary>
/// Full report payload bundled for JSON serialization and HTML dashboard rendering.
/// </summary>
public sealed record MapPerformanceReport(
    string ToolVersion,
    DateTime GeneratedAtUtc,
    SceneAuditSnapshot? SceneAudit,
    PerformanceEvaluation? Evaluation,
    FrameTimeSnapshot? LiveTelemetry,
    DriveSessionSummary? DriveSession,
    IReadOnlyList<StutterSpikeEvent> RecentSpikes);

/// <summary>
/// Result of writing a report bundle (JSON, CSV, HTML) to disk.
/// </summary>
public sealed record ExportBundleResult(
    string OutputDirectory,
    string JsonPath,
    string HtmlPath,
    string? CsvPath);

/// <summary>
/// Serializes map performance audits and drive profiling sessions to JSON, CSV,
/// and a self-contained dark-mode HTML dashboard with inline SVG charts.
/// </summary>
public static class ReportExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string ToJson(MapPerformanceReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return JsonSerializer.Serialize(report, JsonOptions);
    }

    public static string ToHotspotsCsv(DriveSessionSummary session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var sb = new StringBuilder(session.Samples.Count * 64 + 128);
        sb.AppendLine("elapsed_s,world_x,world_y,world_z,fps,frame_time_ms,managed_heap_mb,active_renderers");
        foreach (var s in session.Samples)
        {
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "{0:F3},{1:F2},{2:F2},{3:F2},{4:F2},{5:F2},{6:F2},{7}\n",
                s.ElapsedSeconds,
                s.WorldX,
                s.WorldY,
                s.WorldZ,
                s.Fps,
                s.FrameTimeMs,
                s.ManagedHeapMb,
                s.ActiveRenderers);
        }
        return sb.ToString();
    }

    public static string ToHtmlDashboard(MapPerformanceReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        string sceneName = report.SceneAudit?.SceneName
            ?? report.DriveSession?.SceneName
            ?? "Unknown Map";
        string safeScene = WebUtility.HtmlEncode(sceneName);
        string gradeText = report.Evaluation?.Grade.ToString() ?? "--";
        string gradeColor = report.Evaluation?.Grade switch
        {
            PerformanceGrade.S => "#c8ff00",
            PerformanceGrade.A => "#4ade80",
            PerformanceGrade.B => "#38bdf8",
            PerformanceGrade.C => "#facc15",
            PerformanceGrade.D => "#fb923c",
            PerformanceGrade.F => "#ff007f",
            _ => "#94a3b8"
        };

        var sb = new StringBuilder(16384);
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"en\"><head><meta charset=\"utf-8\"/>");
        sb.AppendLine($"<title>CarX DRO2 Map Performance Report - {safeScene}</title>");
        sb.AppendLine("<style>");
        sb.AppendLine("body{margin:0;padding:24px;background:#0e1014;color:#e5e7eb;font-family:Inter,Segoe UI,system-ui,sans-serif;line-height:1.5}");
        sb.AppendLine(".wrap{max-width:1280px;margin:0 auto}");
        sb.AppendLine(".header{display:flex;justify-content:space-between;align-items:center;border-bottom:1px solid #262a34;padding-bottom:16px;margin-bottom:24px}");
        sb.AppendLine(".brand{font-size:12px;letter-spacing:2px;color:#ff007f;font-weight:700;text-transform:uppercase}");
        sb.AppendLine("h1{margin:4px 0 0;font-size:26px;color:#fff}");
        sb.AppendLine(".grade{display:flex;align-items:center;gap:14px;background:#161922;border:1px solid #2b3040;border-radius:12px;padding:12px 20px}");
        sb.AppendLine($".grade-letter{{font-size:38px;font-weight:900;color:{gradeColor};line-height:1}}");
        sb.AppendLine(".grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(190px,1fr));gap:14px;margin-bottom:24px}");
        sb.AppendLine(".card{background:#161922;border:1px solid #262b38;border-radius:10px;padding:14px 16px}");
        sb.AppendLine(".label{font-size:11px;text-transform:uppercase;letter-spacing:1px;color:#94a3b8}");
        sb.AppendLine(".value{font-size:22px;font-weight:700;color:#fff;margin-top:4px}");
        sb.AppendLine(".sub{font-size:12px;color:#94a3b8;margin-top:2px}");
        sb.AppendLine("h2{font-size:16px;text-transform:uppercase;letter-spacing:1px;color:#c8ff00;margin:28px 0 12px}");
        sb.AppendLine("table{width:100%;border-collapse:collapse;background:#161922;border-radius:10px;overflow:hidden;border:1px solid #262b38;font-size:13px}");
        sb.AppendLine("th,td{padding:9px 12px;text-align:left;border-bottom:1px solid #232836}");
        sb.AppendLine("th{background:#1c202c;color:#94a3b8;font-size:11px;text-transform:uppercase;letter-spacing:.8px}");
        sb.AppendLine(".badge{display:inline-block;padding:2px 8px;border-radius:999px;font-size:11px;font-weight:700}");
        sb.AppendLine(".crit{background:#4c0519;color:#ff4d94}.warn{background:#422006;color:#facc15}.info{background:#0c4a6e;color:#38bdf8}");
        sb.AppendLine(".charts{display:grid;grid-template-columns:repeat(auto-fit,minmax(420px,1fr));gap:16px;margin-bottom:24px}");
        sb.AppendLine(".svg-box{background:#161922;border:1px solid #262b38;border-radius:10px;padding:14px}");
        sb.AppendLine(".footer{margin-top:32px;color:#64748b;font-size:12px;text-align:center}");
        sb.AppendLine("</style></head><body><div class=\"wrap\">");

        // Header
        sb.AppendLine("<div class=\"header\"><div>");
        sb.AppendLine($"<div class=\"brand\">// C2ML Map Performance Analyser v{WebUtility.HtmlEncode(report.ToolVersion)}</div>");
        sb.AppendLine($"<h1>{safeScene}</h1>");
        sb.AppendLine($"<div class=\"sub\">Generated {report.GeneratedAtUtc:yyyy-MM-dd HH:mm:ss} UTC</div>");
        sb.AppendLine("</div>");
        sb.AppendLine("<div class=\"grade\">");
        sb.AppendLine($"<div class=\"grade-letter\">{gradeText}</div>");
        sb.AppendLine("<div>");
        sb.AppendLine($"<div class=\"value\">{(report.Evaluation?.Score ?? 0)} / 100</div>");
        sb.AppendLine($"<div class=\"sub\">{WebUtility.HtmlEncode(report.Evaluation?.Summary ?? "No scene audit captured")}</div>");
        sb.AppendLine("</div></div></div>");

        // KPI Cards
        sb.AppendLine("<div class=\"grid\">");
        if (report.LiveTelemetry is { SampleCount: > 0 } lt)
        {
            AppendKpiCard(sb, "Avg FPS", $"{lt.AverageFps:F1}", $"1% Low: {lt.OnePercentLowFps:F1} | 0.1% Low: {lt.PointOnePercentLowFps:F1}");
            AppendKpiCard(sb, "Avg Frame Time", $"{lt.AverageFrameTimeMs:F2} ms", $"Jitter: {lt.JitterMs:F2} ms | Spikes: {lt.TotalSpikeCount}");
        }
        if (report.SceneAudit is { } a)
        {
            AppendKpiCard(sb, "Active Triangles", $"{a.TotalTriangles:N0}", $"{a.TotalActiveRenderers:N0} renderers ({a.ShadowCastingRenderers:N0} shadow casters)");
            AppendKpiCard(sb, "Texture VRAM", $"{a.TotalEstimatedTextureVramMb:F1} MB", $"{a.TotalTextures:N0} textures | NPOT: {a.NonPowerOfTwoTextureCount} | >2K: {a.OversizedTextureCount}");
            AppendKpiCard(sb, "MeshColliders", $"{a.TotalMeshColliderTriangles:N0} tris", $"{a.MeshColliderCount:N0} mesh / {a.PrimitiveColliderCount:N0} primitive");
            AppendKpiCard(sb, "Lighting & LODs", $"{a.RealtimeLightCount} RT Lights", $"Shadow lights: {a.ShadowCastingLightCount} | LOD cov: {a.LodCoveragePercent:F1}%");
        }
        sb.AppendLine("</div>");

        // Findings
        if (report.Evaluation is { Findings.Count: > 0 })
        {
            sb.AppendLine("<h2>Optimization Findings</h2><table><thead><tr><th>Severity</th><th>Category</th><th>Issue</th><th>Recommended Fix</th></tr></thead><tbody>");
            foreach (var f in report.Evaluation.Findings)
            {
                string cls = f.Severity switch
                {
                    DiagnosticSeverity.Critical => "crit",
                    DiagnosticSeverity.Warning => "warn",
                    _ => "info"
                };
                sb.AppendLine($"<tr><td><span class=\"badge {cls}\">{f.Severity}</span></td><td>{WebUtility.HtmlEncode(f.Category)}</td><td><strong>{WebUtility.HtmlEncode(f.Title)}</strong><br/><span class=\"sub\">{WebUtility.HtmlEncode(f.Detail)}</span></td><td>{WebUtility.HtmlEncode(f.Recommendation)}</td></tr>");
            }
            sb.AppendLine("</tbody></table>");
        }

        // Drive Session SVG Charts (FPS Timeline + 2D Spatial Heatmap)
        if (report.DriveSession is { SampleCount: >= 2 } ds)
        {
            sb.AppendLine("<h2>Drive Session Spatial Telemetry</h2>");
            sb.AppendLine("<div class=\"charts\">");
            sb.AppendLine("<div class=\"svg-box\"><div class=\"label\">FPS Over Drive Session</div>");
            sb.AppendLine(BuildFpsTimelineSvg(ds.Samples));
            sb.AppendLine("</div>");
            sb.AppendLine("<div class=\"svg-box\"><div class=\"label\">2D Top-Down Track FPS Heatmap (X / Z)</div>");
            sb.AppendLine(BuildSpatialHeatmapSvg(ds.Samples));
            sb.AppendLine("</div></div>");

            if (ds.WorstHotspots.Count > 0)
            {
                sb.AppendLine("<h2>Worst Spatial Hotspots</h2><table><thead><tr><th>#</th><th>World Position (X, Y, Z)</th><th>Min FPS</th><th>Avg FPS</th><th>Peak Frame (ms)</th><th>Samples</th></tr></thead><tbody>");
                for (int i = 0; i < ds.WorstHotspots.Count; i++)
                {
                    var h = ds.WorstHotspots[i];
                    sb.AppendLine($"<tr><td>{i + 1}</td><td>({h.CenterX:F1}, {h.CenterY:F1}, {h.CenterZ:F1})</td><td>{h.MinFps:F1}</td><td>{h.AvgFps:F1}</td><td>{h.PeakFrameTimeMs:F1} ms</td><td>{h.SampleCount}</td></tr>");
                }
                sb.AppendLine("</tbody></table>");
            }
        }

        // Top Meshes / Textures / Colliders tables
        if (report.SceneAudit is { TopMeshes.Count: > 0 } am)
        {
            sb.AppendLine("<h2>Top Heavy Meshes</h2><table><thead><tr><th>Object</th><th>Mesh</th><th>Triangles</th><th>Mats</th><th>Shadows</th><th>LOD</th></tr></thead><tbody>");
            foreach (var m in am.TopMeshes.Take(20))
            {
                sb.AppendLine($"<tr><td>{WebUtility.HtmlEncode(m.ObjectName)}</td><td>{WebUtility.HtmlEncode(m.MeshName)}</td><td>{m.Triangles:N0}</td><td>{m.MaterialCount}</td><td>{(m.CastsShadows ? "Yes" : "No")}</td><td>{(m.HasLodGroup ? "Yes" : "No")}</td></tr>");
            }
            sb.AppendLine("</tbody></table>");
        }

        if (report.SceneAudit is { TopTextures.Count: > 0 } at)
        {
            sb.AppendLine("<h2>Top Largest Textures</h2><table><thead><tr><th>Texture</th><th>Resolution</th><th>Format</th><th>Est. VRAM</th><th>Flags</th></tr></thead><tbody>");
            foreach (var t in at.TopTextures.Take(20))
            {
                var flags = new List<string>();
                if (!t.IsPowerOfTwo) flags.Add("NPOT");
                if (!t.IsCompressed) flags.Add("Uncompressed");
                if (TextureVramEstimator.IsOversized(t.Width, t.Height)) flags.Add(">2K");
                if (t.IsReadable) flags.Add("Readable");
                string flagStr = flags.Count == 0 ? "OK" : string.Join(", ", flags);
                sb.AppendLine($"<tr><td>{WebUtility.HtmlEncode(t.Name)}</td><td>{t.Width}x{t.Height}</td><td>{WebUtility.HtmlEncode(t.FormatName)}</td><td>{t.EstimatedVramBytes / (1024.0 * 1024.0):F2} MB</td><td>{flagStr}</td></tr>");
            }
            sb.AppendLine("</tbody></table>");
        }

        if (report.SceneAudit is { TopMeshColliders.Count: > 0 } ac)
        {
            sb.AppendLine("<h2>Top Heavy MeshColliders</h2><table><thead><tr><th>Object</th><th>Triangles</th><th>Mode</th><th>World Position</th></tr></thead><tbody>");
            foreach (var c in ac.TopMeshColliders.Take(20))
            {
                sb.AppendLine($"<tr><td>{WebUtility.HtmlEncode(c.ObjectName)}</td><td>{c.TriangleCount:N0}</td><td>{(c.IsConvex ? "Convex" : "Concave")}</td><td>({c.WorldX:F1}, {c.WorldY:F1}, {c.WorldZ:F1})</td></tr>");
            }
            sb.AppendLine("</tbody></table>");
        }

        sb.AppendLine("<div class=\"footer\">Generated by C2ML Map Performance Analyser for CarX Drift Racing Online 2</div>");
        sb.AppendLine("</div></body></html>");
        return sb.ToString();
    }

    /// <summary>
    /// Writes JSON, HTML, and (if a drive session exists) CSV reports to the target directory.
    /// </summary>
    public static ExportBundleResult WriteBundle(string outputDirectory, MapPerformanceReport report)
    {
        if (string.IsNullOrWhiteSpace(outputDirectory))
            throw new ArgumentException("Output directory cannot be null or whitespace.", nameof(outputDirectory));
        ArgumentNullException.ThrowIfNull(report);

        Directory.CreateDirectory(outputDirectory);

        string rawScene = report.SceneAudit?.SceneName ?? report.DriveSession?.SceneName ?? "map";
        string safePrefix = SanitizeFileName(rawScene);
        string stamp = report.GeneratedAtUtc.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        string baseName = $"{safePrefix}_{stamp}";

        string jsonPath = Path.Combine(outputDirectory, $"{baseName}.json");
        string htmlPath = Path.Combine(outputDirectory, $"{baseName}.html");
        string? csvPath = null;

        File.WriteAllText(jsonPath, ToJson(report), Encoding.UTF8);
        File.WriteAllText(htmlPath, ToHtmlDashboard(report), Encoding.UTF8);

        if (report.DriveSession is { SampleCount: > 0 } session)
        {
            csvPath = Path.Combine(outputDirectory, $"{baseName}_hotspots.csv");
            File.WriteAllText(csvPath, ToHotspotsCsv(session), Encoding.UTF8);
        }

        return new ExportBundleResult(outputDirectory, jsonPath, htmlPath, csvPath);
    }

    private static void AppendKpiCard(StringBuilder sb, string label, string value, string sub)
    {
        sb.AppendLine($"<div class=\"card\"><div class=\"label\">{WebUtility.HtmlEncode(label)}</div><div class=\"value\">{WebUtility.HtmlEncode(value)}</div><div class=\"sub\">{WebUtility.HtmlEncode(sub)}</div></div>");
    }

    private static string BuildFpsTimelineSvg(IReadOnlyList<HotspotSample> samples)
    {
        const double w = 520.0;
        const double h = 180.0;
        const double pad = 16.0;
        float maxFps = Math.Max(90f, samples.Max(s => s.Fps));
        var pts = new StringBuilder(samples.Count * 16);

        for (int i = 0; i < samples.Count; i++)
        {
            double x = pad + (w - 2 * pad) * i / Math.Max(1, samples.Count - 1);
            double y = h - pad - (h - 2 * pad) * Math.Clamp(samples[i].Fps / maxFps, 0f, 1f);
            pts.AppendFormat(CultureInfo.InvariantCulture, "{0:F1},{1:F1} ", x, y);
        }

        double y60 = h - pad - (h - 2 * pad) * Math.Clamp(60f / maxFps, 0f, 1f);
        return string.Format(
            CultureInfo.InvariantCulture,
            "<svg viewBox=\"0 0 {0} {1}\" width=\"100%\" height=\"180\">" +
            "<line x1=\"{2}\" y1=\"{3:F1}\" x2=\"{4}\" y2=\"{3:F1}\" stroke=\"#334155\" stroke-dasharray=\"4,4\" stroke-width=\"1\"/>" +
            "<text x=\"{2}\" y=\"{5:F1}\" fill=\"#64748b\" font-size=\"10\">60 FPS</text>" +
            "<polyline fill=\"none\" stroke=\"#c8ff00\" stroke-width=\"2\" points=\"{6}\"/></svg>",
            w, h, pad, y60, w - pad, y60 - 4, pts.ToString().TrimEnd());
    }

    private static string BuildSpatialHeatmapSvg(IReadOnlyList<HotspotSample> samples)
    {
        const double w = 520.0;
        const double h = 180.0;
        const double pad = 16.0;

        float minX = samples.Min(s => s.WorldX);
        float maxX = samples.Max(s => s.WorldX);
        float minZ = samples.Min(s => s.WorldZ);
        float maxZ = samples.Max(s => s.WorldZ);
        float spanX = Math.Max(1f, maxX - minX);
        float spanZ = Math.Max(1f, maxZ - minZ);

        var sb = new StringBuilder(samples.Count * 64);
        sb.AppendFormat(CultureInfo.InvariantCulture, "<svg viewBox=\"0 0 {0} {1}\" width=\"100%\" height=\"180\">", w, h);
        foreach (var s in samples)
        {
            double cx = pad + (w - 2 * pad) * (s.WorldX - minX) / spanX;
            double cy = h - pad - (h - 2 * pad) * (s.WorldZ - minZ) / spanZ;
            string color = s.Fps >= 60f ? "#4ade80" : s.Fps >= 40f ? "#facc15" : "#ff007f";
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "<circle cx=\"{0:F1}\" cy=\"{1:F1}\" r=\"3.5\" fill=\"{2}\" opacity=\"0.85\"/>",
                cx, cy, color);
        }
        sb.Append("</svg>");
        return sb.ToString();
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Length);
        foreach (char c in name)
            sb.Append(invalid.Contains(c) || char.IsWhiteSpace(c) ? '_' : c);
        string cleaned = sb.ToString().Trim('_');
        return string.IsNullOrEmpty(cleaned) ? "map" : cleaned;
    }
}
