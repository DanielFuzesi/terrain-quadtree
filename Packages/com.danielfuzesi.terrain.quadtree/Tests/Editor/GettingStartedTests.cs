using System;
using System.IO;
using System.Linq;
using System.Reflection;
using DanielFuzesi.Terrain.Quadtree.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace DanielFuzesi.Terrain.Quadtree.Tests
{
    public class GettingStartedTests
    {
        private const string UrlPattern =
            @"^https://github\.com/DanielFuzesi/terrain-(quadtree|worldgen|material)\.git\?path=/Packages/com\.danielfuzesi\.terrain\.\1#v\d+\.\d+\.\d+$";

        [Serializable]
        private class PackageManifest
        {
            public SampleEntry[] samples;
        }

        [Serializable]
        private class SampleEntry
        {
            public string displayName;
            public string path;
        }

        private static PackageInfo Package => PackageInfo.FindForAssembly(typeof(QuadtreeGettingStartedWindow).Assembly);

        [Test]
        public void ViewBuildsWithTitleSummaryAndButtons()
        {
            VisualElement view = QuadtreeGettingStartedWindow.CreateView();
            Assert.IsNotNull(view);
            Assert.AreEqual(Package.displayName, view.Q<Label>("gs-title").text);
            Assert.IsNotEmpty(view.Q<Label>("gs-summary").text);
            Assert.IsNotNull(view.Q<Button>("open-demo"));
            Assert.IsNotNull(view.Q<Button>("open-readme"));
            Assert.AreEqual(view.Query<TextField>("git-url").ToList().Count, view.Query<Button>("copy-url").ToList().Count);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void GitUrlsPointAtReleaseTags()
        {
            VisualElement view = QuadtreeGettingStartedWindow.CreateView();
            var rows = view.Query<VisualElement>("gs-dep-row").ToList();
            CollectionAssert.AreEqual(new[] { "com.danielfuzesi.terrain.quadtree" }, rows.Select(r => (string)r.userData).ToArray());
            foreach (VisualElement row in rows)
            {
                string url = row.Q<TextField>("git-url").value;
                StringAssert.IsMatch(UrlPattern, url);
                if ((string)row.userData == QuadtreeGettingStartedWindow.PackageName)
                    StringAssert.EndsWith("#v" + Package.version, url);
            }
        }

        [Test]
        public void MenuItemOpensTheWindow()
        {
            MenuItem item = typeof(QuadtreeGettingStartedWindow).GetMethod("Open").GetCustomAttribute<MenuItem>();
            Assert.IsNotNull(item);
            Assert.AreEqual(QuadtreeGettingStartedWindow.MenuPath, item.menuItem);
            Assert.AreEqual("Window/Terrain/Quadtree/Getting Started", QuadtreeGettingStartedWindow.MenuPath);
        }

        [Test]
        public void OpensOnceOnlyOutsideBatchMode()
        {
            Assert.IsFalse(QuadtreeGettingStartedWindow.ShouldOpenOnLoad(true, null));
            Assert.IsTrue(QuadtreeGettingStartedWindow.ShouldOpenOnLoad(false, null));
            Assert.IsTrue(QuadtreeGettingStartedWindow.ShouldOpenOnLoad(false, ""));
            Assert.IsFalse(QuadtreeGettingStartedWindow.ShouldOpenOnLoad(false, "1"));
        }

        [Test]
        public void ReadmeUrlIsTheDocumentationUrl()
        {
            Assert.AreEqual(Package.documentationUrl, QuadtreeGettingStartedWindow.ReadmeUrl);
        }

        [Test]
        public void DemoSampleHasOneScene()
        {
            string root = Package.resolvedPath;
            var manifest = JsonUtility.FromJson<PackageManifest>(File.ReadAllText(Path.Combine(root, "package.json")));
            SampleEntry sample = manifest.samples.FirstOrDefault(s => s.displayName == QuadtreeGettingStartedWindow.SampleName);
            Assert.IsNotNull(sample, QuadtreeGettingStartedWindow.SampleName);
            Assert.AreEqual(1, Directory.GetFiles(root + "/" + sample.path, "*.unity").Length);
        }

        [Test]
        public void TextHasNoDashCharacters()
        {
            VisualElement view = QuadtreeGettingStartedWindow.CreateView();
            foreach (Label label in view.Query<Label>().ToList())
                Assert.IsFalse(HasDash(label.text), label.name + ": " + label.text);
            foreach (TextField field in view.Query<TextField>().ToList())
                Assert.IsFalse(HasDash(field.value), field.name + ": " + field.value);
        }

        [Test]
        public void SetupNamesExist()
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            foreach (string field in new[] { "linearQuadTree", "heightSource", "cullQuadTreeCompute", "collisionCompute", "cam", "instancedMaterial", "sendColliderData", "quadTreeSize", "maxTerrainHeight", "k", "maxLevel", "recenterLOD", "chunkNxNSize", "bufferSizingFactor" })
                Assert.IsNotNull(typeof(LinearQuadTreeManager).GetField(field, flags), field);
            Assert.IsNotNull(typeof(AnalyticHeightSource).GetField("heightsCompute", flags));
            Assert.IsNotNull(Shader.Find("DanielFuzesi/Terrain Quadtree/Leaf Debug"));
            foreach (string name in new[] { "AnalyticHeights", "LinearQuadtreeCompute", "CullQuadtreeCompute", "TerrainCollision" })
            {
                string path = "Packages/com.danielfuzesi.terrain.quadtree/Shaders/QuadTree/" + name + ".compute";
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<ComputeShader>(path), path);
            }
        }

        private static bool HasDash(string text)
        {
            return text != null && text.Any(c => c >= (char)0x2012 && c <= (char)0x2015);
        }
    }
}
