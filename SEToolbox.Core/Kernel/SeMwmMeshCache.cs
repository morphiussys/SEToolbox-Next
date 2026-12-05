using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using VRageMath;
using VRageMath.PackedVector;
using VRageRender.Import;

namespace SEToolbox.Core.Kernel
{
    public sealed class CachedMwmMesh
    {
        public Vector3[] Positions { get; }
        public int[] Indices { get; }
        public int TriangleCount => Indices.Length / 3;

        public CachedMwmMesh(Vector3[] positions, int[] indices)
        {
            Positions = positions;
            Indices = indices;
        }
    }

    /// <summary>
    /// Thread-safe in-memory cache of unpacked Space Engineers .mwm block geometry.
    /// </summary>
    public static class SeMwmMeshCache
    {
        private const int MaxCachedModels = 1500;
        private static readonly ConcurrentDictionary<string, CachedMwmMesh> Cache =
            new ConcurrentDictionary<string, CachedMwmMesh>(StringComparer.OrdinalIgnoreCase);

        public static CachedMwmMesh GetOrLoad(string modelPath)
        {
            if (string.IsNullOrWhiteSpace(modelPath))
                return null;

            var normalizedKey = modelPath.Trim().Replace('/', '\\');
            if (Cache.TryGetValue(normalizedKey, out var cached))
                return cached;

            var loaded = LoadFromDisk(normalizedKey);
            if (Cache.Count >= MaxCachedModels)
                Cache.Clear();

            Cache[normalizedKey] = loaded;
            return loaded;
        }

        public static void Clear() => Cache.Clear();

        private static CachedMwmMesh LoadFromDisk(string modelPath)
        {
            try
            {
                var contentRoot = SeKernelHost.ContentPath;
                if (string.IsNullOrWhiteSpace(contentRoot) || !Directory.Exists(contentRoot))
                    return null;

                var fullRoot = Path.GetFullPath(contentRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                var candidate = ResolveSafeContentPath(fullRoot, modelPath);
                if (candidate == null || !File.Exists(candidate))
                    return null;

                var importer = new MyModelImporter();
                importer.ImportData(candidate);
                var tags = importer.GetTagData();
                if (tags == null)
                    return null;

                // Modern Space Engineers .mwm files store geometry in a separate _LOD0 / GeometryDataAsset file.
                if (!tags.ContainsKey(MyImporterConstants.TAG_VERTICES))
                {
                    string geomAssetPath = null;
                    if (tags.TryGetValue(MyImporterConstants.TAG_LODS, out var rawLods) &&
                        rawLods is MyLODDescriptor[] lods && lods.Length > 0)
                    {
                        // Prefer a mid/coarser LOD if present on disk for fast preview; fallback to LOD[0].
                        for (int i = Math.Min(lods.Length - 1, 1); i >= 0; i--)
                        {
                            var lodModel = lods[i]?.Model;
                            if (!string.IsNullOrWhiteSpace(lodModel))
                            {
                                var resolvedLod = ResolveSafeContentPath(fullRoot, EnsureMwmExt(lodModel));
                                if (resolvedLod != null && File.Exists(resolvedLod))
                                {
                                    geomAssetPath = resolvedLod;
                                    break;
                                }
                            }
                        }
                    }

                    if (geomAssetPath == null &&
                        tags.TryGetValue("GeometryDataAsset", out var rawGeom) &&
                        rawGeom is string geomStr &&
                        !string.IsNullOrWhiteSpace(geomStr))
                    {
                        geomAssetPath = ResolveSafeContentPath(fullRoot, EnsureMwmExt(geomStr));
                    }

                    if (geomAssetPath == null || !File.Exists(geomAssetPath))
                        return null;

                    var geomImporter = new MyModelImporter();
                    geomImporter.ImportData(geomAssetPath);
                    tags = geomImporter.GetTagData();
                    if (tags == null)
                        return null;
                }

                if (!tags.TryGetValue(MyImporterConstants.TAG_VERTICES, out var rawVerts) ||
                    !(rawVerts is HalfVector4[] halfVerts) ||
                    halfVerts.Length == 0)
                {
                    return null;
                }

                if (!tags.TryGetValue(MyImporterConstants.TAG_MESH_PARTS, out var rawParts) ||
                    !(rawParts is List<MyMeshPartInfo> parts) ||
                    parts.Count == 0)
                {
                    return null;
                }

                var indexList = new List<int>();
                foreach (var part in parts)
                {
                    if (part?.m_indices == null || part.m_indices.Count < 3)
                        continue;

                    int triCount = part.m_indices.Count / 3;
                    for (int t = 0; t < triCount; t++)
                    {
                        int i0 = part.m_indices[t * 3];
                        int i1 = part.m_indices[t * 3 + 1];
                        int i2 = part.m_indices[t * 3 + 2];
                        if ((uint)i0 < (uint)halfVerts.Length &&
                            (uint)i1 < (uint)halfVerts.Length &&
                            (uint)i2 < (uint)halfVerts.Length)
                        {
                            // Space Engineers .mwm uses DirectX CW winding; flip to WPF CCW outward winding.
                            indexList.Add(i0);
                            indexList.Add(i2);
                            indexList.Add(i1);
                        }
                    }
                }

                if (indexList.Count == 0)
                    return null;

                var positions = new Vector3[halfVerts.Length];
                for (int i = 0; i < halfVerts.Length; i++)
                {
                    var v4 = halfVerts[i].ToVector4();
                    positions[i] = new Vector3(v4.W * v4.X, v4.W * v4.Y, v4.W * v4.Z);
                }

                return new CachedMwmMesh(positions, indexList.ToArray());
            }
            catch
            {
                return null;
            }
        }

        private static string EnsureMwmExt(string path) =>
            path.EndsWith(".mwm", StringComparison.OrdinalIgnoreCase) ? path : path + ".mwm";

        private static string ResolveSafeContentPath(string fullRoot, string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;
            var candidate = Path.IsPathRooted(path)
                ? Path.GetFullPath(path)
                : Path.GetFullPath(Path.Combine(fullRoot, path));
            return candidate.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase) ? candidate : null;
        }
    }
}
