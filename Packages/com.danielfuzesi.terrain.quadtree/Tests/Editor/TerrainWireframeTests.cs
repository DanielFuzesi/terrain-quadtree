using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace DanielFuzesi.Terrain.Quadtree.Tests
{
    public class TerrainWireframeTests
    {
        private const string WireframePath = "Packages/com.danielfuzesi.terrain.quadtree/Shaders/QuadTree/TerrainLeafWireframe.shader";
        private const string LeafDebugPath = "Packages/com.danielfuzesi.terrain.quadtree/Shaders/QuadTree/TerrainLeafDebug.shader";

        private static readonly ShaderType[] TessellatedStages = { ShaderType.Vertex, ShaderType.Hull, ShaderType.Domain, ShaderType.Fragment };

        private static void AssertCompiles(Shader shader, ShaderType[] stages)
        {
            ShaderData.Pass pass = ShaderUtil.GetShaderData(shader).GetSerializedSubshader(0).GetPass(0);
            foreach (ShaderType stage in stages)
            {
                ShaderData.VariantCompileInfo info = pass.CompileVariant(stage, new string[0], ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64);
                string messages = "";
                foreach (ShaderMessage m in info.Messages) messages += m.message + " (line " + m.line + "); ";
                Assert.IsTrue(info.Success, shader.name + " " + stage + ": " + messages);
                Assert.Greater(info.ShaderData.Length, 0, shader.name + " " + stage + " produced no bytecode");
            }
        }

        // Keywords the shader declares itself; Unity adds its built-in stereo keywords to every pass.
        private static int UserKeywordCount(Shader shader)
        {
            int count = 0;
            foreach (LocalKeyword keyword in ShaderUtil.GetPassKeywords(shader, new PassIdentifier(0, 0)))
                if (keyword.type == ShaderKeywordType.UserDefined) count++;
            return count;
        }

        [Test]
        public void WireframeCompilesForDirect3D11WithAGeometryStage()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(WireframePath);
            Assert.IsNotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
            AssertCompiles(shader, new[] { ShaderType.Vertex, ShaderType.Hull, ShaderType.Domain, ShaderType.Geometry, ShaderType.Fragment });
        }

        [Test]
        public void WireframeHasASingleVariant()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(WireframePath);
            Assert.AreEqual(0, UserKeywordCount(shader), "the wireframe is switched by drawing it or not, never by a keyword");
            Assert.AreEqual(1, shader.passCount);
        }

        [Test]
        public void LeafDebugShaderKeepsItsVariants()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(LeafDebugPath);
            Assert.AreEqual(0, UserKeywordCount(shader));
            Assert.AreEqual(1, shader.passCount);
            AssertCompiles(shader, TessellatedStages);
        }

        [Test]
        public void ComponentFindsItsShaderAndClampsOpacity()
        {
            var go = new GameObject("Wireframe Test");
            try
            {
                var wire = go.AddComponent<TerrainWireframe>();
                Assert.AreEqual(WireframePath, AssetDatabase.GetAssetPath(new SerializedObject(wire).FindProperty("shader").objectReferenceValue));
                wire.Opacity = 2f;
                Assert.AreEqual(1f, wire.Opacity);
                wire.Opacity = -1f;
                Assert.AreEqual(0f, wire.Opacity);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void LodTintClampsAndSetsTheGlobal()
        {
            try
            {
                TerrainLodTint.Amount = 0.25f;
                Assert.AreEqual(0.25f, Shader.GetGlobalFloat("_TerrainLeafLodTint"));
                TerrainLodTint.Amount = 3f;
                Assert.AreEqual(1f, TerrainLodTint.Amount);
            }
            finally
            {
                TerrainLodTint.Amount = 0f;
            }
        }
    }
}
