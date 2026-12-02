namespace SEToolbox.Services
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using Sandbox.Common.ObjectBuilders;
    using SEToolbox.Interop;
    using VRage.Game;
    using VRage.Game.ObjectBuilders.Components;
    using VRage.ObjectBuilders;
    using VRageMath;

    public sealed class TrashCleanRules
    {
        public int MinBlockCount { get; set; } = 15;
        public bool RequirePowerOrBeacon { get; set; } = true;
        public bool RemoveFloatingObjects { get; set; } = true;
        public double? MaxDistanceFromPlayersKm { get; set; }
    }

    public sealed class TrashCandidate
    {
        public long EntityId { get; set; }
        public string Name { get; set; }
        public string Kind { get; set; }
        public int BlockCount { get; set; }
        public string Reason { get; set; }
        public bool Selected { get; set; } = true;
        public MyObjectBuilder_EntityBase Entity { get; set; }
    }

    public static class WorldCleanerService
    {
        public static List<TrashCandidate> FindCandidates(
            IEnumerable<MyObjectBuilder_EntityBase> entities,
            IEnumerable<Vector3D> playerPositions,
            TrashCleanRules rules)
        {
            var result = new List<TrashCandidate>();
            if (entities == null || rules == null)
                return result;

            var players = (playerPositions ?? Enumerable.Empty<Vector3D>()).ToList();

            foreach (var entity in entities)
            {
                if (entity == null)
                    continue;

                if (entity is MyObjectBuilder_FloatingObject floater && rules.RemoveFloatingObjects)
                {
                    result.Add(new TrashCandidate
                    {
                        EntityId = entity.EntityId,
                        Name = string.IsNullOrWhiteSpace(floater.Name) ? (floater.Item?.PhysicalContent?.SubtypeName ?? "Floating Object") : floater.Name,
                        Kind = "FloatingObject",
                        BlockCount = 0,
                        Reason = "Floating object",
                        Entity = entity,
                    });
                    continue;
                }

                if (entity is MyObjectBuilder_CubeGrid grid)
                {
                    int blocks = grid.CubeBlocks?.Count ?? 0;
                    var reasons = new List<string>();

                    if (rules.MinBlockCount > 0 && blocks < rules.MinBlockCount)
                        reasons.Add($"<{rules.MinBlockCount} blocks ({blocks})");

                    if (rules.RequirePowerOrBeacon && !HasPowerOrBeacon(grid))
                        reasons.Add("No power/beacon/antenna");

                    if (rules.MaxDistanceFromPlayersKm.HasValue && players.Count > 0 && grid.PositionAndOrientation.HasValue)
                    {
                        var gPos = (Vector3D)grid.PositionAndOrientation.Value.Position;
                        double minKm = players.Min(p => Vector3D.Distance(p, gPos)) / 1000.0;
                        if (minKm > rules.MaxDistanceFromPlayersKm.Value)
                            reasons.Add($">{rules.MaxDistanceFromPlayersKm.Value:0.#} km ({minKm:0.#} km)");
                    }

                    if (reasons.Count > 0)
                    {
                        result.Add(new TrashCandidate
                        {
                            EntityId = grid.EntityId,
                            Name = string.IsNullOrWhiteSpace(grid.DisplayName) ? $"Grid {grid.EntityId}" : grid.DisplayName,
                            Kind = grid.IsStatic ? "Station" : (grid.GridSizeEnum == MyCubeSize.Large ? "LargeGrid" : "SmallGrid"),
                            BlockCount = blocks,
                            Reason = string.Join("; ", reasons),
                            Entity = grid,
                        });
                    }
                }
            }

            return result;
        }

        private static bool HasPowerOrBeacon(MyObjectBuilder_CubeGrid grid)
        {
            if (grid?.CubeBlocks == null)
                return false;

            foreach (var block in grid.CubeBlocks)
            {
                if (block is MyObjectBuilder_Reactor ||
                    block is MyObjectBuilder_BatteryBlock ||
                    block is MyObjectBuilder_SolarPanel ||
                    block is MyObjectBuilder_WindTurbine ||
                    block is MyObjectBuilder_HydrogenEngine ||
                    block is MyObjectBuilder_Beacon ||
                    block is MyObjectBuilder_RadioAntenna)
                {
                    return true;
                }
            }
            return false;
        }

        public static int ApplyCleanup(IList<MyObjectBuilder_EntityBase> entities, IEnumerable<TrashCandidate> candidates)
        {
            if (entities == null || candidates == null)
                return 0;

            var toRemove = new HashSet<long>(candidates.Where(c => c.Selected).Select(c => c.EntityId));
            int removed = 0;
            for (int i = entities.Count - 1; i >= 0; i--)
            {
                if (entities[i] != null && toRemove.Contains(entities[i].EntityId))
                {
                    entities.RemoveAt(i);
                    removed++;
                }
            }
            return removed;
        }

        public static int RunCliClean(string worldPath, TrashCleanRules rules, bool dryRun, bool createBackup, out string summary)
        {
            if (string.IsNullOrWhiteSpace(worldPath) || !Directory.Exists(worldPath))
            {
                summary = $"World directory not found: '{worldPath}'";
                return 2;
            }

            string sbsPath = Path.Combine(worldPath, "SANDBOX_0_0_0_.sbs");
            if (!File.Exists(sbsPath))
            {
                summary = $"Sector file not found: '{sbsPath}'";
                return 2;
            }

            SpaceEngineersCore.LoadDefinitions();

            if (!SpaceEngineersApi.TryReadSpaceEngineersFile<MyObjectBuilder_Sector>(sbsPath, out var sector, out _, out _))
            {
                summary = $"Failed to parse sector file: '{sbsPath}'";
                return 3;
            }

            var entities = sector.SectorObjects ?? new List<MyObjectBuilder_EntityBase>();
            var playerPositions = entities.OfType<MyObjectBuilder_Character>()
                .Where(c => c.PositionAndOrientation.HasValue)
                .Select(c => (Vector3D)c.PositionAndOrientation.Value.Position)
                .ToList();

            var candidates = FindCandidates(entities, playerPositions, rules);
            if (dryRun)
            {
                summary = $"[DRY-RUN] Found {candidates.Count} trash candidate(s) in '{worldPath}'.";
                return 0;
            }

            if (createBackup)
            {
                string backup = sbsPath + $".bak_{DateTime.Now:yyyyMMdd_HHmmss}";
                File.Copy(sbsPath, backup, overwrite: true);
            }

            int removed = ApplyCleanup(entities, candidates);
            sector.SectorObjects = entities;
            SpaceEngineersApi.WriteSpaceEngineersFile(sector, sbsPath);
            summary = $"[CLEAN] Removed {removed} entity(ies) from '{worldPath}'.";
            return 0;
        }
    }
}
