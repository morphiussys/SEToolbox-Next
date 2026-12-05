namespace ToolboxTest
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using SEToolbox.Interop;
    using SEToolbox.Services;
    using VRage;
    using VRage.Game;
    using VRage.ObjectBuilders;
    using VRageMath;

    [TestClass]
    public class BlueprintLibraryTests
    {
        [TestInitialize]
        public void InitTest()
        {
            SpaceEngineersCore.LoadDefinitions();
        }

        [TestMethod, TestCategory("UnitTest")]
        public void ScanBlueprints_And_CloneGridsAtPosition_PreserveSubgridOffsets()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "SEToolbox_BPTest_" + Guid.NewGuid().ToString("N"));
            string bpDir = Path.Combine(tempRoot, "local", "TwinShip");
            Directory.CreateDirectory(bpDir);

            try
            {
                var defs = new MyObjectBuilder_Definitions
                {
                    ShipBlueprints = new[]
                    {
                        new MyObjectBuilder_ShipBlueprintDefinition
                        {
                            Id = new SerializableDefinitionId(typeof(MyObjectBuilder_ShipBlueprintDefinition), "TwinShip"),
                            CubeGrids = new[]
                            {
                                new MyObjectBuilder_CubeGrid
                                {
                                    EntityId = 100,
                                    PositionAndOrientation = new MyPositionAndOrientation(new Vector3D(10, 20, 30), Vector3.Forward, Vector3.Up),
                                    CubeBlocks = new List<MyObjectBuilder_CubeBlock> { new MyObjectBuilder_CubeBlock { EntityId = 101 } },
                                },
                                new MyObjectBuilder_CubeGrid
                                {
                                    EntityId = 200,
                                    PositionAndOrientation = new MyPositionAndOrientation(new Vector3D(15, 20, 30), Vector3.Forward, Vector3.Up),
                                    CubeBlocks = new List<MyObjectBuilder_CubeBlock> { new MyObjectBuilder_CubeBlock { EntityId = 201 } },
                                },
                            },
                        },
                    },
                };

                string bpFile = Path.Combine(bpDir, "bp.sbc");
                SpaceEngineersApi.WriteSpaceEngineersFile(defs, bpFile);

                var scanned = BlueprintLibraryService.ScanBlueprints(tempRoot);
                Assert.AreEqual(1, scanned.Count);
                Assert.AreEqual("TwinShip", scanned[0].Name);
                Assert.AreEqual(2, scanned[0].GridCount);
                Assert.AreEqual(2, scanned[0].BlockCount);

                var cloned = BlueprintLibraryService.CloneGridsAtPosition(bpFile, new Vector3D(1000, 2000, 3000));
                Assert.AreEqual(2, cloned.Count);
                Assert.AreNotEqual(100L, cloned[0].EntityId);
                Assert.AreEqual(1000.0, cloned[0].PositionAndOrientation.Value.Position.X, 1e-4);
                Assert.AreEqual(1005.0, cloned[1].PositionAndOrientation.Value.Position.X, 1e-4);
            }
            finally
            {
                if (Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, true);
            }
        }
    }
}
