using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameFlowManager : MonoBehaviour
{
    [Header("UI 面板設定")]
    [Tooltip("開始遊戲的 Panel")]
    public GameObject startPanel;
    [Tooltip("遊戲結束的 Panel")]
    public GameObject gameOverPanel;

    [Header("玩家操作控制")]
    [Tooltip("請把玩家物件身上所有控制移動、視角、互動的腳本拖進這個清單")]
    public MonoBehaviour[] playerControlScripts;

    [Header("結局轉場")]
    [Tooltip("結局後結束畫面淡入的秒數")]
    public float endingPanelFadeSeconds = 2.5f;
    [Tooltip("結局文字出現後，再過幾秒才顯示按鈕")]
    public float endingButtonDelay = 2.5f;

    // 使用 static 變數，讓場景重新載入後依然能記住「是否為重置後直接開始」
    private static bool isRestarting = false;

    /// <summary>目前在大廳（主選單／新手教學），還沒開始正式遊戲。</summary>
    public static bool InLobby { get; private set; }

    /// <summary>結束畫面是否開著。</summary>
    public bool GameOverShown { get { return gameOverPanel != null && gameOverPanel.activeInHierarchy; } }

    void Start()
    {
        // 確保結束畫面一開始是隱藏的
        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        if (isRestarting)
        {
            // 【狀態 B：剛按下開始按鈕重置完畢】
            isRestarting = false; // 恢復預設狀態，下次回到主畫面才會再次顯示開始UI
            InLobby = false;
            if (startPanel != null) startPanel.SetActive(false);
            
            SetPlayerControl(true); // 開啟玩家所有操作
            Time.timeScale = 1f;    // 確保遊戲時間正常流動
        }
        else
        {
            // 【狀態 A：剛啟動遊戲，或從結束畫面回到主畫面】
            InLobby = true;
            if (startPanel != null) startPanel.SetActive(true);
            
            SetPlayerControl(false); // 停用玩家底下所有操作
            Time.timeScale = 0f;     // 暫停整個場景（避免鬼在主畫面時就跑過來）
        }
    }

    // 綁定在「開始遊戲按鈕」的 OnClick 事件
    public void OnStartGameButtonClick()
    {
        // 標記為重置狀態，接著重新載入當前場景，達到「整個場景重置一遍」的效果
        isRestarting = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // 綁定在「退出遊戲按鈕 / 圖片」的 OnClick 事件
    public void OnQuitGameButtonClick()
    {
        Debug.Log("執行退出遊戲");
        Application.Quit();

        // 讓你在 Unity 編輯器測試時也能直接停止播放
        #if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
        #endif
    }

    // 綁定在「結束畫面的回到主畫面按鈕」的 OnClick 事件
    public void OnBackToMainMenuButtonClick()
    {
        isRestarting = false;
        Time.timeScale = 1f;
        // 重新載入場景並回到顯示 StartPanel 的初始狀態
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // 當玩家死亡或過關時，由其他腳本呼叫此方法來顯示結束畫面
    public void TriggerGameOver()
    {
        SetPlayerControl(false); // 停用玩家操作
        Time.timeScale = 0f;     // 暫停遊戲

        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);
    }

    /// <summary>通關：結束畫面從黑暗中慢慢浮現，文字先出現，按鈕晚一點才出現。</summary>
    public void TriggerEnding()
    {
        TriggerGameOver();
        if (gameOverPanel != null) StartCoroutine(EndingReveal());
    }

    private IEnumerator EndingReveal()
    {
        CanvasGroup group = gameOverPanel.GetComponent<CanvasGroup>();
        if (group == null) group = gameOverPanel.AddComponent<CanvasGroup>();
        Button[] buttons = gameOverPanel.GetComponentsInChildren<Button>(true);
        foreach (Button b in buttons) b.gameObject.SetActive(false);

        group.alpha = 0f;
        for (float t = 0f; t < endingPanelFadeSeconds; t += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.SmoothStep(0f, 1f, t / endingPanelFadeSeconds);
            yield return null;
        }
        group.alpha = 1f;

        for (float t = 0f; t < endingButtonDelay; t += Time.unscaledDeltaTime) yield return null;
        foreach (Button b in buttons) b.gameObject.SetActive(true);
    }

    // 統一開關玩家操作腳本與滑鼠游標顯示
    public void SetPlayerControl(bool isEnabled)
    {
        foreach (var script in playerControlScripts)
        {
            if (script != null)
                script.enabled = isEnabled;
        }

        // 如果是第一人稱/第三人稱視角需要鎖定滑鼠，顯示 UI 時自動解鎖滑鼠
        if (isEnabled)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
