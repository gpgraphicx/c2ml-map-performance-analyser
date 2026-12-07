namespace MapPerformanceAnalyser.Core.Models;

/// <summary>
/// A single mesh renderer or skinned mesh renderer discovered during a deep scene audit.
/// </summary>
public sealed record MeshOffender(
    string ObjectName,
    string MeshName,
    string HierarchyPath,
    int Triangles,
    int Vertices,
    int SubMeshCount,
    int MaterialCount,
    bool CastsShadows,
    bool ReceivesShadows,
    bool HasLodGroup,
    bool IsSkinned,
    bool IsStatic,
    float WorldX,
    float WorldY,
    float WorldZ);

/// <summary>
/// A loaded Texture2D asset discovered during a deep scene audit.
/// </summary>
public sealed record TextureOffender(
    string Name,
    int Width,
    int Height,
    string FormatName,
    int MipMapCount,
    long EstimatedVramBytes,
    bool IsPowerOfTwo,
    bool IsCompressed,
    bool IsReadable);

/// <summary>
/// Aggregated usage statistics for a shader or material group.
/// </summary>
public sealed record MaterialGroupStat(
    string ShaderName,
    int MaterialInstanceCount,
    int RendererCount,
    int TotalTriangles,
    bool SupportsInstancing);

/// <summary>
/// A heavy collider (typically MeshCollider) discovered during a deep scene audit.
/// </summary>
public sealed record ColliderOffender(
    string ObjectName,
    string ColliderType,
    int TriangleCount,
    bool IsConvex,
    bool IsTrigger,
    float WorldX,
    float WorldY,
    float WorldZ);

/// <summary>
/// An active scene light discovered during a deep scene audit.
/// </summary>
public sealed record LightStat(
    string ObjectName,
    string LightType,
    bool CastsShadows,
    float Range,
    float Intensity,
    bool IsRealtime);

/// <summary>
/// Complete immutable snapshot produced by an on-demand scene performance audit.
/// </summary>
public sealed record SceneAuditSnapshot
{
    public DateTime CapturedAtUtc { get; init; } = DateTime.UtcNow;
    public string SceneName { get; init; } = "Unknown";
    public int LoadedSceneCount { get; init; }
    public double ScanDurationMs { get; init; }

    // Geometry & Draw Call Proxies
    public int TotalActiveRenderers { get; init; }
    public int StaticBatchableRenderers { get; init; }
    public int SkinnedMeshRenderers { get; init; }
    public int ShadowCastingRenderers { get; init; }
    public int RenderersWithLodGroup { get; init; }
    public int TotalLodGroups { get; init; }
    public long TotalTriangles { get; init; }
    public long TotalVertices { get; init; }
    public int TotalSubMeshes { get; init; }
    public int UniqueMeshCount { get; init; }

    // Materials & Shaders
    public int UniqueMaterialCount { get; init; }
    public int UniqueShaderCount { get; init; }

    // Textures & VRAM
    public int TotalTextures { get; init; }
    public long TotalEstimatedTextureVramBytes { get; init; }
    public int NonPowerOfTwoTextureCount { get; init; }
    public int OversizedTextureCount { get; init; }
    public int UncompressedTextureCount { get; init; }
    public int ReadableTextureCount { get; init; }

    // Colliders & Physics
    public int TotalColliders { get; init; }
    public int MeshColliderCount { get; init; }
    public int ConcaveMeshColliderCount { get; init; }
    public long TotalMeshColliderTriangles { get; init; }
    public int PrimitiveColliderCount { get; init; }
    public int TerrainColliderCount { get; init; }
    public int ActiveRigidbodyCount { get; init; }

    // Lighting, Particles, Terrain & UI
    public int TotalActiveLights { get; init; }
    public int RealtimeLightCount { get; init; }
    public int ShadowCastingLightCount { get; init; }
    public int ActiveParticleSystemCount { get; init; }
    public int ActiveTerrainCount { get; init; }
    public int ActiveCanvasCount { get; init; }

    // Managed Heap Snapshot
    public double ManagedHeapMb { get; init; }

    // Ranked Top Offenders
    public IReadOnlyList<MeshOffender> TopMeshes { get; init; } = Array.Empty<MeshOffender>();
    public IReadOnlyList<TextureOffender> TopTextures { get; init; } = Array.Empty<TextureOffender>();
    public IReadOnlyList<MaterialGroupStat> ShaderBreakdown { get; init; } = Array.Empty<MaterialGroupStat>();
    public IReadOnlyList<ColliderOffender> TopMeshColliders { get; init; } = Array.Empty<ColliderOffender>();
    public IReadOnlyList<LightStat> ActiveLights { get; init; } = Array.Empty<LightStat>();

    public double LodCoveragePercent =>
        TotalActiveRenderers > 0
            ? (double)RenderersWithLodGroup / TotalActiveRenderers * 100.0
            : 100.0;

    public double TotalEstimatedTextureVramMb => TotalEstimatedTextureVramBytes / (1024.0 * 1024.0);
}
