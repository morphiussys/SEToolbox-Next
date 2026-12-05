namespace SEToolbox.Support
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Sandbox.Common.ObjectBuilders;
    using VRage.Game;
    using VRageMath;

    public sealed class ConstructSummary
    {
        public int GridCount { get; set; }
        public int TotalBlockCount { get; set; }
        public bool HasMechanicalLinks { get; set; }
        public bool HasConnectorOrLandingLinks { get; set; }
    }

    /// <summary>
    /// Builds a mechanical/physical connectivity graph across <see cref="MyObjectBuilder_CubeGrid"/> instances
    /// (rotors, hinges, pistons, suspensions, locked connectors, and locked landing gear) and provides
    /// rigid-body transform and ownership operations across the entire connected construct.
    /// </summary>
    public sealed class ConstructGraph
    {
        private readonly Dictionary<long, MyObjectBuilder_CubeGrid> _gridsById = new Dictionary<long, MyObjectBuilder_CubeGrid>();
        private readonly Dictionary<long, HashSet<long>> _mechanicalAdj = new Dictionary<long, HashSet<long>>();
        private readonly Dictionary<long, HashSet<long>> _physicalAdj = new Dictionary<long, HashSet<long>>();

        private ConstructGraph()
        {
        }

        public static ConstructGraph Build(IEnumerable<MyObjectBuilder_CubeGrid> grids)
        {
            var graph = new ConstructGraph();
            if (grids == null)
                return graph;

            var blockToGrid = new Dictionary<long, long>();
            var gridList = grids.Where(g => g != null && g.EntityId != 0).ToList();

            foreach (var grid in gridList)
            {
                graph._gridsById[grid.EntityId] = grid;
                graph._mechanicalAdj[grid.EntityId] = new HashSet<long>();
                graph._physicalAdj[grid.EntityId] = new HashSet<long>();

                if (grid.CubeBlocks == null)
                    continue;

                foreach (var block in grid.CubeBlocks)
                {
                    if (block != null && block.EntityId != 0)
                        blockToGrid[block.EntityId] = grid.EntityId;
                }
            }

            foreach (var grid in gridList)
            {
                if (grid.CubeBlocks == null)
                    continue;

                foreach (var block in grid.CubeBlocks)
                {
                    if (block == null)
                        continue;

                    if (block is MyObjectBuilder_MechanicalConnectionBlock mech && mech.TopBlockId.HasValue && mech.TopBlockId.Value != 0)
                    {
                        if (blockToGrid.TryGetValue(mech.TopBlockId.Value, out long targetGridId))
                            graph.AddEdge(grid.EntityId, targetGridId, isMechanical: true);
                    }
                    else if (block is MyObjectBuilder_AttachableTopBlockBase top && top.ParentEntityId != 0)
                    {
                        if (blockToGrid.TryGetValue(top.ParentEntityId, out long targetGridId))
                            graph.AddEdge(grid.EntityId, targetGridId, isMechanical: true);
                    }
                    else if (block is MyObjectBuilder_ShipConnector connector && connector.MasterToSlaveTransform != null && connector.ConnectedEntityId != 0)
                    {
                        if (blockToGrid.TryGetValue(connector.ConnectedEntityId, out long targetGridId))
                            graph.AddEdge(grid.EntityId, targetGridId, isMechanical: false);
                    }
                    else if (block is MyObjectBuilder_LandingGear gear && gear.IsLocked && gear.AttachedEntityId.HasValue && gear.AttachedEntityId.Value != 0)
                    {
                        long attachedId = gear.AttachedEntityId.Value;
                        if (graph._gridsById.ContainsKey(attachedId))
                            graph.AddEdge(grid.EntityId, attachedId, isMechanical: false);
                        else if (blockToGrid.TryGetValue(attachedId, out long targetGridId))
                            graph.AddEdge(grid.EntityId, targetGridId, isMechanical: false);
                    }
                }
            }

            return graph;
        }

        private void AddEdge(long a, long b, bool isMechanical)
        {
            if (a == 0 || b == 0 || a == b)
                return;

            var target = isMechanical ? _mechanicalAdj : _physicalAdj;
            if (target.TryGetValue(a, out var setA)) setA.Add(b);
            if (target.TryGetValue(b, out var setB)) setB.Add(a);
        }

        public List<MyObjectBuilder_CubeGrid> GetConnectedComponent(long rootGridId, bool includeConnectorsAndLandingGear = true)
        {
            var result = new List<MyObjectBuilder_CubeGrid>();
            if (!_gridsById.ContainsKey(rootGridId))
                return result;

            var visited = new HashSet<long> { rootGridId };
            var queue = new Queue<long>();
            queue.Enqueue(rootGridId);

            while (queue.Count > 0)
            {
                long current = queue.Dequeue();
                result.Add(_gridsById[current]);

                if (_mechanicalAdj.TryGetValue(current, out var mechNeighbors))
                {
                    foreach (long n in mechNeighbors)
                    {
                        if (visited.Add(n))
                            queue.Enqueue(n);
                    }
                }

                if (includeConnectorsAndLandingGear && _physicalAdj.TryGetValue(current, out var physNeighbors))
                {
                    foreach (long n in physNeighbors)
                    {
                        if (visited.Add(n))
                            queue.Enqueue(n);
                    }
                }
            }

            return result;
        }

        public ConstructSummary Summarize(long rootGridId, bool includeConnectorsAndLandingGear = true)
        {
            var component = GetConnectedComponent(rootGridId, includeConnectorsAndLandingGear);
            bool hasMech = false;
            bool hasPhys = false;
            int totalBlocks = 0;

            foreach (var g in component)
            {
                totalBlocks += g.CubeBlocks?.Count ?? 0;
                if (_mechanicalAdj.TryGetValue(g.EntityId, out var m) && m.Count > 0)
                    hasMech = true;
                if (_physicalAdj.TryGetValue(g.EntityId, out var p) && p.Count > 0)
                    hasPhys = true;
            }

            return new ConstructSummary
            {
                GridCount = component.Count,
                TotalBlockCount = totalBlocks,
                HasMechanicalLinks = hasMech,
                HasConnectorOrLandingLinks = hasPhys,
            };
        }

        /// <summary>
        /// Rigidly rotates all grids in a construct around <paramref name="pivot"/> using <paramref name="rotation"/>,
        /// updating both each grid's world Position and its Forward/Up orientation vectors.
        /// </summary>
        public static void RotateConstructAroundPivot(IList<MyObjectBuilder_CubeGrid> grids, Vector3D pivot, Quaternion rotation)
        {
            if (grids == null || grids.Count == 0)
                return;

            var q = Quaternion.Normalize(rotation);
            var rotMat = MatrixD.CreateFromQuaternion(new QuaternionD(q.X, q.Y, q.Z, q.W));

            foreach (var grid in grids)
            {
                if (grid?.PositionAndOrientation == null)
                    continue;

                var po = grid.PositionAndOrientation.Value;
                var pos = new Vector3D(po.Position.X, po.Position.Y, po.Position.Z);
                var offset = pos - pivot;
                var rotatedPos = pivot + Vector3D.TransformNormal(offset, rotMat);

                var fwd = Vector3.Normalize(Vector3.Transform(new Vector3(po.Forward.X, po.Forward.Y, po.Forward.Z), q));
                var up = Vector3.Normalize(Vector3.Transform(new Vector3(po.Up.X, po.Up.Y, po.Up.Z), q));

                po.Position = rotatedPos;
                po.Forward = fwd;
                po.Up = up;
                grid.PositionAndOrientation = po;
            }
        }

        public static void TranslateConstruct(IList<MyObjectBuilder_CubeGrid> grids, Vector3D delta)
        {
            if (grids == null || grids.Count == 0)
                return;

            foreach (var grid in grids)
            {
                if (grid?.PositionAndOrientation == null)
                    continue;

                var po = grid.PositionAndOrientation.Value;
                po.Position = new Vector3D(po.Position.X + delta.X, po.Position.Y + delta.Y, po.Position.Z + delta.Z);
                grid.PositionAndOrientation = po;
            }
        }

        public static int SetConstructOwner(IList<MyObjectBuilder_CubeGrid> grids, long ownerId, MyOwnershipShareModeEnum shareMode)
        {
            if (grids == null || grids.Count == 0)
                return 0;

            int updated = 0;
            foreach (var grid in grids)
            {
                if (grid?.CubeBlocks == null)
                    continue;

                foreach (var block in grid.CubeBlocks)
                {
                    if (block == null)
                        continue;

                    if (block.Owner != 0 || block is MyObjectBuilder_TerminalBlock)
                    {
                        block.Owner = ownerId;
                        block.ShareMode = shareMode;
                        updated++;
                    }
                }
            }
            return updated;
        }
    }
}
