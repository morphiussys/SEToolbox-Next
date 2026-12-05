namespace SEToolbox.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Sandbox.Common.ObjectBuilders;
    using SEToolbox.Interop;
    using VRage.Game;

    public sealed class PbScriptEntry
    {
        public string GridName { get; set; }
        public string BlockName { get; set; }
        public long EntityId { get; set; }
        public string Program { get; set; }
        public string Storage { get; set; }
        public MyObjectBuilder_MyProgrammableBlock Block { get; set; }
    }

    public sealed class CustomDataEntry
    {
        public string GridName { get; set; }
        public string BlockName { get; set; }
        public long EntityId { get; set; }
        public string CustomData { get; set; }
        public MyObjectBuilder_TextPanel Block { get; set; }
    }

    public sealed class OwnerPcuSummary
    {
        public long OwnerId { get; set; }
        public int GridCount { get; set; }
        public int BlockCount { get; set; }
        public int TotalPcu { get; set; }
    }

    public static class GridCustomizerService
    {
        public static readonly string[] CommonArmorSkins =
        {
            "",
            "Clean_Armor",
            "Weldless_Armor",
            "Heavy_Rust_Armor",
            "Rusty_Armor",
            "Battered_Armor",
            "CarbonFiber_Armor",
            "SciFi_Armor",
            "Neon_Colorable_Surface",
            "DigitalCamouflage_Armor",
            "Wood_Armor",
            "Golden_Armor",
            "Silver_Armor",
        };

        public static int ApplyArmorSkin(IEnumerable<MyObjectBuilder_CubeGrid> grids, string skinSubtypeId)
        {
            if (grids == null)
                return 0;

            string normalized = string.IsNullOrWhiteSpace(skinSubtypeId) ? null : skinSubtypeId.Trim();
            int changed = 0;

            foreach (var grid in grids)
            {
                if (grid?.CubeBlocks == null)
                    continue;

                foreach (var block in grid.CubeBlocks)
                {
                    if (block == null)
                        continue;

                    if (!string.Equals(block.SkinSubtypeId, normalized, StringComparison.Ordinal))
                    {
                        block.SkinSubtypeId = normalized;
                        changed++;
                    }
                }
            }
            return changed;
        }

        public static List<PbScriptEntry> ExtractProgrammableBlocks(IEnumerable<MyObjectBuilder_CubeGrid> grids)
        {
            var list = new List<PbScriptEntry>();
            if (grids == null)
                return list;

            foreach (var grid in grids)
            {
                if (grid?.CubeBlocks == null)
                    continue;

                string gName = string.IsNullOrWhiteSpace(grid.DisplayName) ? $"Grid {grid.EntityId}" : grid.DisplayName;
                foreach (var block in grid.CubeBlocks)
                {
                    if (block is MyObjectBuilder_MyProgrammableBlock pb)
                    {
                        list.Add(new PbScriptEntry
                        {
                            GridName = gName,
                            BlockName = string.IsNullOrWhiteSpace(pb.CustomName) ? "Programmable Block" : pb.CustomName,
                            EntityId = pb.EntityId,
                            Program = pb.Program ?? string.Empty,
                            Storage = pb.Storage ?? string.Empty,
                            Block = pb,
                        });
                    }
                }
            }
            return list;
        }

        public static bool UpdateProgrammableBlockScript(PbScriptEntry entry, string newProgram)
        {
            if (entry?.Block == null)
                return false;

            entry.Program = newProgram ?? string.Empty;
            entry.Block.Program = entry.Program;
            return true;
        }

        public static List<CustomDataEntry> FindCustomDataBlocks(IEnumerable<MyObjectBuilder_CubeGrid> grids, string filter = null)
        {
            var list = new List<CustomDataEntry>();
            if (grids == null)
                return list;

            foreach (var grid in grids)
            {
                if (grid?.CubeBlocks == null)
                    continue;

                string gName = string.IsNullOrWhiteSpace(grid.DisplayName) ? $"Grid {grid.EntityId}" : grid.DisplayName;
                foreach (var block in grid.CubeBlocks)
                {
                    if (block is MyObjectBuilder_TextPanel tb)
                    {
                        string cd = tb.PublicDescription ?? string.Empty;
                        string bName = string.IsNullOrWhiteSpace(tb.CustomName) ? tb.SubtypeName : tb.CustomName;
                        if (!string.IsNullOrWhiteSpace(filter))
                        {
                            bool matchName = bName != null && bName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
                            bool matchData = cd.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
                            if (!matchName && !matchData)
                                continue;
                        }

                        list.Add(new CustomDataEntry
                        {
                            GridName = gName,
                            BlockName = string.IsNullOrWhiteSpace(bName) ? "LCD Panel" : bName,
                            EntityId = tb.EntityId,
                            CustomData = cd,
                            Block = tb,
                        });
                    }
                }
            }
            return list;
        }

        public static List<OwnerPcuSummary> ComputePcuByOwner(IEnumerable<MyObjectBuilder_CubeGrid> grids)
        {
            var byOwner = new Dictionary<long, (HashSet<long> gridIds, int blocks, int pcu)>();
            if (grids == null)
                return new List<OwnerPcuSummary>();

            foreach (var grid in grids)
            {
                if (grid?.CubeBlocks == null)
                    continue;

                foreach (var block in grid.CubeBlocks)
                {
                    if (block == null)
                        continue;

                    int pcu = 1;
                    try
                    {
                        var def = SpaceEngineersApi.GetCubeDefinition(block.TypeId, grid.GridSizeEnum, block.SubtypeName);
                        if (def != null)
                            pcu = Math.Max(0, def.PCU);
                    }
                    catch
                    {
                        pcu = 1;
                    }

                    long owner = block.Owner;
                    if (!byOwner.TryGetValue(owner, out var agg))
                        agg = (new HashSet<long>(), 0, 0);

                    agg.gridIds.Add(grid.EntityId);
                    agg.blocks++;
                    agg.pcu += pcu;
                    byOwner[owner] = agg;
                }
            }

            return byOwner
                .Select(kvp => new OwnerPcuSummary
                {
                    OwnerId = kvp.Key,
                    GridCount = kvp.Value.gridIds.Count,
                    BlockCount = kvp.Value.blocks,
                    TotalPcu = kvp.Value.pcu,
                })
                .OrderByDescending(s => s.TotalPcu)
                .ToList();
        }
    }
}
