namespace ToolboxTest
{
    using System.Collections.Generic;
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using Sandbox.Common.ObjectBuilders;
    using SEToolbox.Interop;
    using SEToolbox.Services;
    using VRage.Game;

    [TestClass]
    public class GridCustomizerTests
    {
        [TestInitialize]
        public void InitTest()
        {
            SpaceEngineersCore.LoadDefinitions();
        }

        [TestMethod, TestCategory("UnitTest")]
        public void ApplySkin_UpdatePbScript_And_ComputePcu_WorkCorrectly()
        {
            var pb = new MyObjectBuilder_MyProgrammableBlock
            {
                EntityId = 10,
                CustomName = "NavPB",
                Program = "void Main() {}",
                Owner = 12345L,
            };
            var armor = new MyObjectBuilder_CubeBlock
            {
                EntityId = 11,
                SubtypeName = "LargeBlockArmorBlock",
                Owner = 12345L,
            };
            var grid = new MyObjectBuilder_CubeGrid
            {
                EntityId = 1,
                DisplayName = "Cruiser",
                GridSizeEnum = MyCubeSize.Large,
                CubeBlocks = new List<MyObjectBuilder_CubeBlock> { pb, armor },
            };

            int skinned = GridCustomizerService.ApplyArmorSkin(new[] { grid }, "CarbonFiber_Armor");
            Assert.AreEqual(2, skinned);
            Assert.AreEqual("CarbonFiber_Armor", armor.SkinSubtypeId);

            var pbs = GridCustomizerService.ExtractProgrammableBlocks(new[] { grid });
            Assert.AreEqual(1, pbs.Count);
            Assert.IsTrue(GridCustomizerService.UpdateProgrammableBlockScript(pbs[0], "void Main(string arg) { Echo(arg); }"));
            Assert.AreEqual("void Main(string arg) { Echo(arg); }", pb.Program);

            var pcu = GridCustomizerService.ComputePcuByOwner(new[] { grid });
            Assert.AreEqual(1, pcu.Count);
            Assert.AreEqual(12345L, pcu[0].OwnerId);
            Assert.AreEqual(2, pcu[0].BlockCount);
            Assert.IsTrue(pcu[0].TotalPcu >= 2);
        }
    }
}
