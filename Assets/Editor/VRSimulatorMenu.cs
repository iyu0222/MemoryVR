using UnityEditor;
using UnityEngine;

/// <summary>
/// 沒有頭盔時，用鍵盤滑鼠模擬 Quest 3 的頭部與手把。
/// 選單「VR 測試 > 用鍵盤滑鼠模擬 VR」打勾後再按 Play。只影響編輯器，不會進入打包的遊戲。
/// </summary>
[InitializeOnLoad]
public static class VRSimulatorMenu
{
    const string MenuPath = "VR 測試/用鍵盤滑鼠模擬 VR";
    const string PrefKey = "MemoryVR.SimulateVR";
    const string PrefabName = "XR Device Simulator t:Prefab";

    static VRSimulatorMenu()
    {
        if (Enabled) VRPlayerRig.ForceVR = VRPlayerRig.SimulatedControllers = true;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    static bool Enabled
    {
        get { return EditorPrefs.GetBool(PrefKey, false); }
        set { EditorPrefs.SetBool(PrefKey, value); }
    }

    [MenuItem(MenuPath)]
    static void Toggle()
    {
        Enabled = !Enabled;
        VRPlayerRig.ForceVR = VRPlayerRig.SimulatedControllers = Enabled;
    }

    [MenuItem(MenuPath, true)]
    static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return !EditorApplication.isPlaying;
    }

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && Enabled) SpawnSimulator();
    }

    public static void SpawnSimulator()
    {
        foreach (string guid in AssetDatabase.FindAssets(PrefabName))
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (prefab == null || prefab.name != "XR Device Simulator") continue;
            // 開始遊戲會重新載入場景，模擬器要保留下來
            Object.DontDestroyOnLoad(Object.Instantiate(prefab));
            return;
        }
        Debug.LogWarning("找不到 XR Device Simulator，請從 Package Manager 的 XR Interaction Toolkit > Samples 匯入。");
    }
}
