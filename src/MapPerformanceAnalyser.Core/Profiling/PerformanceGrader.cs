using MapPerformanceAnalyser.Core.Models;

namespace MapPerformanceAnalyser.Core.Profiling;

/// <summary>
/// Evaluates a SceneAuditSnapshot (and optional live FrameTimeSnapshot) against
/// CarX DRO2 multiplayer performance budgets, producing a 0-100 score, S-F grade,
/// and actionable optimization recommendations.
/// </summary>
public static class PerformanceGrader
{
    public static PerformanceEvaluation Evaluate(
        SceneAuditSnapshot audit,
        FrameTimeSnapshot? liveTelemetry = null,
        BudgetThresholds? thresholds = null)
    {
        ArgumentNullException.ThrowIfNull(audit);
        var b = thresholds ?? BudgetThresholds.CarXDefault;
        var findings = new List<DiagnosticFinding>();
        int score = 100;

        // 1. Triangle budget
        if (audit.TotalTriangles > b.CriticalMaxTriangles)
        {
            score -= 22;
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Critical,
                "Geometry",
                $"Very high triangle count ({audit.TotalTriangles:N0} tris)",
                $"Exceeds critical budget of {b.CriticalMaxTriangles:N0} tris. Heavy GPU vertex shading and shadow pass cost.",
                "Add LODGroups to hero props/foliage, decimate high-poly meshes offline in Blender, and cull distant sectors."));
        }
        else if (audit.TotalTriangles > b.TargetMaxTriangles)
        {
            score -= 10;
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Warning,
                "Geometry",
                $"Elevated triangle count ({audit.TotalTriangles:N0} tris)",
                $"Above smooth multiplayer target of {b.TargetMaxTriangles:N0} tris.",
                "Review Top Meshes tab and add LOD1/LOD2 or impostor cards for distant props and trees."));
        }

        // 2. Renderer / Draw call proxy
        if (audit.TotalActiveRenderers > b.CriticalMaxRenderers)
        {
            score -= 20;
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Critical,
                "Draw Calls",
                $"Excessive active renderers ({audit.TotalActiveRenderers:N0})",
                $"Exceeds critical limit of {b.CriticalMaxRenderers:N0}. CPU render-thread bottleneck likely in multiplayer lobbies.",
                "Merge static props sharing identical materials, enable GPU instancing, and split the map into spatial sectors."));
        }
        else if (audit.TotalActiveRenderers > b.TargetMaxRenderers)
        {
            score -= 10;
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Warning,
                "Draw Calls",
                $"High active renderer count ({audit.TotalActiveRenderers:N0})",
                $"Above target of {b.TargetMaxRenderers:N0} active renderers.",
                "Combine repeated static trackside assets by material or enable Static Batching / GPU Instancing."));
        }

        // 3. Shadow casters
        if (audit.ShadowCastingRenderers > b.CriticalMaxShadowCasters)
        {
            score -= 14;
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Critical,
                "Shadows",
                $"Too many shadow-casting meshes ({audit.ShadowCastingRenderers:N0})",
                $"Exceeds critical limit of {b.CriticalMaxShadowCasters:N0}. Every shadow caster is re-rendered per shadow cascade.",
                "Disable Cast Shadows on small debris, distant foliage, road decals, curbs, and background buildings."));
        }
        else if (audit.ShadowCastingRenderers > b.TargetMaxShadowCasters)
        {
            score -= 6;
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Warning,
                "Shadows",
                $"High shadow-caster count ({audit.ShadowCastingRenderers:N0})",
                $"Above target of {b.TargetMaxShadowCasters:N0} shadow-casting renderers.",
                "Turn off shadow casting on low-impact props and distant scenery."));
        }

        // 4. Texture VRAM & format hygiene
        double vramMb = audit.TotalEstimatedTextureVramMb;
        if (vramMb > b.CriticalMaxTextureVramMb)
        {
            score -= 18;
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Critical,
                "VRAM",
                $"Heavy texture memory footprint ({vramMb:F0} MB)",
                $"Exceeds critical budget of {b.CriticalMaxTextureVramMb:F0} MB. Causes VRAM paging stutters on 6-8 GB GPUs.",
                "Cap track textures to 1024px (2048px max for hero atlases) and compress to BC7/DXT5 with mipmaps."));
        }
        else if (vramMb > b.TargetMaxTextureVramMb)
        {
            score -= 8;
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Warning,
                "VRAM",
                $"Elevated texture memory ({vramMb:F0} MB)",
                $"Above target budget of {b.TargetMaxTextureVramMb:F0} MB.",
                "Inspect the Textures tab for 4K or uncompressed RGBA32 textures that can be downscaled or compressed."));
        }

        if (audit.NonPowerOfTwoTextureCount > 0)
        {
            score -= Math.Min(8, audit.NonPowerOfTwoTextureCount);
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Warning,
                "Textures",
                $"{audit.NonPowerOfTwoTextureCount} non-power-of-two (NPOT) texture(s)",
                "Non-POT textures cannot use BC7/DXT block compression in CarX SDK BinaryTextureBaker and fall back to uncompressed RGBA32 (4x VRAM).",
                "Resize textures to power-of-two dimensions (512, 1024, 2048) before baking."));
        }

        if (audit.UncompressedTextureCount > 5)
        {
            score -= 6;
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Warning,
                "Textures",
                $"{audit.UncompressedTextureCount} uncompressed texture(s) detected",
                "Uncompressed RGBA32/RGB24 textures consume 4x-8x more VRAM and memory bandwidth than BC7/DXT1.",
                "Enable BC7 (HQ) or DXT1/DXT5 compression in Unity Texture Importer settings."));
        }

        if (audit.OversizedTextureCount > 0)
        {
            score -= Math.Min(8, audit.OversizedTextureCount * 2);
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Warning,
                "Textures",
                $"{audit.OversizedTextureCount} oversized texture(s) (> 2048px)",
                "4K+ textures rarely improve visual clarity at drift speeds while quadrupling VRAM usage.",
                "Cap Max Size to 1024px or 2048px in Unity import settings."));
        }

        // 5. Physics / MeshColliders
        if (audit.TotalMeshColliderTriangles > b.CriticalMaxMeshColliderTriangles)
        {
            score -= 16;
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Critical,
                "Physics",
                $"Heavy MeshCollider geometry ({audit.TotalMeshColliderTriangles:N0} tris across {audit.MeshColliderCount} colliders)",
                $"Exceeds critical limit of {b.CriticalMaxMeshColliderTriangles:N0} collider tris. Spikes PhysX broadphase/contact cost with multiple drift cars.",
                "Replace visual MeshColliders on buildings, props, and barriers with Box/Capsule colliders; keep MeshColliders only on driveable roads and hollow structures."));
        }
        else if (audit.TotalMeshColliderTriangles > b.TargetMaxMeshColliderTriangles)
        {
            score -= 8;
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Warning,
                "Physics",
                $"Elevated MeshCollider triangle count ({audit.TotalMeshColliderTriangles:N0} tris)",
                $"Above target of {b.TargetMaxMeshColliderTriangles:N0} collider triangles.",
                "Check the Colliders tab for high-poly decorative meshes accidentally assigned MeshColliders."));
        }

        // 6. Realtime Lights
        if (audit.ShadowCastingLightCount > b.CriticalMaxShadowLights)
        {
            score -= 14;
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Critical,
                "Lighting",
                $"{audit.ShadowCastingLightCount} active shadow-casting lights",
                $"Exceeds critical limit of {b.CriticalMaxShadowLights}. Multiple shadow-casting realtime lights multiply draw calls.",
                "Keep shadows enabled only on the main Directional sun/moon light; disable shadows on streetlamps and paddock spotlights."));
        }
        else if (audit.RealtimeLightCount > b.CriticalMaxRealtimeLights)
        {
            score -= 10;
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Critical,
                "Lighting",
                $"{audit.RealtimeLightCount} active realtime lights",
                $"Exceeds critical limit of {b.CriticalMaxRealtimeLights} realtime lights.",
                "Bake static environment lighting or use emissive materials + light cookies/halos for distant lamps."));
        }
        else if (audit.RealtimeLightCount > b.TargetMaxRealtimeLights)
        {
            score -= 4;
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Warning,
                "Lighting",
                $"{audit.RealtimeLightCount} active realtime lights",
                $"Above target of {b.TargetMaxRealtimeLights}.",
                "Consider baking static lamps or reducing light ranges so fewer pixels are shaded by multiple lights."));
        }

        // 7. LOD coverage
        if (audit.TotalActiveRenderers >= 100 && audit.LodCoveragePercent < b.TargetMinLodCoveragePercent)
        {
            score -= 6;
            findings.Add(new DiagnosticFinding(
                DiagnosticSeverity.Info,
                "LODs",
                $"Low LODGroup coverage ({audit.LodCoveragePercent:F1}%)",
                $"Only {audit.RenderersWithLodGroup} of {audit.TotalActiveRenderers} renderers belong to a LODGroup.",
                "Add Unity LODGroups with cull distances on trackside props, trees, and buildings."));
        }

        // 8. Live FPS penalty (when live telemetry is available)
        if (liveTelemetry is { SampleCount: >= 30 })
        {
            if (liveTelemetry.AverageFps < b.CriticalMinFps)
            {
                score -= 15;
                findings.Add(new DiagnosticFinding(
                    DiagnosticSeverity.Critical,
                    "Frame Rate",
                    $"Low live frame rate ({liveTelemetry.AverageFps:F1} FPS avg, {liveTelemetry.OnePercentLowFps:F1} FPS 1% low)",
                    $"Below critical threshold of {b.CriticalMinFps:F0} FPS.",
                    "Record a Drive Session to locate exact map hotspots and check Geometry / Shadows / VRAM tabs."));
            }
            else if (liveTelemetry.AverageFps < b.TargetMinFps)
            {
                score -= 6;
                findings.Add(new DiagnosticFinding(
                    DiagnosticSeverity.Warning,
                    "Frame Rate",
                    $"Below 60 FPS target ({liveTelemetry.AverageFps:F1} FPS avg, {liveTelemetry.OnePercentLowFps:F1} FPS 1% low)",
                    $"Below smooth target of {b.TargetMinFps:F0} FPS.",
                    "Optimize the highest-cost category listed above to lock 60+ FPS."));
            }
        }

        score = Math.Clamp(score, 0, 100);
        var grade = score switch
        {
            >= 92 => PerformanceGrade.S,
            >= 82 => PerformanceGrade.A,
            >= 70 => PerformanceGrade.B,
            >= 55 => PerformanceGrade.C,
            >= 40 => PerformanceGrade.D,
            _ => PerformanceGrade.F
        };

        // Sort findings: Critical -> Warning -> Info
        findings.Sort((x, y) => y.Severity.CompareTo(x.Severity));

        int criticalCount = findings.Count(f => f.Severity == DiagnosticSeverity.Critical);
        int warningCount = findings.Count(f => f.Severity == DiagnosticSeverity.Warning);

        string summary = findings.Count == 0
            ? "All map budgets are within CarX DRO2 multiplayer targets."
            : $"{criticalCount} critical, {warningCount} warning finding(s) across {audit.SceneName}.";

        return new PerformanceEvaluation(score, grade, summary, findings);
    }
}
