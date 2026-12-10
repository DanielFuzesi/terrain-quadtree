using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DanielFuzesi.Terrain.Quadtree.Editor
{
    /// <summary>
    /// Deterministic edit-mode regression harness for the GPU terrain collision snapshot.
    /// Run from Tools/Terrain/Run Collision Validation. It creates and destroys all test objects.
    /// </summary>
    public static class TerrainCollisionValidation
    {
        private const string ComputeShaderPath = "Packages/com.danielfuzesi.terrain.quadtree/Shaders/QuadTree/TerrainCollision.compute";
        private const string ReportPath = "Logs/TerrainCollisionValidation.json";
        private const double WaitTimeoutSeconds = 30d;

        private static readonly List<string> Results = new();
        private static readonly Stack<IEnumerator> RoutineStack = new();
        private static GameObject testRoot;
        private static GpuTerrainColliderManager manager;
        private static ComputeShader computeClone;
        private static ComputeBuffer nodes;
        private static ComputeBuffer counters;
        private static Texture2DArray sourcePixels;
        private static RenderTexture heightTexture;
        private static Transform target;
        private static bool running;
        private static bool exitWhenFinished;
        private static double deadline;

        /// <summary>True while a validation run is in progress.</summary>
        public static bool IsRunning => running;

        /// <summary>Status of the last finished run: PASS, FAIL or SKIP.</summary>
        public static string LastStatus { get; private set; }

        // Invoke without -quit: the asynchronous readback checks exit when finished.
        public static void RunBatch()
        {
            exitWhenFinished = Application.isBatchMode;
            Run();
        }

        [MenuItem("Tools/Terrain/Run Collision Validation")]
        public static void Run()
        {
            if (running)
            {
                Debug.LogWarning("Terrain collision validation is already running.");
                return;
            }

            Results.Clear();
            RoutineStack.Clear();
            if (Application.isPlaying)
            {
                Finish("FAIL", new InvalidOperationException("Run this harness in Edit mode; it does not enter Play mode."));
                return;
            }
            if (!SystemInfo.supportsComputeShaders || !SystemInfo.supportsAsyncGPUReadback)
            {
                Finish("SKIP", new NotSupportedException("The active graphics device lacks compute shader or asynchronous readback support."));
                return;
            }
            if (GpuTerrainColliderManager.Instance != null)
            {
                Finish("FAIL", new InvalidOperationException("A GPU terrain collision manager is already active. Run the harness with no live collision manager."));
                return;
            }

            try
            {
                CreateFixture();
                RoutineStack.Push(ValidateSnapshotAndCache());
                deadline = EditorApplication.timeSinceStartup + WaitTimeoutSeconds;
                running = true;
                EditorApplication.update += Tick;
                Debug.Log("Terrain collision validation started. Results will be written to " + ReportPath);
            }
            catch (Exception exception)
            {
                Finish("FAIL", exception);
            }
        }

        private static void CreateFixture()
        {
            ComputeShader sourceCompute = AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputeShaderPath);
            if (sourceCompute == null) throw new FileNotFoundException("Could not load " + ComputeShaderPath);
            computeClone = UnityEngine.Object.Instantiate(sourceCompute);
            computeClone.name = "Terrain Collision Validation Compute Clone";

            testRoot = new GameObject("Terrain Collision Validation (Temporary)")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            GameObject targetObject = new("Terrain Collision Validation Target")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            targetObject.transform.SetParent(testRoot.transform, false);
            targetObject.transform.position = new Vector3(8f, 0f, 8f);
            target = targetObject.transform;

            manager = testRoot.AddComponent<GpuTerrainColliderManager>();
            manager.Target = target;
            manager.Configure(computeClone, 2, 100f, 1, 0);
            if (manager.EffectiveSnapshotCapacity < 1)
                throw new InvalidOperationException("The collision manager allocated no snapshot capacity.");

            int keyStride = System.Runtime.InteropServices.Marshal.SizeOf<MortonKeyDecoder.QuadTreeKey>();
            nodes = new ComputeBuffer(1, keyStride, ComputeBufferType.Structured);
            counters = new ComputeBuffer(3, sizeof(uint), ComputeBufferType.Structured);
            nodes.SetData(new[]
            {
                new MortonKeyDecoder.QuadTreeKey
                {
                    morton = 0,
                    level = 0,
                    gen = 1,
                    ws_position = Unity.Mathematics.float2.zero,
                    index = 0
                }
            });
            counters.SetData(new uint[] { 0, 1, 0 });

            if (!SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat) ||
                !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat))
                throw new NotSupportedException("The active graphics device does not support the floating-point test texture format.");

            sourcePixels = new Texture2DArray(2, 2, 1, TextureFormat.RGBAFloat, false, true)
            {
                name = "Terrain Collision Validation Synthetic Heights",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            heightTexture = new RenderTexture(2, 2, 0, RenderTextureFormat.ARGBFloat)
            {
                name = "Terrain Collision Validation Height Array",
                dimension = TextureDimension.Tex2DArray,
                volumeDepth = 1,
                enableRandomWrite = true,
                useMipMap = false,
                autoGenerateMips = false,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            if (!heightTexture.Create())
                throw new InvalidOperationException("Could not create the synthetic ARGBFloat height texture array.");

            WriteSourceHeight(0.25f);
        }

        private static IEnumerator ValidateSnapshotAndCache()
        {
            Vector3 flatCenter = new(8f, 0f, 8f);
            ResetCaptureSchedule();
            manager.CaptureIfDue(nodes, counters, heightTexture, Vector2.zero, 16, 1);

            // The shader has already packed heights into its snapshot buffer. Reuse the source
            // texture immediately; the outstanding async readback must still return the old data.
            WriteSourceHeight(0.75f);

            yield return WaitFor(() => manager.ColliderCooks >= 1 && manager.IsReadyAt(flatCenter, 1f),
                "initial synthetic snapshot and collider cook");

            Assert(manager.HeightReadbackBytes == 4L * sizeof(float),
                "one 2x2 scalar height tile was read back (16 bytes)");
            Assert(manager.ColliderCooks == 1, "the initial snapshot cooked exactly one mesh collider");
            Assert(manager.IsReadyAt(flatCenter, 1f), "the collider covers the target and its one-unit margin");
            Assert(!manager.IsReadyAt(new Vector3(100f, 0f, 100f), 1f), "positions outside the tile report not ready");
            AssertRaycastHeight(flatCenter, 25f, 0.99f,
                "the immutable first snapshot keeps the original 0.25 height after source overwrite");

            long heightBytesBeforeCacheHit = manager.HeightReadbackBytes;
            int cooksBeforeCacheHit = manager.ColliderCooks;
            int cacheHitsBefore = manager.CacheHits;
            ResetCaptureSchedule();
            manager.CaptureIfDue(nodes, counters, heightTexture, Vector2.zero, 16, 2);
            yield return WaitFor(() => manager.CacheHits > cacheHitsBefore && !manager.IsReadbackPending,
                "metadata-only cache hit");

            Assert(manager.HeightReadbackBytes == heightBytesBeforeCacheHit,
                "a cached tile adds no height readback bytes");
            Assert(manager.ColliderCooks == cooksBeforeCacheHit, "a cached tile adds no collider cook");
            AssertRaycastHeight(flatCenter, 25f, 0.99f,
                "the cached collider remains unchanged after the source texture was overwritten");

            // Replace the leaf with a distinct tile whose four known samples form a plane.
            // This checks height scaling, vertex ordering, and upward-facing triangle winding.
            nodes.SetData(new[]
            {
                new MortonKeyDecoder.QuadTreeKey
                {
                    morton = 0,
                    level = 1,
                    gen = 1,
                    ws_position = Unity.Mathematics.float2.zero,
                    index = 0
                }
            });
            counters.SetData(new uint[] { 0, 1, 0 });
            Vector3 slopeCenter = new(4f, 0f, 12f);
            target.position = slopeCenter;
            WriteSlopedSource();
            long bytesBeforeSlope = manager.HeightReadbackBytes;
            int cooksBeforeSlope = manager.ColliderCooks;
            ResetCaptureSchedule();
            manager.CaptureIfDue(nodes, counters, heightTexture, Vector2.zero, 16, 3);
            yield return WaitFor(() => manager.ColliderCooks > cooksBeforeSlope && manager.IsReadyAt(slopeCenter, 1f),
                "sloped synthetic snapshot and collider cook");

            Assert(manager.HeightReadbackBytes == bytesBeforeSlope + 4L * sizeof(float),
                "the distinct sloped tile reads back only its four scalar samples");
            AssertRaycastHeight(slopeCenter, 25f, 0.3f,
                "the sloped snapshot maps its center to Y=25 with an upward-facing normal");
            RaycastHit slopeHit = RaycastGeneratedCollider(slopeCenter);
            Assert(slopeHit.normal.x < 0f && slopeHit.normal.z < 0f,
                "the sloped collider normal follows increasing X/Z heights with upward winding");

            // Edit mode does not reliably invoke non-ExecuteAlways callbacks when enabled is
            // toggled, so invoke the lifecycle methods directly. Re-enable must restore buffers
            // and accept fresh heights without an extra Configure call.
            target.position = new Vector3(8f, 0f, 8f);
            nodes.SetData(new[]
            {
                new MortonKeyDecoder.QuadTreeKey
                {
                    morton = 0,
                    level = 0,
                    gen = 1,
                    ws_position = Unity.Mathematics.float2.zero,
                    index = 0
                }
            });
            counters.SetData(new uint[] { 0, 1, 0 });
            WriteSourceHeight(0.75f);
            long bytesBeforeReenable = manager.HeightReadbackBytes;
            int cooksBeforeReenable = manager.ColliderCooks;
            InvokeLifecycleCallback("OnDisable");
            InvokeLifecycleCallback("OnEnable");
            Assert(GpuTerrainColliderManager.Instance == manager,
                "standalone re-enable restores the collision manager singleton");
            manager.Target = target;
            ResetCaptureSchedule();
            manager.CaptureIfDue(nodes, counters, heightTexture, Vector2.zero, 16, 4);
            yield return WaitFor(() => manager.ColliderCooks > cooksBeforeReenable &&
                                      manager.IsReadyAt(flatCenter, 1f),
                "fresh snapshot after standalone disable/enable without Configure");

            Assert(manager.HeightReadbackBytes == bytesBeforeReenable + 4L * sizeof(float),
                "re-enable reads fresh scalar heights without a separate Configure call");
            AssertRaycastHeight(flatCenter, 75f, 0.99f,
                "the re-enabled collider reflects the refreshed 0.75 source height");

            // Shut down immediately after dispatch while metadata readback is still pending.
            nodes.SetData(new[]
            {
                new MortonKeyDecoder.QuadTreeKey
                {
                    morton = 1,
                    level = 1,
                    gen = 1,
                    ws_position = Unity.Mathematics.float2.zero,
                    index = 0
                }
            });
            counters.SetData(new uint[] { 0, 1, 0 });
            target.position = new Vector3(12f, 0f, 12f);
            ResetCaptureSchedule();
            manager.CaptureIfDue(nodes, counters, heightTexture, Vector2.zero, 16, 5);
            Assert(GetOutstandingRequests() > 0, "capture owns an outstanding GPU readback before shutdown");
            int readbackErrorsBeforeShutdown = manager.ReadbackErrors;
            manager.ShutdownFromTerrain();
            Assert(!manager.IsReadyAt(target.position, 1f), "shutdown removes active collider coverage");

            yield return WaitFor(() => GetOutstandingRequests() == 0 && GetSnapshotMetadataBuffer() == null,
                "outstanding snapshot readback drain and resource release after shutdown");
            Assert(manager.ReadbackErrors == readbackErrorsBeforeShutdown,
                "shutdown drains the pending request without a readback error");
        }

        private static IEnumerator WaitFor(Func<bool> condition, string operation)
        {
            while (EditorApplication.timeSinceStartup < deadline)
            {
                if (condition()) yield break;
                yield return null;
            }
            throw new TimeoutException("Timed out waiting for " + operation + " after " + WaitTimeoutSeconds + " seconds.");
        }

        private static void Tick()
        {
            if (!running) return;
            try
            {
                EditorApplication.QueuePlayerLoopUpdate();
                if (manager != null && manager.enabled)
                    InvokeLifecycleCallback("Update");
                if (EditorApplication.timeSinceStartup >= deadline)
                    throw new TimeoutException("Terrain collision validation exceeded " + WaitTimeoutSeconds + " seconds.");

                while (RoutineStack.Count > 0)
                {
                    IEnumerator current = RoutineStack.Peek();
                    if (!current.MoveNext())
                    {
                        (current as IDisposable)?.Dispose();
                        RoutineStack.Pop();
                        continue;
                    }
                    if (current.Current is IEnumerator nested)
                    {
                        RoutineStack.Push(nested);
                        continue;
                    }
                    return;
                }

                Finish("PASS", null);
            }
            catch (Exception exception)
            {
                Finish("FAIL", exception);
            }
        }

        private static void ResetCaptureSchedule()
        {
            FieldInfo field = typeof(GpuTerrainColliderManager).GetField("nextSnapshotTime",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null) throw new MissingFieldException(typeof(GpuTerrainColliderManager).FullName, "nextSnapshotTime");
            field.SetValue(manager, 0d);
        }

        private static void InvokeLifecycleCallback(string methodName)
        {
            MethodInfo method = typeof(GpuTerrainColliderManager).GetMethod(methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (method == null) throw new MissingMethodException(typeof(GpuTerrainColliderManager).FullName, methodName);
            method.Invoke(manager, null);
        }

        private static void WriteSourceHeight(float normalizedHeight)
        {
            Color value = new(0f, 0f, 1f, normalizedHeight);
            sourcePixels.SetPixels(new[] { value, value, value, value }, 0, 0);
            sourcePixels.Apply(false, false);
            Graphics.CopyTexture(sourcePixels, 0, 0, heightTexture, 0, 0);
        }

        private static void WriteSlopedSource()
        {
            sourcePixels.SetPixels(new[]
            {
                new Color(0f, 0f, 1f, 0.1f),
                new Color(0f, 0f, 1f, 0.3f),
                new Color(0f, 0f, 1f, 0.2f),
                new Color(0f, 0f, 1f, 0.4f)
            }, 0, 0);
            sourcePixels.Apply(false, false);
            Graphics.CopyTexture(sourcePixels, 0, 0, heightTexture, 0, 0);
        }

        private static void AssertRaycastHeight(Vector3 position, float expectedHeight,
            float minimumNormalY, string message)
        {
            RaycastHit hit = RaycastGeneratedCollider(position);
            Assert(hit.collider != null, message + " (raycast hit generated terrain collider)");
            if (hit.collider == null) return;
            Assert(Mathf.Abs(hit.point.y - expectedHeight) <= 0.05f,
                message + $" (expected Y={expectedHeight:F2}, got Y={hit.point.y:F2})");
            Assert(hit.normal.y >= minimumNormalY,
                message + $" (expected upward normal, got {hit.normal})");
        }

        private static RaycastHit RaycastGeneratedCollider(Vector3 position)
        {
            Physics.SyncTransforms();
            Vector3 origin = new(position.x, 150f, position.z);
            GameObject root = GetSnapshotWorldRoot();
            if (root == null) return default;
            foreach (RaycastHit hit in Physics.RaycastAll(origin, Vector3.down, 200f,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(root.transform)) return hit;
            }
            return default;
        }

        private static GameObject GetSnapshotWorldRoot() =>
            typeof(GpuTerrainColliderManager).GetField("worldRoot", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(manager) as GameObject;

        private static int GetOutstandingRequests()
        {
            FieldInfo field = typeof(GpuTerrainColliderManager).GetField("outstandingRequests",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null) throw new MissingFieldException(typeof(GpuTerrainColliderManager).FullName, "outstandingRequests");
            return (int)field.GetValue(manager);
        }

        private static object GetSnapshotMetadataBuffer()
        {
            FieldInfo field = typeof(GpuTerrainColliderManager).GetField("snapshotMetadata",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null) throw new MissingFieldException(typeof(GpuTerrainColliderManager).FullName, "snapshotMetadata");
            return field.GetValue(manager);
        }

        private static void Assert(bool condition, string message)
        {
            Results.Add((condition ? "PASS: " : "FAIL: ") + message);
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Finish(string status, Exception exception)
        {
            LastStatus = status;
            if (running)
            {
                EditorApplication.update -= Tick;
                running = false;
            }
            if (exception != null) Results.Add(status + ": " + exception);
            Cleanup();
            WriteReport(status);
            if (status == "PASS") Debug.Log("Terrain collision validation passed. Report: " + ReportPath);
            else if (status == "SKIP") Debug.LogWarning("Terrain collision validation skipped. Report: " + ReportPath + "\n" + exception.Message);
            else Debug.LogError("Terrain collision validation failed. Report: " + ReportPath + "\n" + exception);
            if (exitWhenFinished) EditorApplication.Exit(status == "PASS" ? 0 : 1);
        }

        private static void Cleanup()
        {
            if (manager != null)
            {
                manager.ShutdownFromTerrain();
                UnityEngine.Object.DestroyImmediate(testRoot);
            }
            else if (testRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(testRoot);
            }

            if (nodes != null) nodes.Release();
            if (counters != null) counters.Release();
            if (heightTexture != null)
            {
                heightTexture.Release();
                UnityEngine.Object.DestroyImmediate(heightTexture);
            }
            if (sourcePixels != null) UnityEngine.Object.DestroyImmediate(sourcePixels);
            if (computeClone != null) UnityEngine.Object.DestroyImmediate(computeClone);

            manager = null;
            testRoot = null;
            target = null;
            nodes = null;
            counters = null;
            heightTexture = null;
            sourcePixels = null;
            computeClone = null;
            while (RoutineStack.Count > 0)
            {
                (RoutineStack.Pop() as IDisposable)?.Dispose();
            }
        }

        private static void WriteReport(string status)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ReportPath) ?? "Temp");
                StringBuilder json = new();
                json.AppendLine("{");
                json.AppendLine("  \"status\": \"" + EscapeJson(status) + "\",");
                json.AppendLine("  \"unityVersion\": \"" + EscapeJson(Application.unityVersion) + "\",");
                json.AppendLine("  \"graphicsDevice\": \"" + EscapeJson(SystemInfo.graphicsDeviceType.ToString()) + "\",");
                json.AppendLine("  \"timestampUtc\": \"" + DateTime.UtcNow.ToString("O") + "\",");
                json.AppendLine("  \"checks\": [");
                for (int i = 0; i < Results.Count; i++)
                {
                    json.Append("    \"").Append(EscapeJson(Results[i])).Append("\"");
                    json.AppendLine(i + 1 < Results.Count ? "," : "");
                }
                json.AppendLine("  ]");
                json.AppendLine("}");
                File.WriteAllText(ReportPath, json.ToString());
            }
            catch (Exception reportException)
            {
                Debug.LogError("Could not write terrain collision validation report: " + reportException);
            }
        }

        private static string EscapeJson(string value) => value
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\r", "\\r")
            .Replace("\n", "\\n")
            .Replace("\t", "\\t");
    }
}
