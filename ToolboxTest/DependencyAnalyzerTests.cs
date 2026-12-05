namespace ToolboxTest
{
    using System.Collections.Generic;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using Sandbox.Common.ObjectBuilders;
    using SEToolbox.Interop;
    using SEToolbox.Services;
    using VRage.Game;

    [TestClass]
    public class DependencyAnalyzerTests
    {
        [TestInitialize]
        public void InitTest()
        {
            SpaceEngineersCore.LoadDefinitions();
        }

        [TestMethod, TestCategory("UnitTest")]
        public void Analyze_DetectsMissingDefinitionsAndStripsThem()
        {
            var grid = new MyObjectBuilder_CubeGrid
            {
                EntityId = 1001,
                GridSizeEnum = MyCubeSize.Large,
                CubeBlocks = new List<MyObjectBuilder_CubeBlock>
                {
                    new MyObjectBuilder_CubeBlock { EntityId = 1, SubtypeName = "LargeBlockArmorBlock", SkinSubtypeId = "CarbonFiber_Armor" },
                    new MyObjectBuilder_CubeBlock { EntityId = 2, SubtypeName = "NonExistentModdedBlock_XYZ_999" },
                },
            };

            var report = DependencyAnalyzer.Analyze(new[] { grid });
            Assert.AreEqual(1, report.TotalGridsScanned);
            Assert.AreEqual(2, report.TotalBlocksScanned);
            Assert.AreEqual(1, report.MissingBlockCount);

            int removed = DependencyAnalyzer.StripMissingBlocks(new[] { grid });
            Assert.AreEqual(1, removed);
            Assert.AreEqual(1, grid.CubeBlocks.Count);

            int cleaned = DependencyAnalyzer.ClearDlcSkinsAndDowngradeArmor(new[] { grid });
            Assert.IsTrue(cleaned >= 1);
            Assert.IsNull(grid.CubeBlocks[0].SkinSubtypeId);
        }
    }
}
