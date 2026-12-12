using System.Collections.Generic;
using System.IO;
using SpatialSketch.App;
using SpatialSketch.Core;
using SpatialSketch.Drawing;
using SpatialSketch.UI;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.ARFoundation;

namespace SpatialSketch.Editor
{
    /// <summary>
    /// Builds the scene from code: a minimal XR rig (no controller rig needed — hands only),
    /// passthrough camera, AR session, the sketch app, and a dark studio floor for desktop mode.
    /// Menu: Spatial Sketch > 2. Build Scene
    /// </summary>
    public static class SpatialSketchSceneBuilder
    {
        const string Root = "Assets/SpatialSketch";
        const string MaterialsDir = Root + "/Materials";
        public const string ScenePath = Root + "/Scenes/SpatialSketch.unity";

        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        [MenuItem("Spatial Sketch/2. Build Scene", priority = 2)]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            EditorUtility.DisplayDialog("Spatial Sketch", $"Scene built: {ScenePath}\nPress Play to draw with the mouse.", "OK");
        }

        public static void BuildBatch()
        {
            Build();
            Debug.Log($"[SpatialSketchBuilder] Scene built at {ScenePath}");
        }

        public static void Build()
        {
            Directory.CreateDirectory(MaterialsDir);
            Directory.CreateDirectory(Root + "/Scenes");
            CreateMaterials();
            BuildScene();
            AssetDatabase.SaveAssets();
        }

        // ---------- Materials ----------

        static void CreateMaterials()
        {
            Mats.Clear();
            Lit("Brush", Color.white, 0.65f);
            Lit("Button", Color.white, 0.4f);
            Lit("StudioFloor", new Color(0.16f, 0.17f, 0.2f), 0.3f);
            Unlit("Panel", new Color(0.05f, 0.06f, 0.09f, 0.82f), true);
            Unlit("Cursor", new Color(1f, 1f, 1f, 0.6f), true);
        }

        static Shader Find(string name, string fallback)
        {
            var s = Shader.Find(name);
            return s != null ? s : Shader.Find(fallback);
        }

        static Material Load(string name, Shader shader)
        {
            var path = $"{MaterialsDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = shader;
            return Mats[name] = m;
        }

        static void Lit(string name, Color color, float smoothness)
        {
            var m = Load(name, Find("Universal Render Pipeline/Lit", "Standard"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
        }

        static void Unlit(string name, Color color, bool transparent)
        {
            var m = Load(name, Find("Universal Render Pipeline/Unlit", "Unlit/Color"));
            m.SetColor("_BaseColor", color);
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(m);
        }

        // ---------- Scene ----------

        static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.56f, 0.62f);

            var light = new GameObject("Key Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.0f;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var (origin, camera) = BuildRig();

            new GameObject("AR Session").AddComponent<ARSession>();

            var studio = new GameObject("Desktop Studio (simulated)");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.SetParent(studio.transform, false);
            floor.transform.localScale = new Vector3(1.2f, 1f, 1.2f);
            floor.GetComponent<Renderer>().sharedMaterial = Mats["StudioFloor"];

            var appGo = new GameObject("Spatial Sketch");
            var sketchRoot = new GameObject("Sketch").transform;
            sketchRoot.SetParent(appGo.transform, false);
            var canvas = appGo.AddComponent<SketchCanvas>();
            canvas.Configure(sketchRoot, Mats["Brush"]);
            var drawer = appGo.AddComponent<SketchDrawer>();
            drawer.Configure(canvas, Mats["Cursor"]);
            var palette = appGo.AddComponent<PalmPalette>();
            palette.Configure(canvas, drawer, Mats["Button"], Mats["Panel"]);
            var bootstrap = appGo.AddComponent<SketchBootstrap>();
            bootstrap.Configure(canvas, drawer, palette, origin, camera, studio);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        /// <summary>XR Origin → Camera Offset → Main Camera, tracked from the headset's centre eye.</summary>
        static (XROrigin, Camera) BuildRig()
        {
            var rig = new GameObject("XR Origin");
            var offset = new GameObject("Camera Offset").transform;
            offset.SetParent(rig.transform, false);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(offset, false);
            camGo.transform.localPosition = new Vector3(0f, 1.5f, 0f); // desktop start height; overwritten by tracking
            var camera = camGo.AddComponent<Camera>();
            camera.nearClipPlane = 0.02f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            camGo.AddComponent<ARCameraManager>(); // turns on Meta passthrough

            var tpd = camGo.AddComponent<TrackedPoseDriver>();
            tpd.positionInput = new InputActionProperty(new InputAction("Head Position", binding: "<XRHMD>/centerEyePosition", expectedControlType: "Vector3"));
            tpd.rotationInput = new InputActionProperty(new InputAction("Head Rotation", binding: "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion"));
            tpd.trackingStateInput = new InputActionProperty(new InputAction("Head Tracking State", binding: "<XRHMD>/trackingState", expectedControlType: "Integer"));

            var origin = rig.AddComponent<XROrigin>();
            origin.Origin = rig;
            origin.CameraFloorOffsetObject = offset.gameObject;
            origin.Camera = camera;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            return (origin, camera);
        }

        // ---------- README screenshot ----------

        [MenuItem("Spatial Sketch/3. Render README Screenshot", priority = 20)]
        public static void RenderScreenshot()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            CreateMaterials();
            var root = new GameObject("Demo Sketch");
            foreach (var stroke in DemoSketch.Create()) AddStroke(root.transform, stroke);

            var camGo = new GameObject("Screenshot Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
            cam.fieldOfView = 45f;
            camGo.transform.position = new Vector3(0.45f, 1.45f, -0.45f);
            camGo.transform.LookAt(new Vector3(0f, 1.12f, 0.8f));

            const int w = 1600, h = 900;
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 8 };
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory("Docs");
            File.WriteAllBytes("Docs/preview.png", tex.EncodeToPNG());

            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(root);
            Debug.Log("[SpatialSketchBuilder] Wrote Docs/preview.png");
        }

        static void AddStroke(Transform parent, Stroke stroke)
        {
            var go = new GameObject("Stroke", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            var mesh = new Mesh();
            TubeMeshBuilder.Build(stroke.points, stroke.radius, 12).ApplyTo(mesh);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = Mats["Brush"];
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", stroke.color);
            r.SetPropertyBlock(block);
        }
    }

    /// <summary>A procedurally "drawn" sketch for the README: a flower with a spiral stem and a few loops.</summary>
    public static class DemoSketch
    {
        public static List<Stroke> Create()
        {
            var strokes = new List<Stroke>();
            // A bouquet: three flowers at different heights and angles, so the depth of the strokes reads.
            Flower(strokes, new Vector3(0f, 1.38f, 0.8f), 1.0f, 3, new Color(0.95f, 0.26f, 0.4f), 0f, 0.95f);
            Flower(strokes, new Vector3(-0.2f, 1.2f, 0.9f), 0.7f, 5, new Color(0.7f, 0.4f, 0.95f), 25f, 0.78f);
            Flower(strokes, new Vector3(0.22f, 1.15f, 0.72f), 0.65f, 4, new Color(1f, 0.62f, 0.15f), -30f, 0.72f);

            // Loose ribbons spiralling around the bouquet, like quick wrist flicks.
            var colors = new[] { new Color(0.22f, 0.62f, 1f), new Color(0.98f, 0.98f, 0.98f) };
            for (var o = 0; o < 2; o++)
            {
                var ribbon = new Stroke { color = colors[o], radius = 0.0025f };
                for (var i = 0; i <= 300; i++)
                {
                    var k = i / 300f;
                    var t = k * Mathf.PI * 2f * 2.2f + o * Mathf.PI;
                    var r = 0.33f + 0.03f * Mathf.Sin(t * 3f);
                    ribbon.points.Add(new Vector3(r * Mathf.Cos(t), 0.75f + k * 0.85f, 0.82f + r * Mathf.Sin(t)));
                }
                strokes.Add(ribbon);
            }
            return strokes;
        }

        static void Flower(List<Stroke> strokes, Vector3 center, float scale, int petalCount, Color petalColor, float tiltDegrees, float stemLength)
        {
            var tilt = Quaternion.Euler(tiltDegrees * 0.3f, 0f, tiltDegrees);

            // Petals: a rose curve r = cos(kθ) gives k petals for odd k (2k for even k over 2π).
            var petals = new Stroke { color = petalColor, radius = 0.005f * scale + 0.001f };
            var range = petalCount % 2 == 1 ? Mathf.PI : Mathf.PI * 2f;
            var k = petalCount % 2 == 1 ? petalCount : petalCount / 2f;
            for (var i = 0; i <= 400; i++)
            {
                var t = i / 400f * range;
                var r = 0.15f * scale * Mathf.Cos(k * t);
                petals.points.Add(center + tilt * new Vector3(r * Mathf.Cos(t), r * Mathf.Sin(t), 0.025f * scale * Mathf.Sin(2f * k * t)));
            }
            strokes.Add(petals);

            var middle = new Stroke { color = new Color(1f, 0.85f, 0.25f), radius = 0.011f * scale };
            for (var i = 0; i <= 60; i++)
            {
                var t = i / 60f * Mathf.PI * 4f;
                var r = 0.024f * scale * (1f - i / 70f);
                middle.points.Add(center + tilt * new Vector3(r * Mathf.Cos(t), r * Mathf.Sin(t), -0.01f));
            }
            strokes.Add(middle);

            // Gently curving stem down towards the floor, with a leaf loop half-way.
            var stem = new Stroke { color = new Color(0.3f, 0.82f, 0.45f), radius = 0.0045f };
            var bottom = new Vector3(0f, 0.75f, 0.82f);
            var top = center + tilt * new Vector3(0f, -0.15f * scale, 0f);
            for (var i = 0; i <= 120; i++)
            {
                var s = i / 120f;
                var p = Vector3.Lerp(top, bottom, s);
                p.x += 0.03f * Mathf.Sin(s * Mathf.PI * 2.5f) * (1f - s);
                stem.points.Add(p);
            }
            strokes.Add(stem);

            var leaf = new Stroke { color = new Color(0.22f, 0.65f, 0.35f), radius = 0.0035f };
            var leafBase = Vector3.Lerp(top, bottom, 0.45f);
            var side = center.x >= 0f ? 1f : -1f;
            for (var i = 0; i <= 80; i++)
            {
                var t = i / 80f * Mathf.PI * 2f;
                leaf.points.Add(leafBase + new Vector3(side * 0.07f * scale * (1f - Mathf.Cos(t)), 0.03f * scale * Mathf.Sin(t) + 0.03f * scale * (1f - Mathf.Cos(t)), 0.015f * Mathf.Sin(t)));
            }
            strokes.Add(leaf);
        }
    }
}
