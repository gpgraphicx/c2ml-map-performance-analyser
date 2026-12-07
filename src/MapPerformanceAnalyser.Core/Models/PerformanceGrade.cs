namespace MapPerformanceAnalyser.Core.Models;

public enum PerformanceGrade
{
    S,
    A,
    B,
    C,
    D,
    F
}

public enum DiagnosticSeverity
{
    Info,
    Warning,
    Critical
}

public sealed record DiagnosticFinding(
    DiagnosticSeverity Severity,
    string Category,
    string Title,
    string Detail,
    string Recommendation);

/// <summary>
/// Configurable CarX Drift Racing Online 2 map performance budgets.
/// Defaults are calibrated for smooth 60+ FPS multiplayer lobbies on mid-range GPUs.
/// </summary>
public sealed record BudgetThresholds
{
    public long TargetMaxTriangles { get; init; } = 1_200_000;
    public long CriticalMaxTriangles { get; init; } = 2_500_000;

    public int TargetMaxRenderers { get; init; } = 800;
    public int CriticalMaxRenderers { get; init; } = 1_800;

    public int TargetMaxShadowCasters { get; init; } = 350;
    public int CriticalMaxShadowCasters { get; init; } = 800;

    public double TargetMaxTextureVramMb { get; init; } = 512.0;
    public double CriticalMaxTextureVramMb { get; init; } = 1_024.0;

    public long TargetMaxMeshColliderTriangles { get; init; } = 150_000;
    public long CriticalMaxMeshColliderTriangles { get; init; } = 400_000;

    public int TargetMaxRealtimeLights { get; init; } = 12;
    public int CriticalMaxRealtimeLights { get; init; } = 32;

    public int TargetMaxShadowLights { get; init; } = 2;
    public int CriticalMaxShadowLights { get; init; } = 6;

    public double TargetMinLodCoveragePercent { get; init; } = 25.0;
    public float TargetMinFps { get; init; } = 60f;
    public float CriticalMinFps { get; init; } = 35f;

    public static BudgetThresholds CarXDefault { get; } = new();
}

/// <summary>
/// Result of grading a SceneAuditSnapshot against BudgetThresholds.
/// </summary>
public sealed record PerformanceEvaluation(
    int Score,
    PerformanceGrade Grade,
    string Summary,
    IReadOnlyList<DiagnosticFinding> Findings);
