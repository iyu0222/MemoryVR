using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 暫停鍵與暫停介面：VR 按左手把的選單鍵，電腦按 Esc 或 P。
/// 介面在執行時依照結束畫面的樣式建立，不用在場景裡另外擺。
/// </summary>
public class PauseMenu : MonoBehaviour
{
    public GameFlowManager flow;
    [Tooltip("用來複製樣式的結束畫面（背景與按鈕）")]
    public GameObject stylePanel;
    public VRCanvas vrCanvas;

    [Header("文字（可以直接改）")]
    public string title = "暫停";
    public string resumeLabel = "繼續遊戲";
    public string restartLabel = "重新開始";
    public string lobbyLabel = "回到大廳";
    public string controlsHintVR = "左搖桿走路　右搖桿轉向\nA 跳躍　伸手碰觸可以撿東西　選單鍵暫停";
    public string controlsHintDesktop = "WASD 走路　滑鼠看　空白鍵跳躍\n走過去碰到就能撿起　Esc 暫停";

    [Header("英文")]
    public string titleEn = "Paused";
    public string resumeLabelEn = "Resume";
    public string restartLabelEn = "Restart";
    public string lobbyLabelEn = "Back to Lobby";
    public string controlsHintVREn = "Left stick: walk    Right stick: turn    A: jump\nTouch things to pick them up    Menu button: pause";
    public string controlsHintDesktopEn = "WASD: walk    Mouse: look    Space: jump\nTouch things to pick them up    Esc: pause";
    public string confirmPrefixEn = "Press again: ";

    public static bool Paused { get; private set; }
    public static event System.Action PausedChanged;

    private GameObject panel;
    private Text vignetteText, comfortText, restartText, lobbyText;
    [Tooltip("重新開始、回到大廳要按兩次才會執行（VR 手把很容易誤按）")]
    public bool confirmDestructive = true;
    public string confirmPrefix = "再按一次：";
    public float confirmSeconds = 3f;
    private string armed;
    private float armedAt;
    private float savedTimeScale = 1f;
    private readonly List<MonoBehaviour> disabled = new List<MonoBehaviour>();

    void Awake() { Paused = false; }

    void Start()
    {
        if (flow == null) flow = FindFirstObjectByType<GameFlowManager>();
        if (vrCanvas == null) vrCanvas = FindFirstObjectByType<VRCanvas>();
        Build();
    }

    void OnDestroy()
    {
        if (Paused) { AudioListener.pause = false; Paused = false; }
    }

    void Update()
    {
        if (armed != null && Time.unscaledTime - armedAt >= confirmSeconds) { armed = null; ResetConfirmLabels(); }
        bool pressed = VRPlayerRig.IsActive && VRPlayerRig.Instance.MenuPressed;
        Keyboard k = Keyboard.current;
        if (k != null && (k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame)) pressed = true;
        if (!pressed) return;

        if (Paused) Resume();
        else if (CanPause) Pause();
    }

    /// <summary>主選單或結束畫面開著時不能暫停。</summary>
    public bool CanPause
    {
        get
        {
            if (flow == null) return true;
            if (flow.GameOverShown) return false;
            return flow.startPanel == null || !flow.startPanel.activeInHierarchy;
        }
    }

    public void Pause()
    {
        if (Paused || panel == null) return;
        Paused = true;
        savedTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        AudioListener.pause = true;

        disabled.Clear();
        if (flow != null)
            foreach (MonoBehaviour m in flow.playerControlScripts)
                if (m != null && m.enabled) { m.enabled = false; disabled.Add(m); }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        RefreshLabels();
        panel.transform.SetAsLastSibling();  // 蓋在教學與提示文字上面
        panel.SetActive(true);
        if (PausedChanged != null) PausedChanged();
    }

    public void Resume()
    {
        if (!Paused) return;
        armed = null;
        ResetConfirmLabels();
        Paused = false;
        panel.SetActive(false);
        Time.timeScale = savedTimeScale;
        AudioListener.pause = false;
        foreach (MonoBehaviour m in disabled) if (m != null) m.enabled = true;
        disabled.Clear();

        if (!VRPlayerRig.IsActive)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        if (PausedChanged != null) PausedChanged();
    }

    // 第一次按只把字改成「再按一次：…」，3 秒內再按才真的執行
    private void Confirm(string key, Text label, string zh, string en, System.Action action)
    {
        if (!confirmDestructive || (armed == key && Time.unscaledTime - armedAt < confirmSeconds))
        {
            armed = null;
            ResetConfirmLabels();
            action();
            return;
        }
        armed = key;
        armedAt = Time.unscaledTime;
        ResetConfirmLabels();
        LocalizedText.Set(label, confirmPrefix + zh, confirmPrefixEn + en);
    }

    private void ResetConfirmLabels()
    {
        LocalizedText.Set(restartText, restartLabel, restartLabelEn);
        LocalizedText.Set(lobbyText, lobbyLabel, lobbyLabelEn);
    }

    private void Restart()
    {
        Unfreeze();
        flow.OnStartGameButtonClick();
    }

    private void BackToLobby()
    {
        Unfreeze();
        flow.OnBackToMainMenuButtonClick();
    }

    private void Unfreeze()
    {
        Paused = false;
        AudioListener.pause = false;
        Time.timeScale = 1f;
    }

    // ---------- 介面 ----------

    private void Build()
    {
        if (stylePanel == null) return;
        Button template = stylePanel.GetComponentInChildren<Button>(true);
        Text titleTemplate = null;
        foreach (Text t in stylePanel.GetComponentsInChildren<Text>(true))
            if (template == null || !t.transform.IsChildOf(template.transform)) { titleTemplate = t; break; }

        panel = new GameObject("PausePanel", typeof(RectTransform));
        panel.transform.SetParent(stylePanel.transform.parent, false);
        RectTransform rt = (RectTransform)panel.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        Image bg = panel.AddComponent<Image>();
        Image styleBg = stylePanel.GetComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.82f);
        if (styleBg != null) { bg.sprite = styleBg.sprite; bg.material = styleBg.material; }

        if (titleTemplate != null)
        {
            Text t = Instantiate(titleTemplate, panel.transform);
            t.gameObject.name = "Title";
            LocalizedText.Set(t, title, titleEn);
            ((RectTransform)t.transform).anchoredPosition = new Vector2(0f, 400f);
        }

        bool vr = VRPlayerRig.IsActive;
        float y = 260f;
        AddButton(template, "Resume", resumeLabel, resumeLabelEn, ref y, Resume);
        if (vr)
        {
            vignetteText = AddButton(template, "Vignette", "", "", ref y, () => { VRComfortVignette.Enabled = !VRComfortVignette.Enabled; RefreshLabels(); });
            comfortText = AddButton(template, "Comfort", "", "", ref y, () => { ComfortSettings.On = !ComfortSettings.On; RefreshLabels(); });
        }
        AddButton(template, "Language", Lang.ButtonZh, Lang.ButtonEn, ref y, Lang.Toggle);
        restartText = AddButton(template, "Restart", restartLabel, restartLabelEn, ref y, () => Confirm("restart", restartText, restartLabel, restartLabelEn, Restart));
        lobbyText = AddButton(template, "Lobby", lobbyLabel, lobbyLabelEn, ref y, () => Confirm("lobby", lobbyText, lobbyLabel, lobbyLabelEn, BackToLobby));

        if (titleTemplate != null)
        {
            Text hint = Instantiate(titleTemplate, panel.transform);
            hint.gameObject.name = "Controls";
            LocalizedText.Set(hint, vr ? controlsHintVR : controlsHintDesktop, vr ? controlsHintVREn : controlsHintDesktopEn);
            hint.fontSize = 46;
            hint.color = new Color(1f, 1f, 1f, 0.8f);
            RectTransform hr = (RectTransform)hint.transform;
            hr.sizeDelta = new Vector2(1800f, 160f);
            hr.anchoredPosition = new Vector2(0f, y - 40f);
        }

        panel.SetActive(false);
        if (vrCanvas != null) vrCanvas.AddMenuPanel(panel);
    }

    private Text AddButton(Button template, string key, string zh, string en, ref float y, UnityEngine.Events.UnityAction action)
    {
        Button b = Instantiate(template, panel.transform);
        b.onClick = new Button.ButtonClickedEvent();
        b.onClick.AddListener(action);
        b.gameObject.SetActive(true);
        RectTransform r = (RectTransform)b.transform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(980f, 100f);
        r.anchoredPosition = new Vector2(0f, y);
        y -= 118f;
        Text t = b.GetComponentInChildren<Text>(true);
        if (t != null) { LocalizedText.Set(t, zh, en); t.fontSize = 54; }
        b.gameObject.name = "Pause_" + key;
        return t;
    }

    private void RefreshLabels()
    {
        VRComfortVignette.WriteLabel(vignetteText);
        ComfortSettings.WriteLabel(comfortText);
    }
}
