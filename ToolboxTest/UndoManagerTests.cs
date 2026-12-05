namespace ToolboxTest
{
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using SEToolbox.Support;

    [TestClass]
    public class UndoManagerTests
    {
        [TestMethod, TestCategory("UnitTest")]
        public void Execute_Undo_Redo_And_MaxHistory_BehaveCorrectly()
        {
            var mgr = new UndoManager(maxHistory: 2);
            int value = 0;

            mgr.Execute(new DelegateUndoAction("Add 1", () => value += 1, () => value -= 1));
            mgr.Execute(new DelegateUndoAction("Add 2", () => value += 2, () => value -= 2));
            mgr.Execute(new DelegateUndoAction("Add 4", () => value += 4, () => value -= 4));

            Assert.AreEqual(7, value);
            Assert.AreEqual(2, mgr.UndoCount); // Bounded to 2

            Assert.IsTrue(mgr.Undo());
            Assert.AreEqual(3, value);
            Assert.IsTrue(mgr.CanRedo);

            Assert.IsTrue(mgr.Redo());
            Assert.AreEqual(7, value);

            // New execute clears redo stack
            Assert.IsTrue(mgr.Undo());
            mgr.Execute(new DelegateUndoAction("Add 10", () => value += 10, () => value -= 10));
            Assert.IsFalse(mgr.CanRedo);
            Assert.AreEqual(13, value);
        }
    }
}
