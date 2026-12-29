using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.Hands.OpenXR;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Android;
using UnityEngine.XR.OpenXR.Features.SpatialEntities;
using UnityEngine.SceneManagement;

namespace KeshipinXr.Editor
{
    public static class XrProjectSetup
    {
        const string PlayScenePath = "Assets/KeshipinXr/Scenes/KeshipinXr.unity";
        const string MeterScenePath = "Assets/KeshipinXr/Scenes/FlickMeter.unity";

        public static void ConfigureAndBuild()
        {
            ConfigureProject();
            Debug.Log("KESHIPIN XR project setup complete.");
            EditorApplication.Exit(0);
        }

        [MenuItem("Keshipin XR/Configure Android OpenXR")]
        public static void ConfigureFromMenu()
        {
            ConfigureProject();
            Debug.Log("KESHIPIN XR project setup complete.");
        }

        [MenuItem("Keshipin XR/Build Android APK")]
        public static void BuildAndroidApkFromMenu()
        {
            var report = BuildAndroidApk();
            Debug.Log("KESHIPIN XR Android build " + report.summary.result + " " + report.summary.outputPath);
        }

        public static void ConfigureAndBuildAndroidApk()
        {
            ConfigureProject();
            var report = BuildAndroidApk();
            var ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log(ok
                ? "KESHIPIN XR Android APK succeeded: " + report.summary.outputPath
                : "KESHIPIN XR Android APK failed: " + report.summary.result);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static void ConfigureProject()
        {
            ConfigureLoaders();
            ConfigureFeatures();
            ConfigureAndroidPlayer();
            ConfigureSimulationEnvironment();
            if (!File.Exists(PlayScenePath) || !File.Exists(MeterScenePath))
            {
                BuildScenes();
            }
            AssetDatabase.SaveAssets();
        }

        public static void CompileCheck()
        {
            AssetDatabase.Refresh();
            if (EditorUtility.scriptCompilationFailed)
            {
                Debug.LogError("KESHIPIN XR compile failed.");
                EditorApplication.Exit(1);
                return;
            }

            Debug.Log("KESHIPIN XR compile succeeded.");
            EditorApplication.Exit(0);
        }

        static void ConfigureLoaders()
        {
            Assign(BuildTargetGroup.Standalone, typeof(UnityEngine.XR.Simulation.SimulationLoader).FullName);
            Assign(BuildTargetGroup.Android, typeof(OpenXRLoader).FullName);
        }

        static void Assign(BuildTargetGroup group, string loaderTypeName)
        {
            var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(group);
            if (settings == null)
            {
                var perTarget = GetOrCreatePerTarget();
                perTarget.CreateDefaultSettingsForBuildTarget(group);
                settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(group);
            }

            if (settings == null || settings.Manager == null)
            {
                var perTarget = GetOrCreatePerTarget();
                perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
                settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(group);
            }

            if (settings != null && settings.Manager != null)
            {
                if (group == BuildTargetGroup.Standalone)
                {
                    XRPackageMetadataStore.RemoveLoader(settings.Manager, typeof(OpenXRLoader).FullName, group);
                }

                XRPackageMetadataStore.AssignLoader(settings.Manager, loaderTypeName, group);
                settings.Manager.automaticLoading = true;
                settings.Manager.automaticRunning = true;
                EditorUtility.SetDirty(settings.Manager);
            }
        }

        static XRGeneralSettingsPerBuildTarget GetOrCreatePerTarget()
        {
            if (EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget existing) && existing != null)
            {
                return existing;
            }

            var created = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            const string folder = "Assets/XR";
            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder("Assets", "XR");
            }

            AssetDatabase.CreateAsset(created, folder + "/XRGeneralSettingsPerBuildTarget.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, created, true);
            return created;
        }

        static void ConfigureFeatures()
        {
            ConfigureTarget(BuildTargetGroup.Standalone);
            ConfigureTarget(BuildTargetGroup.Android);
        }

        static void ConfigureTarget(BuildTargetGroup group)
        {
            FeatureHelpers.RefreshFeatures(group);
            OpenXRFeatureSetManager.InitializeFeatureSets();

            var androidSet = OpenXRFeatureSetManager.GetFeatureSetWithId(group, "com.unity.openxr.featureset.android");
            if (androidSet != null)
            {
                androidSet.isEnabled = true;
                OpenXRFeatureSetManager.SetFeaturesFromEnabledFeatureSets(group);
            }

            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (settings == null)
            {
                Debug.LogWarning("KESHIPIN XR OpenXR settings missing for " + group);
                return;
            }

            Enable<ARSessionFeature>(settings, true);
            Enable<HandTracking>(settings, true);
            EnableFeatureId(group, "com.unity.openxr.feature.arfoundation-spatialentities-setup", true);
            Enable<SpatialPlaneFeature>(settings, true);
            Enable<SpatialAnchorFeature>(settings, true);
            foreach (var unused in new[] { "plane", "anchor", "face", "raycast", "occlusion", "scene-meshing", "bounding-box", "camera" })
            {
                EnableFeatureId(group, "com.unity.openxr.feature.arfoundation-androidxr-" + unused, false);
            }

            if (group == BuildTargetGroup.Android)
            {
                EnableFeatureId(group, AndroidXRSupportFeature.featureId, true);
                EnableFeatureId(group, "AndroidXR-OpenXRLifeCycle", true);
                EnableFeatureId(group, "com.unity.openxr.feature.input.handinteraction", true);
            }
            EditorUtility.SetDirty(settings);
            Debug.Log("KESHIPIN XR OpenXR features configured for " + group + " count=" + settings.GetFeatures().Length);
        }

        static void ConfigureAndroidPlayer()
        {
            PlayerSettings.runInBackground = true;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.GameActivity;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.mac020k.keshipinxr");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.Android.resizeableActivity = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan });

            var pipeline = new SerializedObject(AssetDatabase.LoadMainAssetAtPath("Assets/Settings/Mobile_RPAsset.asset"));
            pipeline.FindProperty("m_SupportsHDR").boolValue = false;
            pipeline.ApplyModifiedPropertiesWithoutUndo();
            var renderer = new SerializedObject(AssetDatabase.LoadMainAssetAtPath("Assets/Settings/Mobile_Renderer.asset"));
            renderer.FindProperty("postProcessData").objectReferenceValue = null;
            renderer.ApplyModifiedPropertiesWithoutUndo();
        }

        static BuildReport BuildAndroidApk()
        {
            Directory.CreateDirectory("Builds");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { PlayScenePath },
                locationPathName = "Builds/KESHIPIN-XR.apk",
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };
            return BuildPipeline.BuildPlayer(options);
        }

        static void Enable<T>(OpenXRSettings settings, bool enabled) where T : UnityEngine.XR.OpenXR.Features.OpenXRFeature
        {
            var feature = settings.GetFeature<T>();
            if (feature != null)
            {
                feature.enabled = enabled;
                EditorUtility.SetDirty(feature);
            }
        }

        static void EnableFeatureId(BuildTargetGroup group, string featureId, bool enabled)
        {
            var feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(group, featureId);
            if (feature != null)
            {
                feature.enabled = enabled;
                EditorUtility.SetDirty(feature);
            }
        }

        static void ConfigureSimulationEnvironment()
        {
            const string destination = "Assets/KeshipinXr/Simulation/DefaultSimulationEnvironment.prefab";
            Directory.CreateDirectory("Assets/KeshipinXr/Simulation");
            if (!File.Exists(destination))
            {
                AssetDatabase.CopyAsset("Packages/com.unity.xr.arfoundation/Assets/Prefabs/DefaultSimulationEnvironment.prefab", destination);
            }

            AssetDatabase.Refresh();
            EditorApplication.ExecuteMenuItem("Assets/AR Foundation/Refresh XR Environment List");
        }

        static void BuildScenes()
        {
            Directory.CreateDirectory("Assets/KeshipinXr/Scenes");
            CreateScene(PlayScenePath, "KeshipinXrBootstrap", typeof(KeshipinXrBootstrap));
            CreateScene(MeterScenePath, "FlickMeterBootstrap", typeof(FlickMeterBootstrap));

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(PlayScenePath, true),
                new EditorBuildSettingsScene(MeterScenePath, true)
            };
        }

        static void CreateScene(string path, string objectName, System.Type componentType)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject(objectName);
            go.AddComponent(componentType);
            EditorSceneManager.SaveScene(scene, path);
        }

    }
}
