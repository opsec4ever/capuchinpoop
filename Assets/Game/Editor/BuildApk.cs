using System;
using System.IO;
using Fusion.Photon.Realtime;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildApk
{
    const string ScenePath = "Assets/Game/Main.unity";
    const string AppIdEnv = "PHOTON_APP_ID";
    const string AppIdFile = "photon_app_id.txt";
    const string PhotonAssetsDir = "Assets/Photon/Fusion/Resources";
    const string PhotonAssetPath = PhotonAssetsDir + "/PhotonAppSettings.asset";
    const string FusionGlobalLabel = "FusionDefaultGlobal";

    [MenuItem("Game/Build Quest APK")]
    public static void Build()
    {
        try
        {
            QuestSettings.Apply();
            ConfigurePlayer();
            ApplyPhotonSettings();
            if (!File.Exists(ScenePath)) BuildScene.Build();

            Directory.CreateDirectory("Builds");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/VRPet.apk",
                target = BuildTarget.Android
            });
            if (report.summary.result != BuildResult.Succeeded)
                Fail("APK build failed, check the Console or log.");
            else
                Debug.Log("APK written to Builds/VRPet.apk");
        }
        catch (Exception e)
        {
            Fail("APK build failed: " + e);
        }
    }

    static void ConfigurePlayer()
    {
        var android = NamedBuildTarget.Android;
        PlayerSettings.companyName = "mygame";
        PlayerSettings.productName = "VRPet";
        PlayerSettings.SetApplicationIdentifier(android, "com.mygame.vrpet");
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.Android.forceInternetPermission = true;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
    }

    // PHOTON_APP_ID comes from the CI environment, or photon_app_id.txt for a local batch build.
    // Without it the APK still builds and single-player works, but Connect() logs an error.
    static void ApplyPhotonSettings()
    {
        string appId = Environment.GetEnvironmentVariable(AppIdEnv);
        if (string.IsNullOrWhiteSpace(appId))
        {
            var file = Path.Combine(Path.GetDirectoryName(Application.dataPath), AppIdFile);
            if (File.Exists(file)) appId = File.ReadAllText(file);
        }
        appId = (appId ?? string.Empty).Trim();
        if (appId.Length > 0 && !Guid.TryParse(appId, out _))
            throw new Exception(AppIdEnv + " / " + AppIdFile + " is not a Fusion App ID GUID.");

        var settings = AssetDatabase.LoadAssetAtPath<PhotonAppSettings>(PhotonAssetPath);
        if (!settings)
        {
            Directory.CreateDirectory(PhotonAssetsDir);
            AssetDatabase.Refresh();
            settings = ScriptableObject.CreateInstance<PhotonAppSettings>();
            settings.AppSettings = new FusionAppSettings();
            AssetDatabase.CreateAsset(settings, PhotonAssetPath);
        }
        if (settings.AppSettings == null) settings.AppSettings = new FusionAppSettings();
        if (appId.Length > 0)
        {
            settings.AppSettings.AppIdFusion = appId;
            EditorUtility.SetDirty(settings);
            Debug.Log("Photon Fusion App ID applied.");
        }
        else
        {
            Debug.LogWarning("No " + AppIdEnv + " secret or " + AppIdFile + " found; the APK is built without multiplayer.");
        }
        AssetDatabase.SetLabels(settings, new[] { FusionGlobalLabel });
        AssetDatabase.SaveAssets();
    }

    static void Fail(string message)
    {
        Debug.LogError(message);
        if (Application.isBatchMode) EditorApplication.Exit(1);
    }
}
