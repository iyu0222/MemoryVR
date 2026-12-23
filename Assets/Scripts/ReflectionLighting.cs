using UnityEngine;

/// <summary>
/// 畫倒影和鏡子時用的燈光設定。
/// 室內其實照不到太陽（被屋頂的影子擋住），但是倒影為了省效能不算影子，太陽就會直接照進來，
/// 倒影裡的房間比真的房間亮很多，看起來很假。所以畫倒影時直接把太陽關掉：亮度和真的室內一樣，也更省效能。
/// </summary>
public static class ReflectionLighting
{
    private static Light[] suns = new Light[0];
    private static bool[] wasOn = new bool[0];
    private static float nextSearch = -1f;
    private static float shadowDistance;

    public static void Begin()
    {
        if (Time.unscaledTime >= nextSearch || Time.unscaledTime < nextSearch - 1.5f)
        {
            nextSearch = Time.unscaledTime + 1f;
            suns = System.Array.FindAll(Object.FindObjectsByType<Light>(FindObjectsSortMode.None), l => l.type == LightType.Directional && l.shadows != LightShadows.None);
            wasOn = new bool[suns.Length];
        }
        for (int i = 0; i < suns.Length; i++)
        {
            wasOn[i] = suns[i] != null && suns[i].enabled;
            if (wasOn[i]) suns[i].enabled = false;
        }
        shadowDistance = QualitySettings.shadowDistance;
        QualitySettings.shadowDistance = 0f;
    }

    public static void End()
    {
        for (int i = 0; i < suns.Length; i++) if (wasOn[i] && suns[i] != null) suns[i].enabled = true;
        QualitySettings.shadowDistance = shadowDistance;
    }
}
