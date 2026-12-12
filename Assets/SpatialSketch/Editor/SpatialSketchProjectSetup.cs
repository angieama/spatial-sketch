using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace SpatialSketch.Editor
{
    /// <summary>
    /// One-click configuration for Meta Quest hand tracking + passthrough. Idempotent.
    /// Menu: Spatial Sketch > 1. Configure Project for Quest
    /// Batch: Unity -batchmode -buildTarget Android -projectPath . -executeMethod SpatialSketch.Editor.SpatialSketchProjectSetup.ConfigureBatch -quit
    /// </summary>
    public static class SpatialSketchProjectSetup
    {
        const string SettingsFolder = "Assets/SpatialSketch/Settings";
        const string OpenXRLoader = "UnityEngine.XR.OpenXR.OpenXRLoader";

        static readonly string[] AndroidFeatures =
        {
            "MetaQuestFeature",
            "HandTracking",                        // XR Hands joint data
            "MetaHandTrackingAim",                 // system pinch / aim gestures
            "OculusTouchControllerProfile",        // so the app still runs if controllers are picked up
            "MetaQuestTouchPlusControllerProfile",
            "MetaQuestTouchProControllerProfile",
            "ARSessionFeature",
            "ARCameraFeature",                     // passthrough
        };

        [MenuItem("Spatial Sketch/1. Configure Project for Quest", priority = 1)]
        public static void ConfigureMenu() => EditorUtility.DisplayDialog("Spatial Sketch", Configure(), "OK");

        public static void ConfigureBatch() => Debug.Log("[SpatialSketchSetup]\n" + Configure());

        public static string Configure()
        {
            var log = new List<string>();
            ConfigurePlayer(log);
            ConfigureUrp(log);
            ConfigureXRManagement(log);
            ConfigureOpenXRFeatures(log);
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        static void ConfigurePlayer(List<string> log)
        {
            PlayerSettings.companyName = "SpatialPortfolio";
            PlayerSettings.productName = "Spatial Sketch";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            var android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, "com.spatialportfolio.spatialsketch");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });

            var so = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
            var handler = so.FindProperty("activeInputHandler");
            if (handler != null && handler.intValue != 1)
            {
                handler.intValue = 1;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            log.Add("✓ Player: Linear, IL2CPP ARM64, Android API 32+, Vulkan, Input System");
        }

        static void ConfigureUrp(List<string> log)
        {
            Directory.CreateDirectory(SettingsFolder);
            var rendererPath = $"{SettingsFolder}/SpatialSketch_URP_Renderer.asset";
            var assetPath = $"{SettingsFolder}/SpatialSketch_URP.asset";

            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, rendererPath);
            }
            rendererData.postProcessData = null;
            rendererData.intermediateTextureMode = IntermediateTextureMode.Auto;
            EditorUtility.SetDirty(rendererData);

            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (urp == null)
            {
                urp = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urp, assetPath);
            }
            urp.supportsHDR = false;
            urp.msaaSampleCount = 4;
            urp.shadowDistance = 4f;
            EditorUtility.SetDirty(urp);

            GraphicsSettings.defaultRenderPipeline = urp;
            var current = QualitySettings.GetQualityLevel();
            for (var i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
            QualitySettings.SetQualityLevel(current, false);
            log.Add("✓ URP assigned (HDR off, MSAA 4x, no post-processing)");
        }

        static void ConfigureXRManagement(List<string> log)
        {
            XRGeneralSettingsPerBuildTarget perTarget;
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out perTarget) || perTarget == null)
            {
                Directory.CreateDirectory("Assets/XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, perTarget, true);
            }
            if (!perTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android))
                perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);

            var general = perTarget.SettingsForBuildTarget(BuildTargetGroup.Android);
            general.InitManagerOnStart = true;
            var manager = general.Manager;
            var ok = manager.activeLoaders.Any(l => l != null && l.GetType().FullName == OpenXRLoader)
                     || XRPackageMetadataStore.AssignLoader(manager, OpenXRLoader, BuildTargetGroup.Android);
            EditorUtility.SetDirty(perTarget);
            log.Add(ok ? "✓ OpenXR loader enabled for Android" : "✗ Could not enable OpenXR for Android");
        }

        static void ConfigureOpenXRFeatures(List<string> log)
        {
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (settings == null)
            {
                log.Add("✗ No OpenXR Android settings – install Android Build Support, then run again");
                return;
            }
            FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;

            var enabled = new List<string>();
            var missing = new List<string>(AndroidFeatures);
            foreach (var feature in settings.GetFeatures())
            {
                if (feature == null) continue;
                var name = feature.GetType().Name;
                if (!AndroidFeatures.Contains(name)) continue;
                missing.Remove(name);
                if (!feature.enabled)
                {
                    feature.enabled = true;
                    EditorUtility.SetDirty(feature);
                }
                enabled.Add(name);
            }
            EditorUtility.SetDirty(settings);
            log.Add($"✓ OpenXR (Android): {enabled.Count} features on — {string.Join(", ", enabled)}");
            if (missing.Count > 0) log.Add($"  (not found: {string.Join(", ", missing)})");
        }
    }
}
