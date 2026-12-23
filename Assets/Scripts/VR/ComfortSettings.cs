using UnityEngine;

/// <summary>
/// 舒適模式（給容易暈的玩家）：移動稍慢、視野縮小更多（轉向時也會）、
/// 閃燈與紅光脈動變柔和、被抓時畫面不晃。鬼的速度跟著玩家速度走，所以難度不變。
/// 設定會保存，可在大廳選單或暫停選單切換。
/// </summary>
public static class ComfortSettings
{
    const string PrefKey = "VRComfortMode";

    public static bool On
    {
        get { return PlayerPrefs.GetInt(PrefKey, 0) == 1; }
        set { PlayerPrefs.SetInt(PrefKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    /// <summary>VR 移動速度倍率</summary>
    public static float SpeedScale { get { return On ? 0.8f : 1f; } }
    /// <summary>移動時視野保留比例的上限</summary>
    public static float ApertureCap { get { return On ? 0.7f : 1f; } }
    /// <summary>閃燈、紅光脈動等光線變化的強度倍率</summary>
    public static float LightPulseScale { get { return On ? 0.4f : 1f; } }
    /// <summary>畫面晃動倍率</summary>
    public static float ShakeScale { get { return On ? 0f : 1f; } }

    public const string OnLabel = "舒適模式：開（較不暈）";
    public const string OffLabel = "舒適模式：關";
    public const string OnLabelEn = "Comfort mode: On (less motion sickness)";
    public const string OffLabelEn = "Comfort mode: Off";
    /// <summary>把目前的狀態寫到按鈕上（中文、英文）</summary>
    public static void WriteLabel(UnityEngine.UI.Text t) { LocalizedText.Set(t, On ? OnLabel : OffLabel, On ? OnLabelEn : OffLabelEn); }
}
