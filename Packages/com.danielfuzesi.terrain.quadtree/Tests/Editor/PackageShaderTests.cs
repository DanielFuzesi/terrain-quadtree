using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DanielFuzesi.Terrain.Quadtree.Tests
{
    public class PackageShaderTests
    {
        private static readonly string[] PackageFolder = { "Packages/com.danielfuzesi.terrain.quadtree" };

        [Test]
        public void PackageShadersCompileClean()
        {
            int checkedCount = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Shader", PackageFolder))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                Assert.IsNotNull(shader, path);
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader), path + " has errors");
                Assert.AreEqual(0, ShaderUtil.GetShaderMessageCount(shader), path + " has messages");
                checkedCount++;
            }
            foreach (string guid in AssetDatabase.FindAssets("t:ComputeShader", PackageFolder))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(path);
                Assert.IsNotNull(compute, path);
                Assert.AreEqual(0, ShaderUtil.GetComputeShaderMessageCount(compute), path + " has messages");
                checkedCount++;
            }
            Assert.Greater(checkedCount, 0, "No package shaders found.");
        }
    }
}
