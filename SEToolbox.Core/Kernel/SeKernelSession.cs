using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Sandbox.Common.ObjectBuilders;
using SEToolbox.Interop;
using SEToolbox.Services;
using SEToolbox.Support;
using VRage.Game;
using VRage.Game.ObjectBuilders.Components;
using VRage.ObjectBuilders;
using VRageMath;

namespace SEToolbox.Core.Kernel
{
    /// <summary>
    /// Headless, async/await Space Engineers world session.
    /// Zero WPF / Dispatcher / BackgroundWorker dependencies.
    /// </summary>
    public sealed class SeKernelSession
    {
        private MyObjectBuilder_Checkpoint _checkpoint;
        private MyObjectBuilder_Sector _sector;
        private readonly UndoManager _undoManager = new UndoManager();

        public WorldInfo ActiveWorld { get; private set; }
        public bool IsWorldLoaded => _checkpoint != null && _sector != null;
        public bool IsModified { get; private set; }
        public bool CanUndo => _undoManager.CanUndo;
        public bool CanRedo => _undoManager.CanRedo;
        public Vector3D PlayerPosition { get; private set; }

        public Task<List<WorldInfo>> DiscoverWorldsAsync(CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                SeKernelHost.Initialize();
                var savesRoot = Path.Combine(SeKernelHost.UserDataPath, "Saves");
                var results = new ConcurrentBag<WorldInfo>();

                if (!Directory.Exists(savesRoot))
                    return new List<WorldInfo>();

                var sbcFiles = new List<string>();
                foreach (var userDir in Directory.GetDirectories(savesRoot))
                {
                    foreach (var worldDir in Directory.GetDirectories(userDir))
                    {
                        var candidate = Path.Combine(worldDir, "Sandbox.sbc");
                        if (File.Exists(candidate))
                            sbcFiles.Add(candidate);
                    }
                }
                Parallel.ForEach(sbcFiles, new ParallelOptions { CancellationToken = ct }, sbcPath =>
                {
                    try
                    {
                        var dir = Path.GetDirectoryName(sbcPath);
                        if (string.IsNullOrEmpty(dir)) return;

                        var sectorPath = Path.Combine(dir, "SANDBOX_0_0_0_.sbs");
                        var binSectorPath = Path.Combine(dir, "SANDBOX_0_0_0_.sbsB5");
                        if (!File.Exists(sectorPath) && !File.Exists(binSectorPath))
                            return;

                        string name = Path.GetFileName(dir);
                        string gameMode = "Unknown";
                        if (SpaceEngineersApi.TryReadSpaceEngineersFile<MyObjectBuilder_Checkpoint>(sbcPath, out var cp, out _, out _))
                        {
                            if (!string.IsNullOrWhiteSpace(cp.SessionName))
                                name = cp.SessionName;
                            gameMode = cp.Settings?.GameMode.ToString() ?? "Survival";
                        }

                        results.Add(new WorldInfo
                        {
                            Name = name,
                            DirectoryPath = dir,
                            SandboxPath = sbcPath,
                            SectorPath = File.Exists(sectorPath) ? sectorPath : binSectorPath,
                            LastSavedUtc = File.GetLastWriteTimeUtc(sbcPath),
                            GameMode = gameMode
                        });
                    }
                    catch
                    {
                        // Skip unreadable/corrupt save folders
                    }
                });

                return results.OrderByDescending(w => w.LastSavedUtc).ToList();
            }, ct);
        }

        public Task<List<EntitySummary>> LoadWorldAsync(WorldInfo world, IProgress<string> progress = null, CancellationToken ct = default)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));

            return Task.Run(() =>
            {
                progress?.Report("Initializing Space Engineers kernel...");
                SeKernelHost.Initialize();
                try { SeKernelHost.LoadDefinitions(); } catch { }
                ct.ThrowIfCancellationRequested();

                progress?.Report($"Reading {Path.GetFileName(world.SandboxPath)}...");
                if (!SpaceEngineersApi.TryReadSpaceEngineersFile<MyObjectBuilder_Checkpoint>(world.SandboxPath, out var cp, out _, out var cpError))
                    throw new InvalidOperationException($"Failed to load checkpoint: {world.SandboxPath}" + (string.IsNullOrEmpty(cpError) ? string.Empty : $" ({cpError})"));

                ct.ThrowIfCancellationRequested();
                progress?.Report($"Reading sector {Path.GetFileName(world.SectorPath)}...");
                if (!SpaceEngineersApi.TryReadSpaceEngineersFile<MyObjectBuilder_Sector>(world.SectorPath, out var sector, out _, out var sectorError))
                    throw new InvalidOperationException($"Failed to load sector: {world.SectorPath}" + (string.IsNullOrEmpty(sectorError) ? string.Empty : $" ({sectorError})"));

                if ((sector?.SectorObjects == null || sector.SectorObjects.Count == 0) &&
                    world.SectorPath.EndsWith(".sbs", StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(world.SectorPath))
                {
                    if (SpaceEngineersApi.TryReadSpaceEngineersFile<MyObjectBuilder_Sector>(world.SectorPath, out var xmlSector, out _, out _, specificExtension: true) &&
                        xmlSector?.SectorObjects != null && xmlSector.SectorObjects.Count > 0)
                    {
                        sector = xmlSector;
                    }
                }

                _checkpoint = cp;
                _sector = sector;
                ActiveWorld = world;
                IsModified = false;
                _undoManager.Clear();

                // Locate player position for distance calculations
                var controlled = cp.ControlledObject;
                PlayerPosition = Vector3D.Zero;
                var firstChar = sector.SectorObjects?.OfType<MyObjectBuilder_Character>().FirstOrDefault();
                if (firstChar?.PositionAndOrientation != null)
                    PlayerPosition = firstChar.PositionAndOrientation.Value.Position;

                progress?.Report("Indexing entities...");
                return BuildEntitySummaries();
            }, ct);
        }

        public List<EntitySummary> GetEntitySummaries()
        {
            return IsWorldLoaded ? BuildEntitySummaries() : new List<EntitySummary>();
        }

        private List<EntitySummary> BuildEntitySummaries()
        {
            var objects = _sector?.SectorObjects;
            if (objects == null)
                return new List<EntitySummary>();

            return objects
                .Where(e => e != null)
                .AsParallel()
                .AsOrdered()
                .Select(CreateSummary)
                .ToList();
        }

        private EntitySummary CreateSummary(MyObjectBuilder_EntityBase entity)
        {
            var pos = entity.PositionAndOrientation.HasValue
                ? (Vector3D)entity.PositionAndOrientation.Value.Position
                : Vector3D.Zero;

            var summary = new EntitySummary
            {
                EntityId = entity.EntityId,
                Position = pos,
                PlayerDistance = Vector3D.Distance(pos, PlayerPosition),
                DisplayName = string.IsNullOrWhiteSpace(entity.Name) ? entity.EntityId.ToString() : entity.Name,
                GpsTag = GpsCoordinate.Format(string.IsNullOrWhiteSpace(entity.Name) ? $"Entity_{entity.EntityId}" : entity.Name, pos)
            };

            if (entity is MyObjectBuilder_CubeGrid grid)
            {
                summary.Kind = grid.IsStatic
                    ? EntityKind.Station
                    : (grid.GridSizeEnum == MyCubeSize.Large ? EntityKind.LargeGrid : EntityKind.SmallGrid);
                summary.DisplayName = string.IsNullOrWhiteSpace(grid.DisplayName) ? summary.DisplayName : grid.DisplayName;
                summary.BlockCount = grid.CubeBlocks?.Count ?? 0;
                summary.Description = $"{grid.GridSizeEnum} ({summary.BlockCount:#,##0} blocks)";
                summary.LinearVelocity = ((Vector3)grid.LinearVelocity).Length();
                summary.GpsTag = GpsCoordinate.Format(summary.DisplayName, pos);
            }
            else if (entity is MyObjectBuilder_Planet planet)
            {
                summary.Kind = EntityKind.Planet;
                summary.DisplayName = string.IsNullOrWhiteSpace(planet.StorageName) ? summary.DisplayName : planet.StorageName;
                summary.Description = $"Radius {planet.Radius:N0} m";
                summary.GpsTag = GpsCoordinate.Format(summary.DisplayName, pos);
            }
            else if (entity is MyObjectBuilder_VoxelMap voxel)
            {
                summary.Kind = EntityKind.Voxel;
                summary.DisplayName = string.IsNullOrWhiteSpace(voxel.StorageName) ? summary.DisplayName : voxel.StorageName;
                summary.Description = "Asteroid / Voxel";
            }
            else if (entity is MyObjectBuilder_Character character)
            {
                summary.Kind = EntityKind.Character;
                summary.DisplayName = string.IsNullOrWhiteSpace(character.DisplayName) ? "Player" : character.DisplayName;
                summary.Description = "Character";
            }
            else if (entity is MyObjectBuilder_FloatingObject floating)
            {
                summary.Kind = EntityKind.FloatingObject;
                summary.DisplayName = floating.Item?.PhysicalContent?.SubtypeName ?? "Floating Item";
                summary.Description = $"x{floating.Item?.Amount}";
            }
            else if (entity.TypeId.ToString().Contains("InventoryBag"))
            {
                summary.Kind = EntityKind.InventoryBag;
                summary.Description = "Inventory Bag";
            }
            else if (entity is MyObjectBuilder_Meteor)
            {
                summary.Kind = EntityKind.Meteor;
                summary.Description = "Meteor";
            }
            else
            {
                summary.Kind = EntityKind.Unknown;
                summary.Description = entity.TypeId.ToString();
            }

            return summary;
        }

        public Task SaveWorldAsync(IProgress<string> progress = null, CancellationToken ct = default)
        {
            if (!IsWorldLoaded) throw new InvalidOperationException("No world is loaded.");

            return Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                progress?.Report("Saving Sandbox.sbc...");
                SpaceEngineersApi.WriteSpaceEngineersFile(_checkpoint, ActiveWorld.SandboxPath);

                ct.ThrowIfCancellationRequested();
                progress?.Report("Saving sector...");
                SpaceEngineersApi.WriteSpaceEngineersFile(_sector, ActiveWorld.SectorPath);

                IsModified = false;
                progress?.Report("World saved.");
            }, ct);
        }

        public Task<GridInspection> InspectGridAsync(long entityId, CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                var grid = FindGrid(entityId);
                if (grid == null)
                    return null;

                var result = new GridInspection
                {
                    EntityId = grid.EntityId,
                    DisplayName = string.IsNullOrWhiteSpace(grid.DisplayName) ? grid.EntityId.ToString() : grid.DisplayName,
                    BlockCount = grid.CubeBlocks?.Count ?? 0,
                    IsStatic = grid.IsStatic,
                    GridSize = grid.GridSizeEnum.ToString()
                };

                if (grid.CubeBlocks != null)
                {
                    foreach (var b in grid.CubeBlocks)
                    {
                        var def = SpaceEngineersApi.GetCubeDefinition(b.TypeId, grid.GridSizeEnum, b.SubtypeName);
                        int pcu = def?.PCU ?? 1;
                        result.TotalPcu += pcu;
                        if (b.IntegrityPercent < 0.9999f) result.DamagedCount++;
                        if (b.BuildPercent < 0.9999f) result.IncompleteCount++;

                        result.Cubes.Add(new CubeSummary
                        {
                            EntityId = b.EntityId,
                            TypeId = b.TypeId.ToString(),
                            SubtypeName = b.SubtypeName,
                            FriendlyName = def?.DisplayNameText ?? b.SubtypeName ?? b.TypeId.ToString(),
                            BuildPercent = Math.Round(b.BuildPercent * 100.0, 2),
                            Pcu = pcu,
                            OwnerId = b.Owner,
                            BuiltById = b.BuiltBy,
                            Min = b.Min,
                            SkinSubtypeId = b.SkinSubtypeId
                        });
                    }
                }

                return result;
            }, ct);
        }

        public Task<GridMeshData> BuildGridMeshDataAsync(long entityId, CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                var grid = FindGrid(entityId);
                if (grid?.CubeBlocks == null || grid.CubeBlocks.Count == 0)
                    return new GridMeshData();

                var mesh = new GridMeshData { TotalBlocks = grid.CubeBlocks.Count };
                float cellSize = grid.GridSizeEnum == MyCubeSize.Large ? 2.5f : 0.5f;

                var occupied = new HashSet<Vector3I>();
                int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue;
                int maxX = int.MinValue, maxY = int.MinValue, maxZ = int.MinValue;

                foreach (var b in grid.CubeBlocks)
                {
                    var p = (Vector3I)b.Min;
                    occupied.Add(p);
                    if (p.X < minX) minX = p.X;
                    if (p.Y < minY) minY = p.Y;
                    if (p.Z < minZ) minZ = p.Z;
                    if (p.X > maxX) maxX = p.X;
                    if (p.Y > maxY) maxY = p.Y;
                    if (p.Z > maxZ) maxZ = p.Z;
                }

                var center = new Vector3((minX + maxX) * 0.5f * cellSize, (minY + maxY) * 0.5f * cellSize, (minZ + maxZ) * 0.5f * cellSize);
                mesh.BoundsX = (maxX - minX + 1) * cellSize;
                mesh.BoundsY = (maxY - minY + 1) * cellSize;
                mesh.BoundsZ = (maxZ - minZ + 1) * cellSize;

                float half = cellSize * 0.5f;
                foreach (var p in occupied)
                {
                    ct.ThrowIfCancellationRequested();
                    float cx = p.X * cellSize - center.X;
                    float cy = p.Y * cellSize - center.Y;
                    float cz = p.Z * cellSize - center.Z;

                    if (!occupied.Contains(new Vector3I(p.X + 1, p.Y, p.Z))) AddQuad(mesh, cx + half, cy, cz, 1, 0, 0, half);
                    if (!occupied.Contains(new Vector3I(p.X - 1, p.Y, p.Z))) AddQuad(mesh, cx - half, cy, cz, -1, 0, 0, half);
                    if (!occupied.Contains(new Vector3I(p.X, p.Y + 1, p.Z))) AddQuad(mesh, cx, cy + half, cz, 0, 1, 0, half);
                    if (!occupied.Contains(new Vector3I(p.X, p.Y - 1, p.Z))) AddQuad(mesh, cx, cy - half, cz, 0, -1, 0, half);
                    if (!occupied.Contains(new Vector3I(p.X, p.Y, p.Z + 1))) AddQuad(mesh, cx, cy, cz + half, 0, 0, 1, half);
                    if (!occupied.Contains(new Vector3I(p.X, p.Y, p.Z - 1))) AddQuad(mesh, cx, cy, cz - half, 0, 0, -1, half);
                }

                return mesh;
            }, ct);
        }

        private static void AddQuad(GridMeshData mesh, float x, float y, float z, int nx, int ny, int nz, float h)
        {
            int idx = mesh.Positions.Count;
            if (nx != 0)
            {
                float s = nx > 0 ? 1f : -1f;
                mesh.Positions.Add(new MeshPoint3(x, y - h, z - h));
                mesh.Positions.Add(new MeshPoint3(x, y + h, z - h * s));
                mesh.Positions.Add(new MeshPoint3(x, y + h, z + h * s));
                mesh.Positions.Add(new MeshPoint3(x, y - h, z + h));
            }
            else if (ny != 0)
            {
                float s = ny > 0 ? 1f : -1f;
                mesh.Positions.Add(new MeshPoint3(x - h, y, z - h));
                mesh.Positions.Add(new MeshPoint3(x - h * s, y, z + h));
                mesh.Positions.Add(new MeshPoint3(x + h, y, z + h * s));
                mesh.Positions.Add(new MeshPoint3(x + h * s, y, z - h));
            }
            else
            {
                float s = nz > 0 ? 1f : -1f;
                mesh.Positions.Add(new MeshPoint3(x - h, y - h, z));
                mesh.Positions.Add(new MeshPoint3(x + h * s, y - h, z));
                mesh.Positions.Add(new MeshPoint3(x + h * s, y + h, z));
                mesh.Positions.Add(new MeshPoint3(x - h, y + h, z));
            }

            mesh.TriangleIndices.Add(idx);
            mesh.TriangleIndices.Add(idx + 1);
            mesh.TriangleIndices.Add(idx + 2);
            mesh.TriangleIndices.Add(idx);
            mesh.TriangleIndices.Add(idx + 2);
            mesh.TriangleIndices.Add(idx + 3);
            mesh.RenderedFaces++;
        }

        public int RepairGrid(long entityId)
        {
            var grid = FindGrid(entityId);
            if (grid?.CubeBlocks == null) return 0;

            int count = 0;
            foreach (var block in grid.CubeBlocks)
            {
                if (block.IntegrityPercent < 1f || block.BuildPercent < 1f)
                {
                    block.IntegrityPercent = 1f;
                    block.BuildPercent = 1f;
                    count++;
                }
            }

            if (count > 0) IsModified = true;
            return count;
        }

        public bool ResetGridVelocity(long entityId)
        {
            var grid = FindGrid(entityId);
            if (grid == null) return false;

            var prevLin = grid.LinearVelocity;
            var prevAng = grid.AngularVelocity;
            grid.LinearVelocity = Vector3.Zero;
            grid.AngularVelocity = Vector3.Zero;
            _undoManager.Execute(new DelegateUndoAction(
                $"Reset velocity of {grid.DisplayName}",
                () => { grid.LinearVelocity = Vector3.Zero; grid.AngularVelocity = Vector3.Zero; },
                () => { grid.LinearVelocity = prevLin; grid.AngularVelocity = prevAng; }));
            IsModified = true;
            return true;
        }

        public int DeleteEntities(IEnumerable<long> entityIds)
        {
            if (_sector?.SectorObjects == null || entityIds == null) return 0;

            var idSet = new HashSet<long>(entityIds);
            var removed = _sector.SectorObjects.Where(e => idSet.Contains(e.EntityId)).ToList();
            if (removed.Count == 0) return 0;

            foreach (var e in removed)
                _sector.SectorObjects.Remove(e);

            _undoManager.Execute(new DelegateUndoAction(
                $"Delete {removed.Count} entity(s)",
                () => { foreach (var e in removed) _sector.SectorObjects.Remove(e); },
                () => { foreach (var e in removed) _sector.SectorObjects.Add(e); }));

            IsModified = true;
            return removed.Count;
        }

        public bool Undo()
        {
            if (!_undoManager.Undo()) return false;
            IsModified = true;
            return true;
        }

        public bool Redo()
        {
            if (!_undoManager.Redo()) return false;
            IsModified = true;
            return true;
        }

        public Task<List<BlueprintEntry>> ScanBlueprintsAsync(CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                SeKernelHost.Initialize();
                try { SeKernelHost.LoadDefinitions(); } catch { }
                ct.ThrowIfCancellationRequested();
                var bpRoot = Path.Combine(SeKernelHost.UserDataPath, "Blueprints");
                return BlueprintLibraryService.ScanBlueprints(bpRoot);
            }, ct);
        }

        public int ImportBlueprintNearPlayer(string bpFilePath, double offsetZ = -50)
        {
            return ImportBlueprint(bpFilePath, PlayerPosition + new Vector3D(0, 0, offsetZ));
        }

        public int ImportBlueprint(string bpFilePath, Vector3D position)
        {
            if (!IsWorldLoaded || string.IsNullOrWhiteSpace(bpFilePath)) return 0;

            var grids = BlueprintLibraryService.CloneGridsAtPosition(bpFilePath, position);
            if (grids.Count == 0) return 0;

            _sector.SectorObjects.AddRange(grids);
            _undoManager.Execute(new DelegateUndoAction(
                $"Import blueprint ({grids.Count} grid(s))",
                () => { foreach (var g in grids) _sector.SectorObjects.Add(g); },
                () => { foreach (var g in grids) _sector.SectorObjects.Remove(g); }));

            IsModified = true;
            return grids.Count;
        }

        public MyObjectBuilder_CubeGrid FindGrid(long entityId)
        {
            return _sector?.SectorObjects?.OfType<MyObjectBuilder_CubeGrid>().FirstOrDefault(g => g.EntityId == entityId);
        }
    }
}
