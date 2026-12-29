using System.IO;
using UnityEditor;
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
            ConfigureLoaders();
            ConfigureFeatures();
            ConfigureSimulationEnvironment();
            BuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("KESHIPIN XR project setup complete.");
            EditorApplication.Exit(0);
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
            Enable<ARPlaneFeature>(settings, false);
            Enable<ARFaceFeature>(settings, false);
            EditorUtility.SetDirty(settings);
            Debug.Log("KESHIPIN XR OpenXR features configured for " + group + " count=" + settings.GetFeatures().Length);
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

            var remaining = new System.Collections.Generic.List<EditorBuildSettingsScene>();
            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (scene.path != PlayScenePath && scene.path != MeterScenePath)
                {
                    remaining.Add(scene);
                }
            }

            remaining.Insert(0, new EditorBuildSettingsScene(PlayScenePath, true));
            remaining.Add(new EditorBuildSettingsScene(MeterScenePath, true));
            EditorBuildSettings.scenes = remaining.ToArray();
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
