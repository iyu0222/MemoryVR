using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 有中文和英文兩種內容的文字，換語言時自動換字。
/// 場景裡的文字直接掛這個元件填兩種內容；程式產生的文字用 LocalizedText.Set。
/// </summary>
[RequireComponent(typeof(Text))]
public class LocalizedText : MonoBehaviour
{
    [TextArea] public string chinese;
    [TextArea] public string english;

    private Text text;

    public static void Set(Text target, string zh, string en)
    {
        if (target == null) return;
        LocalizedText l = target.GetComponent<LocalizedText>();
        if (l == null) l = target.gameObject.AddComponent<LocalizedText>();
        l.chinese = zh;
        l.english = en;
        l.Refresh();
    }

    void OnEnable() { Lang.Changed += Refresh; Refresh(); }
    void OnDisable() { Lang.Changed -= Refresh; }

    public void Refresh()
    {
        if (text == null) text = GetComponent<Text>();
        if (chinese == null) return; // 剛加上、還沒填內容
        text.text = Lang.Pick(chinese, english);
    }
}
