namespace SEToolbox.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Sandbox.Common.ObjectBuilders;
    using Sandbox.Definitions;
    using SEToolbox.Interop;
    using VRage.Game;

    public sealed class DependencyEntry
    {
        public string Category { get; set; } // "DLC", "Mod", or "Missing"
        public string Name { get; set; }
        public string SubtypeId { get; set; }
        public int BlockCount { get; set; }
        public int GridCount { get; set; }
    }

    public sealed class DependencyReport
    {
        public int TotalGridsScanned { get; set; }
        public int TotalBlocksScanned { get; set; }
        public List<DependencyEntry> Entries { get; } = new List<DependencyEntry>();
        public int MissingBlockCount => Entries.Where(e => e.Category == "Missing").Sum(e => e.BlockCount);
        public int DlcBlockCount => Entries.Where(e => e.Category == "DLC").Sum(e => e.BlockCount);
        public int ModBlockCount => Entries.Where(e => e.Category == "Mod").Sum(e => e.BlockCount);
    }

    /// <summary>
    /// Scans Space Engineers CubeGrids for DLC, Workshop Mod, and missing block definitions,
    /// and provides safe vanilla-downgrade and missing-block stripping operations.
    /// </summary>
    public static class DependencyAnalyzer
    {
        public static DependencyReport Analyze(IEnumerable<MyObjectBuilder_CubeGrid> grids)
        {
            var report = new DependencyReport();
            if (grids == null)
                return report;

            var buckets = new Dictionary<string, (DependencyEntry entry, HashSet<long> gridIds)>(StringComparer.OrdinalIgnoreCase);

            foreach (var grid in grids)
            {
                if (grid?.CubeBlocks == null)
                    continue;

                report.TotalGridsScanned++;
                foreach (var block in grid.CubeBlocks)
                {
                    if (block == null)
                        continue;

                    report.TotalBlocksScanned++;
                    string subtype = string.IsNullOrEmpty(block.SubtypeName) ? "(default)" : block.SubtypeName;
                    MyCubeBlockDefinition def = null;
                    try
                    {
                        def = SpaceEngineersApi.GetCubeDefinition(block.TypeId, grid.GridSizeEnum, block.SubtypeName);
                    }
                    catch
                    {
                        def = null;
                    }

                    if (def == null)
                    {
                        string key = $"Missing|{block.TypeId}|{subtype}";
                        AddBucket(buckets, key, "Missing", $"{block.TypeId.ToString().Replace("MyObjectBuilder_", "")}: {subtype}", subtype, grid.EntityId);
                        continue;
                    }

                    if (def.DLCs != null && def.DLCs.Length > 0)
                    {
                        foreach (string dlc in def.DLCs)
                        {
                            if (string.IsNullOrWhiteSpace(dlc))
                                continue;
                            string key = $"DLC|{dlc}";
                            AddBucket(buckets, key, "DLC", dlc, subtype, grid.EntityId);
                        }
                    }

                    if (def.Context != null && !def.Context.IsBaseGame)
                    {
                        string modName = string.IsNullOrWhiteSpace(def.Context.ModName)
                            ? (def.Context.ModId ?? "Unknown Mod")
                            : def.Context.ModName;
                        string key = $"Mod|{modName}";
                        AddBucket(buckets, key, "Mod", modName, subtype, grid.EntityId);
                    }
                }
            }

            foreach (var item in buckets.Values.OrderBy(v => v.entry.Category).ThenByDescending(v => v.entry.BlockCount))
            {
                item.entry.GridCount = item.gridIds.Count;
                report.Entries.Add(item.entry);
            }

            return report;
        }

        private static void AddBucket(
            Dictionary<string, (DependencyEntry entry, HashSet<long> gridIds)> buckets,
            string key,
            string category,
            string name,
            string subtype,
            long gridId)
        {
            if (!buckets.TryGetValue(key, out var bucket))
            {
                bucket = (new DependencyEntry
                {
                    Category = category,
                    Name = name,
                    SubtypeId = subtype,
                    BlockCount = 0,
                }, new HashSet<long>());
                buckets[key] = bucket;
            }

            bucket.entry.BlockCount++;
            bucket.gridIds.Add(gridId);
        }

        public static int StripMissingBlocks(IEnumerable<MyObjectBuilder_CubeGrid> grids)
        {
            if (grids == null)
                return 0;

            int removed = 0;
            foreach (var grid in grids)
            {
                if (grid?.CubeBlocks == null)
                    continue;

                for (int i = grid.CubeBlocks.Count - 1; i >= 0; i--)
                {
                    var block = grid.CubeBlocks[i];
                    if (block == null)
                        continue;

                    MyCubeBlockDefinition def = null;
                    try
                    {
                        def = SpaceEngineersApi.GetCubeDefinition(block.TypeId, grid.GridSizeEnum, block.SubtypeName);
                    }
                    catch
                    {
                        def = null;
                    }

                    if (def == null)
                    {
                        grid.CubeBlocks.RemoveAt(i);
                        removed++;
                    }
                }
            }
            return removed;
        }

        public static int ClearDlcSkinsAndDowngradeArmor(IEnumerable<MyObjectBuilder_CubeGrid> grids)
        {
            if (grids == null)
                return 0;

            int changed = 0;
            foreach (var grid in grids)
            {
                if (grid?.CubeBlocks == null)
                    continue;

                string armorFallback = grid.GridSizeEnum == MyCubeSize.Large
                    ? "LargeBlockArmorBlock"
                    : "SmallBlockArmorBlock";
                string heavyFallback = grid.GridSizeEnum == MyCubeSize.Large
                    ? "LargeHeavyBlockArmorBlock"
                    : "SmallHeavyBlockArmorBlock";

                foreach (var block in grid.CubeBlocks)
                {
                    if (block == null)
                        continue;

                    if (!string.IsNullOrEmpty(block.SkinSubtypeId))
                    {
                        block.SkinSubtypeId = null;
                        changed++;
                    }

                    if (block is MyObjectBuilder_CubeBlock && block.GetType() == typeof(MyObjectBuilder_CubeBlock))
                    {
                        var def = SpaceEngineersApi.GetCubeDefinition(block.TypeId, grid.GridSizeEnum, block.SubtypeName);
                        bool isNonVanilla = def == null || (def.DLCs != null && def.DLCs.Length > 0) || (def.Context != null && !def.Context.IsBaseGame);
                        if (isNonVanilla)
                        {
                            bool isHeavy = !string.IsNullOrEmpty(block.SubtypeName) &&
                                           block.SubtypeName.IndexOf("Heavy", StringComparison.OrdinalIgnoreCase) >= 0;
                            block.SubtypeName = isHeavy ? heavyFallback : armorFallback;
                            changed++;
                        }
                    }
                }
            }
            return changed;
        }
    }
}
