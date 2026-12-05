namespace ToolboxTest
{
    using System;
    using System.Collections.Generic;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using Sandbox.Common.ObjectBuilders;
    using SEToolbox.Support;
    using VRage;
    using VRage.Game;
    using VRageMath;

    [TestClass]
    public class ConstructGraphTests
    {
        private static MyObjectBuilder_CubeGrid MakeGrid(long entityId, Vector3D pos)
        {
            return new MyObjectBuilder_CubeGrid
            {
                EntityId = entityId,
                PositionAndOrientation = new MyPositionAndOrientation
                {
                    Position = pos,
                    Forward = Vector3.Forward,
                    Up = Vector3.Up,
                },
                CubeBlocks = new List<MyObjectBuilder_CubeBlock>(),
            };
        }

        [TestMethod, TestCategory("UnitTest")]
        public void ConstructGraph_TraversesMechanicalConnectorAndLandingGearWithoutDuplicates()
        {
            var g1 = MakeGrid(100, Vector3D.Zero);
            var g2 = MakeGrid(200, new Vector3D(10, 0, 0));
            var g3 = MakeGrid(300, new Vector3D(20, 0, 0));
            var g4 = MakeGrid(400, new Vector3D(50, 0, 0)); // disconnected

            g1.CubeBlocks.Add(new MyObjectBuilder_MotorStator { EntityId = 101, TopBlockId = 201 });
            g2.CubeBlocks.Add(new MyObjectBuilder_MotorRotor { EntityId = 201, ParentEntityId = 101 });
            g2.CubeBlocks.Add(new MyObjectBuilder_ShipConnector
            {
                EntityId = 202,
                ConnectedEntityId = 301,
                MasterToSlaveTransform = new MyPositionAndOrientation(Vector3D.Zero, Vector3.Forward, Vector3.Up),
            });
            g3.CubeBlocks.Add(new MyObjectBuilder_ShipConnector
            {
                EntityId = 301,
                ConnectedEntityId = 202,
                MasterToSlaveTransform = new MyPositionAndOrientation(Vector3D.Zero, Vector3.Forward, Vector3.Up),
            });
            // Landing gear lock back to g1 (cycle)
            g3.CubeBlocks.Add(new MyObjectBuilder_LandingGear
            {
                EntityId = 302,
                IsLocked = true,
                AttachedEntityId = 100,
            });

            var graph = ConstructGraph.Build(new[] { g1, g2, g3, g4 });

            var mechOnly = graph.GetConnectedComponent(100, includeConnectorsAndLandingGear: false);
            Assert.AreEqual(2, mechOnly.Count, "Mechanical-only traversal should include g1 and g2.");

            var full = graph.GetConnectedComponent(100, includeConnectorsAndLandingGear: true);
            Assert.AreEqual(3, full.Count, "Full traversal should include g1, g2, g3 without duplicates and exclude g4.");
        }

        [TestMethod, TestCategory("UnitTest")]
        public void RotateConstructAroundPivot_PreservesRelativeDistanceAndOrientation()
        {
            var g1 = MakeGrid(100, new Vector3D(0, 0, 0));
            var g2 = MakeGrid(200, new Vector3D(10, 0, 0));
            var grids = new[] { g1, g2 };

            var q = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
            ConstructGraph.RotateConstructAroundPivot(grids, Vector3D.Zero, q);

            var p2 = g2.PositionAndOrientation.Value.Position;
            Assert.AreEqual(0.0, p2.X, 1e-4);
            Assert.AreEqual(0.0, p2.Y, 1e-4);
            Assert.AreEqual(-10.0, p2.Z, 1e-4);

            var fwd2 = (Vector3)g2.PositionAndOrientation.Value.Forward;
            Assert.IsTrue(Math.Abs(fwd2.Length() - 1.0f) < 1e-4f);
            Assert.AreEqual(-1.0f, fwd2.X, 1e-4f);
        }

        [TestMethod, TestCategory("UnitTest")]
        public void SetConstructOwner_UpdatesTerminalAndOwnedBlocks()
        {
            var g1 = MakeGrid(100, Vector3D.Zero);
            var g2 = MakeGrid(200, new Vector3D(5, 0, 0));
            g1.CubeBlocks.Add(new MyObjectBuilder_Beacon { EntityId = 101, Owner = 111 });
            g2.CubeBlocks.Add(new MyObjectBuilder_BatteryBlock { EntityId = 201, Owner = 222 });

            int updated = ConstructGraph.SetConstructOwner(new[] { g1, g2 }, 999L, MyOwnershipShareModeEnum.Faction);
            Assert.AreEqual(2, updated);
            Assert.AreEqual(999L, g1.CubeBlocks[0].Owner);
            Assert.AreEqual(999L, g2.CubeBlocks[0].Owner);
            Assert.AreEqual(MyOwnershipShareModeEnum.Faction, g2.CubeBlocks[0].ShareMode);
        }
    }
}
