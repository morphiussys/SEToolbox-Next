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
        private static readonly ConcurrentDictionary<string, (long LastWriteTicks, long FileSize, BlueprintEntry Entry)> _scanCache
            = new ConcurrentDictionary<string, (long, long, BlueprintEntry)>(StringComparer.OrdinalIgnoreCase);
        private static bool _diskCacheLoaded;

        private static string DiskCachePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SEToolbox",
            "blueprint-cache.tsv");

        public static void ClearCache()
        {
            _scanCache.Clear();
            _diskCacheLoaded = false;
        }

        private static void EnsureDiskCacheLoaded()
        {
            if (_diskCacheLoaded) return;
            _diskCacheLoaded = true;
            try
            {
                if (!File.Exists(DiskCachePath)) return;
                foreach (var line in File.ReadAllLines(DiskCachePath))
                {
                    var p = line.Split('\t');
                    if (p.Length >= 8 &&
                        long.TryParse(p[1], out long ticks) &&
                        long.TryParse(p[2], out long size) &&
                        int.TryParse(p[5], out int grids) &&
                        int.TryParse(p[6], out int blocks) &&
                        int.TryParse(p[7], out int pcu))
                    {
                        _scanCache[p[0]] = (ticks, size, new BlueprintEntry
                        {
                            FilePath = p[0],
                            Name = p[3],
                            ThumbnailPath = string.IsNullOrEmpty(p[4]) ? null : p[4],
                            GridCount = grids,
                            BlockCount = blocks,
                            TotalPcu = pcu
                        });
                    }
                }
            }
            catch { }
        }

        private static void SaveDiskCache()
        {
            try
            {
                var dir = Path.GetDirectoryName(DiskCachePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var lines = _scanCache
                    .Where(kv => kv.Value.Entry != null)
                    .Select(kv => string.Join("\t",
                        (kv.Key ?? string.Empty).Replace('\t', ' '),
                        kv.Value.LastWriteTicks.ToString(),
                        kv.Value.FileSize.ToString(),
                        (kv.Value.Entry.Name ?? string.Empty).Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '),
                        (kv.Value.Entry.ThumbnailPath ?? string.Empty).Replace('\t', ' '),
                        kv.Value.Entry.GridCount.ToString(),
                        kv.Value.Entry.BlockCount.ToString(),
                        kv.Value.Entry.TotalPcu.ToString()));
                File.WriteAllLines(DiskCachePath, lines);
            }
            catch { }
        }

        public static List<BlueprintEntry> ScanBlueprints(string blueprintsRoot)
        {
            if (string.IsNullOrWhiteSpace(blueprintsRoot) || !Directory.Exists(blueprintsRoot))
                return new List<BlueprintEntry>();

            EnsureDiskCacheLoaded();

            var files = Directory.EnumerateFiles(blueprintsRoot, "bp.sbc", SearchOption.AllDirectories).ToList();
            var bag = new ConcurrentBag<BlueprintEntry>();
            bool cacheDirty = false;

            Parallel.ForEach(files, bpFile =>
            {
                try
                {
                    var fi = new FileInfo(bpFile);
                    long ticks = fi.LastWriteTimeUtc.Ticks;
                    long size = fi.Length;
                    if (_scanCache.TryGetValue(bpFile, out var cached) &&
                        cached.LastWriteTicks == ticks && cached.FileSize == size)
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

                    _scanCache[bpFile] = (ticks, size, entry);
                    cacheDirty = true;
                    bag.Add(entry);
                }
                catch
                {
                    // Skip malformed or unreadable blueprint entries.
                }
            });

            if (cacheDirty)
                SaveDiskCache();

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
