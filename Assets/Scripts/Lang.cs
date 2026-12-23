using UnityEngine;

/// <summary>
/// 語言設定（中文／英文），會保存。在大廳選單或暫停選單切換，畫面上的字馬上跟著換。
/// </summary>
public static class Lang
{
    public const string PrefKey = "Language";

    /// <summary>語言換了的時候通知</summary>
    public static event System.Action Changed;

    private static bool loaded, english;

    public static bool English
    {
        get
        {
            if (!loaded) { english = PlayerPrefs.GetInt(PrefKey, 0) == 1; loaded = true; }
            return english;
        }
    }

    public static void Set(bool useEnglish, bool save = true)
    {
        bool changed = English != useEnglish;
        english = useEnglish;
        if (save) { PlayerPrefs.SetInt(PrefKey, useEnglish ? 1 : 0); PlayerPrefs.Save(); }
        if (changed && Changed != null) Changed();
    }

    public static void Toggle() { Set(!English); }

    /// <summary>依照目前的語言挑一個；英文沒填就用中文</summary>
    public static string Pick(string zh, string en) { return English && !string.IsNullOrEmpty(en) ? en : zh; }

    // 切換按鈕的字：兩種語言都寫，看不懂中文的人也找得到
    public const string ButtonZh = "語言 / Language：中文";
    public const string ButtonEn = "Language / 語言: English";
}
