using System.Collections;
using DanielFuzesi.Terrain.Quadtree.Editor;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace DanielFuzesi.Terrain.Quadtree.Tests
{
    public class TerrainCollisionValidationTests
    {
        [UnityTest]
        public IEnumerator SnapshotHarnessPasses()
        {
            TerrainCollisionValidation.Run();
            while (TerrainCollisionValidation.IsRunning) yield return null;
            if (TerrainCollisionValidation.LastStatus == "SKIP") Assert.Ignore("The collision harness was skipped on this device.");
            Assert.AreEqual("PASS", TerrainCollisionValidation.LastStatus);
        }
    }
}
