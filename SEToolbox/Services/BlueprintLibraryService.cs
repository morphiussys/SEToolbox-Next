namespace SEToolbox.Services
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;
    using SEToolbox.Interop;
    using VRage.Game;
    using VRageMath;
    using IDType = VRage.MyEntityIdentifier.ID_OBJECT_TYPE;

    public sealed class BlueprintEntry
    {
        public string Name { get; set; }
        public string FilePath { get; set; }
        public string ThumbnailPath { get; set; }
        public int GridCount { get; set; }
        public int BlockCount { get; set; }
        public int TotalPcu { get; set; }
    }

    public static class BlueprintLibraryService
    {
        private static readonly ConcurrentDictionary<string, (DateTime LastWriteUtc, BlueprintEntry Entry)> _scanCache
            = new ConcurrentDictionary<string, (DateTime, BlueprintEntry)>(StringComparer.OrdinalIgnoreCase);

        public static void ClearCache() => _scanCache.Clear();

        public static List<BlueprintEntry> ScanBlueprints(string blueprintsRoot)
        {
            if (string.IsNullOrWhiteSpace(blueprintsRoot) || !Directory.Exists(blueprintsRoot))
                return new List<BlueprintEntry>();

            var files = Directory.EnumerateFiles(blueprintsRoot, "bp.sbc", SearchOption.AllDirectories).ToList();
            var bag = new ConcurrentBag<BlueprintEntry>();

            Parallel.ForEach(files, bpFile =>
            {
                try
                {
                    DateTime mtime = File.GetLastWriteTimeUtc(bpFile);
                    if (_scanCache.TryGetValue(bpFile, out var cached) && cached.LastWriteUtc == mtime)
                    {
                        if (cached.Entry != null)
                            bag.Add(cached.Entry);
                        return;
                    }

                    if (!SpaceEngineersApi.TryReadSpaceEngineersFile<MyObjectBuilder_Definitions>(bpFile, out var defs, out _, out _))
                        return;

                    var bp = defs?.ShipBlueprints?.FirstOrDefault();
                    if (bp?.CubeGrids == null || bp.CubeGrids.Length == 0)
                        return;

                    int blocks = bp.CubeGrids.Sum(g => g?.CubeBlocks?.Count ?? 0);
                    var pcuList = GridCustomizerService.ComputePcuByOwner(bp.CubeGrids);
                    int totalPcu = pcuList.Sum(p => p.TotalPcu);

                    string dir = Path.GetDirectoryName(bpFile);
                    string thumb = dir != null ? Path.Combine(dir, "thumb.png") : null;
                    string name = !string.IsNullOrWhiteSpace(bp.Id.SubtypeName)
                        ? bp.Id.SubtypeName
                        : (dir != null ? Path.GetFileName(dir) : "Blueprint");

                    var entry = new BlueprintEntry
                    {
                        Name = name,
                        FilePath = bpFile,
                        ThumbnailPath = thumb != null && File.Exists(thumb) ? thumb : null,
                        GridCount = bp.CubeGrids.Length,
                        BlockCount = blocks,
                        TotalPcu = totalPcu,
                    };

                    _scanCache[bpFile] = (mtime, entry);
                    bag.Add(entry);
                }
                catch
                {
                    // Skip malformed or unreadable blueprint entries.
                }
            });

            return bag.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static List<MyObjectBuilder_CubeGrid> CloneGridsAtPosition(string bpFilePath, Vector3D targetPosition)
        {
            var cloned = new List<MyObjectBuilder_CubeGrid>();
            if (string.IsNullOrWhiteSpace(bpFilePath) || !File.Exists(bpFilePath))
                return cloned;

            if (!SpaceEngineersApi.TryReadSpaceEngineersFile<MyObjectBuilder_Definitions>(bpFilePath, out var defs, out _, out _))
                return cloned;

            var bp = defs?.ShipBlueprints?.FirstOrDefault();
            if (bp?.CubeGrids == null || bp.CubeGrids.Length == 0)
                return cloned;

            Vector3D? anchor = null;
            foreach (var src in bp.CubeGrids)
            {
                if (src == null)
                    continue;

                var copy = (MyObjectBuilder_CubeGrid)src.Clone();
                copy.EntityId = SpaceEngineersApi.GenerateEntityId(IDType.ENTITY);

                if (copy.CubeBlocks != null)
                {
                    foreach (var b in copy.CubeBlocks)
                    {
                        if (b != null && b.EntityId != 0)
                            b.EntityId = SpaceEngineersApi.GenerateEntityId(IDType.ENTITY);
                    }
                }

                if (copy.PositionAndOrientation.HasValue)
                {
                    var po = copy.PositionAndOrientation.Value;
                    var pos = (Vector3D)po.Position;
                    if (!anchor.HasValue)
                        anchor = pos;

                    po.Position = targetPosition + (pos - anchor.Value);
                    copy.PositionAndOrientation = po;
                }

                cloned.Add(copy);
            }

            return cloned;
        }
    }
}
