using System.Diagnostics;
using MapPerformanceAnalyser.Core.Models;
using MapPerformanceAnalyser.Core.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MapPerformanceAnalyser.Mod.Runtime;

/// <summary>
/// On-demand Unity scene scanner for CarX Drift Racing Online 2.
/// Designed to run only when triggered by the user (or on scene load) so normal driving
/// incurs zero scanning overhead. Uses non-readable-safe mesh index APIs.
/// </summary>
public static class UnitySceneAuditor
{
    private const int TopListLimit = 25;

    public static string GetActiveSceneName()
    {
        try
        {
            var scene = SceneManager.GetActiveScene();
            return string.IsNullOrWhiteSpace(scene.name) ? "Unknown" : scene.name;
        }
        catch
        {
            return "Unknown";
        }
    }

    public static Vector3 GetActiveCameraPosition()
    {
        try
        {
            var cam = Camera.main;
            if (cam != null)
                return cam.transform.position;

            var allCams = Camera.allCameras;
            if (allCams != null && allCams.Length > 0 && allCams[0] != null)
                return allCams[0].transform.position;
        }
        catch
        {
            // Ignore transient camera errors during scene transitions
        }

        return Vector3.zero;
    }

    public static int GetActiveRendererCountFast()
    {
        try
        {
            var renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            int active = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r != null && r.enabled && r.gameObject.activeInHierarchy)
                    active++;
            }
            return active;
        }
        catch
        {
            return 0;
        }
    }

    public static SceneAuditSnapshot RunDeepAudit()
    {
        var sw = Stopwatch.StartNew();
        string sceneName = GetActiveSceneName();
        int loadedScenes = SceneManager.sceneCount;

        // 1. Index all renderers belonging to any LODGroup
        var lodGroups = UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None);
        var lodRendererIds = new HashSet<int>();
        for (int i = 0; i < lodGroups.Length; i++)
        {
            var lg = lodGroups[i];
            if (lg == null) continue;
            var lods = lg.GetLODs();
            if (lods == null) continue;
            for (int l = 0; l < lods.Length; l++)
            {
                var rends = lods[l].renderers;
                if (rends == null) continue;
                for (int r = 0; r < rends.Length; r++)
                {
                    if (rends[r] != null)
                        lodRendererIds.Add(rends[r].GetInstanceID());
                }
            }
        }

        // 2. Scan active MeshRenderers & SkinnedMeshRenderers
        var renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        var meshOffenders = new List<MeshOffender>(256);
        var uniqueMeshIds = new HashSet<int>();
        var uniqueMaterialIds = new HashSet<int>();
        var shaderGroups = new Dictionary<string, ShaderAccumulator>(StringComparer.Ordinal);

        int activeRenderers = 0;
        int staticBatchable = 0;
        int skinnedCount = 0;
        int shadowCasters = 0;
        int lodManaged = 0;
        long totalTriangles = 0;
        long totalVertices = 0;
        int totalSubMeshes = 0;

        for (int i = 0; i < renderers.Length; i++)
        {
            var renderer = renderers[i];
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                continue;

            Mesh? mesh = null;
            bool isSkinned = false;

            if (renderer is MeshRenderer)
            {
                var mf = renderer.GetComponent<MeshFilter>();
                if (mf != null) mesh = mf.sharedMesh;
            }
            else if (renderer is SkinnedMeshRenderer smr)
            {
                mesh = smr.sharedMesh;
                isSkinned = true;
            }
            else
            {
                continue;
            }

            if (mesh == null)
                continue;

            activeRenderers++;
            if (isSkinned) skinnedCount++;
            if (renderer.isPartOfStaticBatch || renderer.gameObject.isStatic) staticBatchable++;

            bool castsShadows = renderer.shadowCastingMode != ShadowCastingMode.Off;
            if (castsShadows) shadowCasters++;

            bool hasLod = lodRendererIds.Contains(renderer.GetInstanceID());
            if (hasLod) lodManaged++;

            uniqueMeshIds.Add(mesh.GetInstanceID());

            int tris = GetMeshTriangleCountSafe(mesh);
            int verts = mesh.vertexCount;
            int subMeshes = Math.Max(1, mesh.subMeshCount);
            totalTriangles += tris;
            totalVertices += verts;
            totalSubMeshes += subMeshes;

            var mats = renderer.sharedMaterials;
            int matCount = mats?.Length ?? 0;
            if (mats != null)
            {
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null) continue;
                    int matId = mat.GetInstanceID();
                    uniqueMaterialIds.Add(matId);

                    string shaderName = mat.shader != null ? mat.shader.name : "Missing Shader";
                    if (!shaderGroups.TryGetValue(shaderName, out var acc))
                    {
                        acc = new ShaderAccumulator(shaderName, mat.enableInstancing);
                        shaderGroups[shaderName] = acc;
                    }
                    acc.MaterialIds.Add(matId);
                    acc.RendererCount++;
                    acc.TotalTriangles += tris / Math.Max(1, matCount);
                    if (mat.enableInstancing) acc.SupportsInstancing = true;
                }
            }

            var pos = renderer.transform.position;
            meshOffenders.Add(new MeshOffender(
                renderer.gameObject.name,
                mesh.name,
                BuildHierarchyPath(renderer.transform, maxDepth: 4),
                tris,
                verts,
                subMeshes,
                matCount,
                castsShadows,
                renderer.receiveShadows,
                hasLod,
                isSkinned,
                renderer.gameObject.isStatic,
                pos.x,
                pos.y,
                pos.z));
        }

        meshOffenders.Sort((a, b) => b.Triangles.CompareTo(a.Triangles));

        var shaderBreakdown = shaderGroups.Values
            .Select(g => new MaterialGroupStat(
                g.ShaderName,
                g.MaterialIds.Count,
                g.RendererCount,
                g.TotalTriangles,
                g.SupportsInstancing))
            .OrderByDescending(g => g.RendererCount)
            .Take(TopListLimit)
            .ToArray();

        // 3. Scan loaded Texture2D assets
        var textures = Resources.FindObjectsOfTypeAll<Texture2D>();
        var textureOffenders = new List<TextureOffender>(256);
        long totalVramBytes = 0;
        int npotCount = 0;
        int oversizedCount = 0;
        int uncompressedCount = 0;
        int readableCount = 0;
        int countedTextures = 0;

        for (int i = 0; i < textures.Length; i++)
        {
            var tex = textures[i];
            if (tex == null) continue;

            int w = tex.width;
            int h = tex.height;
            // Skip tiny 1x1-32x32 internal LUTs/UI sprites
            if (w < 64 && h < 64) continue;

            countedTextures++;
            string fmt = tex.format.ToString();
            int mips = tex.mipmapCount;
            long vram = TextureVramEstimator.EstimateVramBytes(w, h, fmt, mips);
            bool isPot = TextureVramEstimator.IsPowerOfTwo(w) && TextureVramEstimator.IsPowerOfTwo(h);
            bool isCompressed = TextureVramEstimator.IsCompressedFormat(fmt);
            bool isReadable = tex.isReadable;

            totalVramBytes += vram;
            if (!isPot) npotCount++;
            if (TextureVramEstimator.IsOversized(w, h)) oversizedCount++;
            if (!isCompressed) uncompressedCount++;
            if (isReadable) readableCount++;

            textureOffenders.Add(new TextureOffender(
                string.IsNullOrWhiteSpace(tex.name) ? "<unnamed>" : tex.name,
                w,
                h,
                fmt,
                mips,
                vram,
                isPot,
                isCompressed,
                isReadable));
        }

        textureOffenders.Sort((a, b) => b.EstimatedVramBytes.CompareTo(a.EstimatedVramBytes));

        // 4. Scan Colliders & Rigidbodies
        var colliders = UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None);
        var colliderOffenders = new List<ColliderOffender>(128);
        int totalColliders = 0;
        int meshColliderCount = 0;
        int concaveMeshColliderCount = 0;
        long totalMeshColliderTris = 0;
        int primitiveColliderCount = 0;
        int terrainColliderCount = 0;

        for (int i = 0; i < colliders.Length; i++)
        {
            var col = colliders[i];
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy)
                continue;

            totalColliders++;
            if (col is MeshCollider mc)
            {
                meshColliderCount++;
                if (!mc.convex) concaveMeshColliderCount++;
                int colTris = mc.sharedMesh != null ? GetMeshTriangleCountSafe(mc.sharedMesh) : 0;
                totalMeshColliderTris += colTris;
                var pos = mc.transform.position;
                colliderOffenders.Add(new ColliderOffender(
                    mc.gameObject.name,
                    "MeshCollider",
                    colTris,
                    mc.convex,
                    false,
                    pos.x,
                    pos.y,
                    pos.z));
            }
            else if (col is BoxCollider || col is SphereCollider || col is CapsuleCollider)
            {
                primitiveColliderCount++;
            }
            else if (col.GetType().Name.Contains("TerrainCollider", StringComparison.Ordinal))
            {
                terrainColliderCount++;
            }
        }

        colliderOffenders.Sort((a, b) => b.TriangleCount.CompareTo(a.TriangleCount));
        int activeRigidbodies = UnityEngine.Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)
            .Count(rb => rb != null && rb.gameObject.activeInHierarchy);

        // 5. Scan Lights, Particles, Terrains, Canvases
        var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        var lightStats = new List<LightStat>(32);
        int realtimeLights = 0;
        int shadowLights = 0;

        for (int i = 0; i < lights.Length; i++)
        {
            var l = lights[i];
            if (l == null || !l.enabled || !l.gameObject.activeInHierarchy)
                continue;

            bool isRealtime = l.bakingOutput.lightmapBakeType != LightmapBakeType.Baked;
            bool castsShadows = l.shadows != LightShadows.None;
            if (isRealtime) realtimeLights++;
            if (castsShadows && isRealtime) shadowLights++;

            lightStats.Add(new LightStat(
                l.gameObject.name,
                l.type.ToString(),
                castsShadows,
                l.range,
                l.intensity,
                isRealtime));
        }

        lightStats.Sort((a, b) =>
        {
            int c = b.CastsShadows.CompareTo(a.CastsShadows);
            return c != 0 ? c : b.Intensity.CompareTo(a.Intensity);
        });

        int activeParticles = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)
            .Count(ps => ps != null && ps.gameObject.activeInHierarchy);
        int activeTerrains = Terrain.activeTerrains?.Length ?? 0;
        int activeCanvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .Count(c => c != null && c.enabled && c.gameObject.activeInHierarchy);

        double managedHeapMb = GC.GetTotalMemory(false) / (1024.0 * 1024.0);
        sw.Stop();

        return new SceneAuditSnapshot
        {
            CapturedAtUtc = DateTime.UtcNow,
            SceneName = sceneName,
            LoadedSceneCount = loadedScenes,
            ScanDurationMs = sw.Elapsed.TotalMilliseconds,
            TotalActiveRenderers = activeRenderers,
            StaticBatchableRenderers = staticBatchable,
            SkinnedMeshRenderers = skinnedCount,
            ShadowCastingRenderers = shadowCasters,
            RenderersWithLodGroup = lodManaged,
            TotalLodGroups = lodGroups.Length,
            TotalTriangles = totalTriangles,
            TotalVertices = totalVertices,
            TotalSubMeshes = totalSubMeshes,
            UniqueMeshCount = uniqueMeshIds.Count,
            UniqueMaterialCount = uniqueMaterialIds.Count,
            UniqueShaderCount = shaderGroups.Count,
            TotalTextures = countedTextures,
            TotalEstimatedTextureVramBytes = totalVramBytes,
            NonPowerOfTwoTextureCount = npotCount,
            OversizedTextureCount = oversizedCount,
            UncompressedTextureCount = uncompressedCount,
            ReadableTextureCount = readableCount,
            TotalColliders = totalColliders,
            MeshColliderCount = meshColliderCount,
            ConcaveMeshColliderCount = concaveMeshColliderCount,
            TotalMeshColliderTriangles = totalMeshColliderTris,
            PrimitiveColliderCount = primitiveColliderCount,
            TerrainColliderCount = terrainColliderCount,
            ActiveRigidbodyCount = activeRigidbodies,
            TotalActiveLights = lightStats.Count,
            RealtimeLightCount = realtimeLights,
            ShadowCastingLightCount = shadowLights,
            ActiveParticleSystemCount = activeParticles,
            ActiveTerrainCount = activeTerrains,
            ActiveCanvasCount = activeCanvases,
            ManagedHeapMb = managedHeapMb,
            TopMeshes = meshOffenders.Take(TopListLimit).ToArray(),
            TopTextures = textureOffenders.Take(TopListLimit).ToArray(),
            ShaderBreakdown = shaderBreakdown,
            TopMeshColliders = colliderOffenders.Take(TopListLimit).ToArray(),
            ActiveLights = lightStats.Take(TopListLimit).ToArray()
        };
    }

    /// <summary>
    /// Computes triangle count without touching mesh.triangles (safe for non-readable GPU-only meshes).
    /// </summary>
    private static int GetMeshTriangleCountSafe(Mesh mesh)
    {
        try
        {
            int subCount = mesh.subMeshCount;
            long totalIndices = 0;
            for (int s = 0; s < subCount; s++)
            {
                if (mesh.GetTopology(s) == MeshTopology.Triangles)
                    totalIndices += mesh.GetIndexCount(s);
            }
            return (int)(totalIndices / 3);
        }
        catch
        {
            return 0;
        }
    }

    private static string BuildHierarchyPath(Transform transform, int maxDepth)
    {
        var parts = new Stack<string>();
        Transform? current = transform;
        int depth = 0;
        while (current != null && depth < maxDepth)
        {
            parts.Push(current.name);
            current = current.parent;
            depth++;
        }
        return string.Join("/", parts);
    }

    private sealed class ShaderAccumulator
    {
        public string ShaderName { get; }
        public HashSet<int> MaterialIds { get; } = new();
        public int RendererCount { get; set; }
        public int TotalTriangles { get; set; }
        public bool SupportsInstancing { get; set; }

        public ShaderAccumulator(string shaderName, bool supportsInstancing)
        {
            ShaderName = shaderName;
            SupportsInstancing = supportsInstancing;
        }
    }
}
