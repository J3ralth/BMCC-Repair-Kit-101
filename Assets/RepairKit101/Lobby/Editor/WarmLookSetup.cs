using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Adds a global post-processing volume with a warm, cheerful look and turns post-processing on for the camera.
public static class WarmLookSetup
{
    const string ProfilePath = "Assets/RepairKit101/Lobby/Settings/WarmLook.asset";

    [MenuItem("Tools/Repair Kit 101/Setup Warm Look")]
    static void Setup()
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (profile == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/RepairKit101/Lobby/Settings"))
                AssetDatabase.CreateFolder("Assets/RepairKit101/Lobby", "Settings");
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
        }

        var color = Get<ColorAdjustments>(profile);
        color.saturation.Override(8f);
        color.contrast.Override(6f);
        color.postExposure.Override(0f);

        var white = Get<WhiteBalance>(profile);
        white.temperature.Override(5f);

        var bloom = Get<Bloom>(profile);
        bloom.intensity.Override(0.3f);
        bloom.threshold.Override(0.9f);
        bloom.scatter.Override(0.6f);

        var vignette = Get<Vignette>(profile);
        vignette.intensity.Override(0.15f);
        vignette.smoothness.Override(0.5f);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        var go = GameObject.Find("WarmLook");
        if (go == null) { go = new GameObject("WarmLook"); Undo.RegisterCreatedObjectUndo(go, "Setup Warm Look"); }
        var volume = go.GetComponent<Volume>();
        if (volume == null) volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;

        var cam = Camera.main;
        if (cam != null)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            EditorUtility.SetDirty(data);
        }

        EditorSceneManager.MarkSceneDirty(go.scene);
        EditorSceneManager.SaveScene(go.scene);
        Debug.Log("[Warm Look] Volume ready, camera post-processing " + (cam != null ? "on" : "not found"));
    }

    static T Get<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (!profile.TryGet(out T c))
        {
            c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
        }
        c.active = true;
        return c;
    }
}
