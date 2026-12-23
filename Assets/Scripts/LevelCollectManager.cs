using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI; // 支援傳統 UI Text
using TMPro;          // 支援 TextMeshPro (新版 Unity 預設)

public class LevelCollectManager : MonoBehaviour
{
    [System.Serializable]
    public class StageData
    {
        public string stageName = "第一大關";
        [Tooltip("英文的關卡名")]
        public string stageNameEn = "";
        [Tooltip("拖入這一關的所有收集物")]
        public List<CollectibleItem> collectibles = new List<CollectibleItem>();
        [Tooltip("拖入這一關阻擋玩家的空氣牆物件")]
        public GameObject fogBarrier;
        
        [HideInInspector] public int collectedCount = 0;
        [HideInInspector] public bool isCleared = false;
    }

    [Header("關卡清單設定")]
    public List<StageData> stages = new List<StageData>();

    [Header("UI 進度顯示 (擇一拖入即可)")]
    [Tooltip("若使用 TextMeshPro 請拖入此欄位")]
    public TMP_Text progressTMPText;
    [Tooltip("若使用舊版 Legacy Text 請拖入此欄位")]
    public Text progressLegacyText;
    [Tooltip("顯示格式：{0}=關卡名, {1}=已收集數, {2}=總數")]
    public string displayFormat = "{0} 進度：{1} / {2}";
    [Tooltip("收集完當前關卡、尚未進入下一房間時的提示文字")]
    public string goNextRoomMessage = "前往下一房間";
    public string allClearMessage = "???";
    [Tooltip("英文")]
    public string goNextRoomMessageEn = "The fog has cleared. Keep going.";
    public string allClearMessageEn = "Something is watching you";
    [Tooltip("進度文字只在有變化時出現幾秒，之後淡掉，畫面上平常沒有字")]
    public bool autoHideProgress = true;
    public float progressShowSeconds = 5f;
    public float progressFadeSeconds = 1.2f;
    private string lastShownProgress;
    private float progressShownAt = -100f;

    [Header("玩家判定設定")]
    public string playerTag = "Player";

    [Header("音效設定")]
    [Tooltip("收集物品時播放的音效")]
    public AudioClip collectSound;
    [Tooltip("霧散開時，從那扇門的方向傳來的聲音（讓玩家知道路通了、往哪裡走）")]
    public AudioClip fogClearSound;
    [Range(0f, 1f)] public float fogClearVolume = 0.8f;
    [Tooltip("撿到東西時冒出的光點（Custom/GlowDecal 材質；空的就不冒）")]
    public Material pickupGlow;
    public Color pickupColor = new Color(1f, 0.92f, 0.6f, 1f);
    [Range(0f, 1f)] public float soundVolume = 1.0f;
    [Tooltip("每一關的音高，越後面越低沉")]
    public float[] collectPitch = { 1f, 0.9f, 0.76f, 0.58f };

    /// <summary>撿到收集物時通知（第幾關, 已收集數, 總數）</summary>
    public event System.Action<int, int, int> ItemCollected;
    /// <summary>玩家進入下一個房間時通知（第幾關）</summary>
    public event System.Action<int> RoomEntered;
    /// <summary>全部收集完，走進最後那個房間（房子那裡）時通知</summary>
    public event System.Action LastRoomEntered;
    /// <summary>已經走進最後那個房間</summary>
    public bool InLastRoom { get; private set; }

    [Header("霧散開的轉場")]
    [Tooltip("收集完後，霧慢慢散開的秒數")]
    public float fogFadeSeconds = 1.6f;

    /// <summary>目前進行到第幾個房間（全部完成時等於房間數）。</summary>
    public int CurrentStage { get { return currentStageIndex; } }
    /// <summary>這個房間已經收集完，正在等玩家走進下一個房間。</summary>
    public bool WaitingForNextRoom { get { return waitingForNextRoom; } }

    private AudioSource audioSource;
    private int currentStageIndex = 0;      // 追蹤目前進行到第幾大關
    private bool waitingForNextRoom = false; // 是否正在等待玩家走過空氣牆進入下一房間

    void Start()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }
        audioSource.playOnAwake = false;

        // 初始化所有收集物與空氣牆
        for (int i = 0; i < stages.Count; i++)
        {
            StageData stage = stages[i];
            stage.collectibles.RemoveAll(item => item == null);

            foreach (var item in stage.collectibles)
            {
                item.Initialize(this, i);
            }

            if (stage.fogBarrier != null)
            {
                // 自動掛載空氣牆觸發偵測腳本
                StageBarrierTrigger trigger = stage.fogBarrier.GetComponent<StageBarrierTrigger>();
                if (trigger == null)
                {
                    trigger = stage.fogBarrier.AddComponent<StageBarrierTrigger>();
                }
                trigger.Initialize(this, i);

                // 若該關卡沒有設定任何收集物，直接轉為可通過的觸發器
                if (stage.collectibles.Count == 0)
                {
                    ConvertBarrierToTrigger(stage.fogBarrier);
                    stage.isCleared = true;
                }
            }
        }

        // 找到第一個尚未通關的關卡並刷新 UI
        AdvanceToNextUnclearedStage();
        UpdateProgressUI();
    }

    public void OnItemCollected(int stageIndex, CollectibleItem item)
    {
        if (stageIndex < 0 || stageIndex >= stages.Count) return;

        StageData targetStage = stages[stageIndex];
        if (targetStage.isCleared) return;

        // 1. 播放收集音效
        if (collectSound != null)
        {
            audioSource.pitch = (stageIndex < collectPitch.Length ? collectPitch[stageIndex] : 1f) * Random.Range(0.96f, 1.04f);
            audioSource.PlayOneShot(collectSound, soundVolume);
        }

        // 2. 隱藏收集物並增加進度
        Renderer itemRenderer = item.GetComponentInChildren<Renderer>();
        PickupBurst.Play(itemRenderer != null ? itemRenderer.bounds.center : item.transform.position, pickupGlow, pickupColor);
        item.gameObject.SetActive(false);
        targetStage.collectedCount++;

        // 3. 檢查是否全數收集完畢
        if (targetStage.collectedCount >= targetStage.collectibles.Count)
        {
            ClearStage(targetStage, stageIndex);
        }

        // 4. 更新畫面 UI
        UpdateProgressUI();

        if (ItemCollected != null) ItemCollected(stageIndex, targetStage.collectedCount, targetStage.collectibles.Count);
    }

    private void ClearStage(StageData stage, int stageIndex)
    {
        stage.isCleared = true;

        // 空氣牆不關閉物件，而是隱藏視覺渲染並將 Collider 轉為 Trigger
        if (stage.fogBarrier != null)
        {
            ConvertBarrierToTrigger(stage.fogBarrier, fogFadeSeconds);
            if (VRPlayerRig.IsActive) VRPlayerRig.Rumble(0.3f, 0.3f); // 手把輕輕一震：有東西打開了
            if (fogClearSound != null)
            {
                GameObject go = new GameObject("FogClearSound");
                go.transform.position = stage.fogBarrier.transform.position;
                AudioSource src = go.AddComponent<AudioSource>();
                src.clip = fogClearSound;
                src.volume = fogClearVolume;
                src.spatialBlend = 1f;
                src.minDistance = 3f;
                src.maxDistance = 40f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.Play();
                Destroy(go, fogClearSound.length + 0.2f);
            }
        }

        // 若還有下一關，進入「等待前往下一房間」狀態；若已是最後一關則直接全破
        if (stageIndex + 1 < stages.Count)
        {
            waitingForNextRoom = true;
        }
        else
        {
            waitingForNextRoom = false;
            currentStageIndex = stages.Count;
        }
    }

    // 將空氣牆視覺隱藏，並把碰撞體改為觸發器 (Trigger)
    private void ConvertBarrierToTrigger(GameObject barrier, float fadeSeconds = 0f)
    {
        // 隱藏霧氣/牆面視覺效果 (保留 GameObject 啟用以偵測 OnTriggerEnter)
        MeshRenderer renderer = barrier.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            if (fadeSeconds > 0f && renderer.enabled && isActiveAndEnabled) StartCoroutine(FadeFog(renderer, fadeSeconds));
            else renderer.enabled = false;
        }

        // 支援 3D Collider
        Collider col3D = barrier.GetComponent<Collider>();
        if (col3D != null)
        {
            col3D.isTrigger = true;
        }

        // 支援 2D Collider
        Collider2D col2D = barrier.GetComponent<Collider2D>();
        if (col2D != null)
        {
            col2D.isTrigger = true;
        }
    }

    // 霧慢慢變淡後才消失（材質需要有 _Fade 參數）
    private System.Collections.IEnumerator FadeFog(Renderer renderer, float seconds)
    {
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        for (float t = 0f; t < seconds && renderer != null; t += Time.deltaTime)
        {
            renderer.GetPropertyBlock(block);
            block.SetFloat("_Fade", 1f - t / seconds);
            renderer.SetPropertyBlock(block);
            yield return null;
        }
        if (renderer != null) renderer.enabled = false;
    }

    // 當玩家穿過已轉為 Trigger 的空氣牆時呼叫
    public void OnPlayerEnterNextRoom(int clearedStageIndex)
    {
        // 穿過最後一道霧牆
        if (clearedStageIndex == stages.Count - 1 && currentStageIndex >= stages.Count && !InLastRoom)
        {
            InLastRoom = true;
            if (LastRoomEntered != null) LastRoomEntered();
            return;
        }

        // 確保是當前剛通關的那道空氣牆，且正在等待進入下一房間
        if (waitingForNextRoom && clearedStageIndex == currentStageIndex)
        {
            waitingForNextRoom = false;
            AdvanceToNextUnclearedStage();
            UpdateProgressUI();
            if (RoomEntered != null && currentStageIndex < stages.Count) RoomEntered(currentStageIndex);

            // 已經進入下一房間，可選擇關閉舊空氣牆避免重複觸發
            if (stages[clearedStageIndex].fogBarrier != null)
            {
                stages[clearedStageIndex].fogBarrier.SetActive(false);
            }
        }
    }

    // 自動推進到下一個未完成的關卡
    private void AdvanceToNextUnclearedStage()
    {
        for (int i = 0; i < stages.Count; i++)
        {
            if (!stages[i].isCleared)
            {
                currentStageIndex = i;
                return;
            }
        }
        currentStageIndex = stages.Count; // 全部通關
    }

    // 進度文字：內容一變就亮起來，幾秒後慢慢淡掉（暫停時一直顯示）
    void LateUpdate()
    {
        if (progressLegacyText == null) return;
        CanvasRenderer cr = progressLegacyText.canvasRenderer;
        if (!autoHideProgress || GameFlowManager.InLobby) { cr.SetAlpha(1f); return; }
        if (progressLegacyText.text != lastShownProgress) { lastShownProgress = progressLegacyText.text; progressShownAt = Time.unscaledTime; }
        if (PauseMenu.Paused) progressShownAt = Time.unscaledTime;
        float a = 1f - Mathf.Clamp01((Time.unscaledTime - progressShownAt - progressShowSeconds) / Mathf.Max(0.01f, progressFadeSeconds));
        cr.SetAlpha(a);
    }

    /// <summary>進度文字現在看得到多少（0~1，測試用）</summary>
    public float ProgressAlpha { get { return progressLegacyText != null ? progressLegacyText.canvasRenderer.GetAlpha() : 0f; } }

    // 更新 UI 文字顯示
    private void UpdateProgressUI()
    {
        string zh, en;

        if (currentStageIndex >= stages.Count)
        {
            zh = allClearMessage; en = allClearMessageEn;
        }
        else if (waitingForNextRoom)
        {
            zh = goNextRoomMessage; en = goNextRoomMessageEn;
        }
        else
        {
            StageData current = stages[currentStageIndex];
            string nameEn = string.IsNullOrEmpty(current.stageNameEn) ? current.stageName : current.stageNameEn;
            zh = string.Format(displayFormat, current.stageName, current.collectedCount, current.collectibles.Count);
            en = string.Format(displayFormat, nameEn, current.collectedCount, current.collectibles.Count);
        }

        if (progressTMPText != null) progressTMPText.text = Lang.Pick(zh, en);
        LocalizedText.Set(progressLegacyText, zh, en);
    }
}
