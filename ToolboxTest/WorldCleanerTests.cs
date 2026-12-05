namespace ToolboxTest
{
    using System.Collections.Generic;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using Sandbox.Common.ObjectBuilders;
    using SEToolbox.Services;
    using VRage;
    using VRage.Game;
    using VRage.ObjectBuilders;
    using VRageMath;

    [TestClass]
    public class WorldCleanerTests
    {
        [TestMethod, TestCategory("UnitTest")]
        public void FindCandidates_And_ApplyCleanup_RespectsRules()
        {
            var debris = new MyObjectBuilder_CubeGrid
            {
                EntityId = 1,
                DisplayName = "Debris",
                PositionAndOrientation = new MyPositionAndOrientation(new Vector3D(100000, 0, 0), Vector3.Forward, Vector3.Up),
                CubeBlocks = new List<MyObjectBuilder_CubeBlock>
                {
                    new MyObjectBuilder_CubeBlock { EntityId = 11 },
                },
            };

            var beaconShip = new MyObjectBuilder_CubeGrid
            {
                EntityId = 2,
                DisplayName = "ProtectedShip",
                PositionAndOrientation = new MyPositionAndOrientation(new Vector3D(500, 0, 0), Vector3.Forward, Vector3.Up),
                CubeBlocks = new List<MyObjectBuilder_CubeBlock>
                {
                    new MyObjectBuilder_Beacon { EntityId = 21 },
                },
            };

            var floating = new MyObjectBuilder_FloatingObject { EntityId = 3, Name = "Ore" };

            var entities = new List<MyObjectBuilder_EntityBase> { debris, beaconShip, floating };
            var rules = new TrashCleanRules
            {
                MinBlockCount = 15,
                RequirePowerOrBeacon = true,
                RemoveFloatingObjects = true,
                MaxDistanceFromPlayersKm = 50.0,
            };

            var candidates = WorldCleanerService.FindCandidates(entities, new[] { Vector3D.Zero }, rules);
            // debris matches (<15 blocks, no power/beacon, >50km), beaconShip matches (<15 blocks), floating matches
            Assert.AreEqual(3, candidates.Count);

            // Deselect beaconShip, purge remaining 2
            candidates[1].Selected = false;
            int removed = WorldCleanerService.ApplyCleanup(entities, candidates);
            Assert.AreEqual(2, removed);
            Assert.AreEqual(1, entities.Count);
            Assert.AreEqual(2, entities[0].EntityId);
        }
    }
}
