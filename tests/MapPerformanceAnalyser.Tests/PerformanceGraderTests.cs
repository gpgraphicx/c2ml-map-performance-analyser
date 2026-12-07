using MapPerformanceAnalyser.Core.Models;
using MapPerformanceAnalyser.Core.Profiling;

namespace MapPerformanceAnalyser.Tests;

public sealed class PerformanceGraderTests
{
    [Fact]
    public void CleanMapWithinBudgets_ReceivesGradeS()
    {
        var audit = new SceneAuditSnapshot
        {
            SceneName = "KurokawaDriftPark",
            TotalActiveRenderers = 320,
            ShadowCastingRenderers = 110,
            RenderersWithLodGroup = 180,
            TotalTriangles = 480_000,
            TotalEstimatedTextureVramBytes = 240L * 1024 * 1024,
            TotalMeshColliderTriangles = 45_000,
            RealtimeLightCount = 4,
            ShadowCastingLightCount = 1
        };

        var eval = PerformanceGrader.Evaluate(audit);

        Assert.Equal(PerformanceGrade.S, eval.Grade);
        Assert.Equal(100, eval.Score);
        Assert.Empty(eval.Findings);
    }

    [Fact]
    public void OverloadedMap_FlagsCriticalFindingsAndLowGrade()
    {
        var audit = new SceneAuditSnapshot
        {
            SceneName = "HeavyUnoptimizedMap",
            TotalActiveRenderers = 2_400,
            ShadowCastingRenderers = 1_100,
            RenderersWithLodGroup = 20,
            TotalTriangles = 4_200_000,
            TotalEstimatedTextureVramBytes = 1_600L * 1024 * 1024,
            NonPowerOfTwoTextureCount = 12,
            OversizedTextureCount = 6,
            UncompressedTextureCount = 15,
            MeshColliderCount = 180,
            TotalMeshColliderTriangles = 650_000,
            RealtimeLightCount = 40,
            ShadowCastingLightCount = 9
        };

        var telemetry = new FrameTimeSnapshot(120, 28f, 29f, 34.4f, 18f, 12f, 25f, 70f, 8f, 12, 512);
        var eval = PerformanceGrader.Evaluate(audit, telemetry);

        Assert.Equal(PerformanceGrade.F, eval.Grade);
        Assert.True(eval.Score < 40);
        Assert.Contains(eval.Findings, f => f.Severity == DiagnosticSeverity.Critical && f.Category == "Geometry");
        Assert.Contains(eval.Findings, f => f.Severity == DiagnosticSeverity.Critical && f.Category == "Physics");
        Assert.Contains(eval.Findings, f => f.Severity == DiagnosticSeverity.Critical && f.Category == "VRAM");
        Assert.Contains(eval.Findings, f => f.Category == "Textures" && f.Title.Contains("NPOT"));
    }
}
