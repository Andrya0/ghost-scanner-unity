using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;

public static class MobileBuild
{
    private const string ScenePath = "Assets/Scenes/GhostScanner.unity";

    [MenuItem("Ghost Scanner/Configure mobile builds")]
    public static void Configure()
    {
        PlayerSettings.productName = "Ghost Scanner";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.coursework.ghostscanner");
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.coursework.ghostscanner");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetArchitecture(NamedBuildTarget.iOS, 1);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new[] { GraphicsDeviceType.Metal });
        PlayerSettings.iOS.targetOSVersionString = "15.0";
        PlayerSettings.iOS.cameraUsageDescription = "Камера нужна, чтобы находить поверхности и сканировать призраков.";
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
        PlayerSettings.stripEngineCode = false;
        ConfigureLoader(BuildTargetGroup.Android, "UnityEngine.XR.ARCore.ARCoreLoader");
        ConfigureLoader(BuildTargetGroup.iOS, "UnityEngine.XR.ARKit.ARKitLoader");
        string defines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.iOS);
        if (Array.IndexOf(defines.Split(';'), "UNITY_XR_ARKIT_LOADER_ENABLED") < 0)
            PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.iOS,
                string.IsNullOrEmpty(defines) ? "UNITY_XR_ARKIT_LOADER_ENABLED" : defines + ";UNITY_XR_ARKIT_LOADER_ENABLED");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var bootstrap = UnityEngine.Object.FindFirstObjectByType<ARSceneBootstrap>();
        if (bootstrap == null)
            throw new BuildFailedException("The scene has no AR bootstrap.");
        bootstrap.Configure();
        bootstrap.gameObject.name = "Ghost Scanner Game";
        foreach (var camera in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            if (camera != Camera.main && string.IsNullOrEmpty(camera.gameObject.name))
            {
                camera.enabled = false;
                camera.gameObject.name = "Legacy Camera (unused)";
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    private static void ConfigureLoader(BuildTargetGroup target, string loader)
    {
        if (!EditorBuildSettings.TryGetConfigObject<XRGeneralSettingsPerBuildTarget>(
            XRGeneralSettings.k_SettingsKey, out var settings))
        {
            if (!AssetDatabase.IsValidFolder("Assets/XR"))
                AssetDatabase.CreateFolder("Assets", "XR");
            const string path = "Assets/XR/XRGeneralSettings.asset";
            settings = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(settings, path);
            }
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, settings, true);
        }
        if (!settings.HasSettingsForBuildTarget(target))
            settings.CreateDefaultSettingsForBuildTarget(target);
        if (!settings.HasManagerSettingsForBuildTarget(target))
            settings.CreateDefaultManagerSettingsForBuildTarget(target);
        var general = settings.SettingsForBuildTarget(target);
        general.InitManagerOnStart = true;
        if (!XRPackageMetadataStore.AssignLoader(general.Manager, loader, target))
            throw new BuildFailedException("Could not enable " + loader);
        EditorUtility.SetDirty(general);
        EditorUtility.SetDirty(general.Manager);
        EditorUtility.SetDirty(settings);
    }

    [MenuItem("Ghost Scanner/Build Android APK")]
    public static void Android()
    {
        Configure();
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
        Build(BuildTarget.Android, $"Builds/Android/GhostScanner-{PlayerSettings.bundleVersion}.apk");
    }

    [MenuItem("Ghost Scanner/Export iOS Xcode project")]
    public static void IOS()
    {
#if !UNITY_XR_ARKIT_LOADER_ENABLED
        throw new BuildFailedException("Run MobileBuild.Configure and restart Unity before exporting iOS.");
#else
        Configure();
        Build(BuildTarget.iOS, "Builds/iOS");
#endif
    }

    private static void Build(BuildTarget target, string output)
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Unknown, target))
            throw new BuildFailedException("The build support module is missing: " + target);
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = output,
            target = target,
            options = BuildOptions.None
        });
        Debug.Log("Mobile build: " + report.summary.result + " | " + report.summary.outputPath
            + " | " + report.summary.totalSize + " bytes");
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException(target + " build failed: " + report.summary.totalErrors + " errors.");
    }
}
