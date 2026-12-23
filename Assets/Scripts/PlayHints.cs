using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 遊玩中的提示：開場的操作提醒、找不到東西太久時的暗示（附近的東西會發出聲音）、
/// 追逐開始時告訴玩家往哪裡逃。不直接寫出要找什麼。
/// 所有文字與秒數都是欄位，可以直接在 Inspector 修改。
/// </summary>
public class PlayHints : MonoBehaviour
{
    [Header("系統引用")]
    public LevelCollectManager level;
    public ChaseEventManager chase;
    public Transform player;
    [Tooltip("複製樣式用的進度文字")]
    public Text hudText;
    [Tooltip("東西發出的呼喚聲")]
    public AudioClip callSound;

    [Header("開場")]
    [Tooltip("遊戲開始時是否顯示操作說明（大廳已經有教學，預設關閉）")]
    public bool showControlsOnStart = false;
    public float openingDelay = 1.5f;
    public float openingSeconds = 7f;
    [TextArea] public string openingVR = "左搖桿走路・右搖桿轉向・A 跳躍\n伸手碰觸可以撿東西・選單鍵暫停";
    [TextArea] public string openingDesktop = "WASD 走路・滑鼠看・空白鍵跳躍\n碰到就能撿起來・Esc 暫停";
    [TextArea] public string openingVREn = "Left stick to walk, right stick to turn, A to jump\nReach out and touch things to pick them up. Menu button to pause";
    [TextArea] public string openingDesktopEn = "WASD to walk, mouse to look, Space to jump\nTouch things to pick them up. Esc to pause";

    [Header("找不到東西時")]
    [Tooltip("在同一個房間超過幾秒沒撿到東西，就給提示")]
    public float stuckSeconds = 70f;
    [Tooltip("之後每隔幾秒，附近的東西再發出一次聲音")]
    public float callEvery = 40f;
    [TextArea] public string stuckVR = "仔細聽……附近有東西在叫你";
    [TextArea] public string stuckDesktop = "仔細聽……附近有東西在叫你";
    [TextArea] public string stuckEn = "Listen... something nearby is calling you";
    [Tooltip("霧散開後太久沒前進的提示")]
    public float fogWaitSeconds = 35f;
    [TextArea] public string fogHint = "霧散開的地方，可以通過了";
    [TextArea] public string fogHintEn = "The fog is gone. You can pass through now";

    [Header("最後的房間（房子）")]
    [Tooltip("走進最後的房間後，告訴玩家要進到房子裡")]
    [TextArea] public string houseHint = "走進那間房子";
    [TextArea] public string houseHintEn = "Go inside the house";
    public int houseHintSize = 60;
    [Tooltip("走進房間後過幾秒出現")]
    public float houseHintDelay = 1.5f;
    public float houseHintSeconds = 8f;
    [Tooltip("還沒進房子的話，每隔幾秒再提醒一次")]
    public float houseHintEvery = 20f;

    [Header("追逐")]
    [Tooltip("鬼現身那一刻的大字")]
    [TextArea] public string fleeHint = "快逃！";
    [TextArea] public string fleeHintEn = "RUN!";
    public int fleeHintSize = 120;
    [Tooltip("大字的高度（負的在畫面中間偏下，不會蓋住鬼的臉）")]
    public float fleeHintY = -250f;
    [Tooltip("被抓到的驚嚇畫面出現時把提示藏起來")]
    public Jumpscare jumpscare;
    public float chaseHintDelay = 2.5f;
    [Tooltip("有發光腳印時改用這句")]
    public ChaseFootprints footprints;
    [TextArea] public string chaseHintFootprints = "跟著發光的光點\n逃回最一開始的房間！";
    [TextArea] public string chaseHint = "逃回最一開始的房間！";
    [TextArea] public string safeHint = "……回到房間中間";
    [TextArea] public string chaseHintFootprintsEn = "Follow the glowing lights\nback to the very first room!";
    [TextArea] public string chaseHintEn = "Run back to the very first room!";
    [TextArea] public string safeHintEn = "...Go to the middle of the room";

    public string Current { get { return text != null && text.gameObject.activeSelf ? text.text : ""; } }

    private Text text;
    private Coroutine showing;
    private float roomTimer, callTimer, fogTimer;
    private float houseTimer;
    private bool stuckShown, fogShown, chaseShown, safeShown;

    void Start()
    {
        if (GameFlowManager.InLobby || level == null) { enabled = false; return; }
        BuildText();
        level.ItemCollected += OnCollected;
        level.RoomEntered += OnRoomEntered;
        if (chase != null) chase.FleeWarningStarted += OnFleeWarning;
        if (showControlsOnStart) StartCoroutine(Opening());
    }

    void OnDestroy()
    {
        if (level == null) return;
        level.ItemCollected -= OnCollected;
        level.RoomEntered -= OnRoomEntered;
        if (chase != null) chase.FleeWarningStarted -= OnFleeWarning;
    }

    // 鬼現身：先用大字叫玩家逃，轉身之後再告訴他往哪裡逃
    private void OnFleeWarning()
    {
        chaseShown = true;
        StartCoroutine(FleeThenWhere());
    }

    private IEnumerator FleeThenWhere()
    {
        float look = chase.fleeLookSeconds + 0.6f;
        Show(fleeHint, fleeHintEn, look + 0.3f, fleeHintSize, fleeHintY);
        yield return new WaitForSeconds(look + 0.3f);
        bool prints = footprints != null && footprints.isActiveAndEnabled && footprints.FootprintCount > 0;
        Show(prints ? chaseHintFootprints : chaseHint, prints ? chaseHintFootprintsEn : chaseHintEn, 6f);
    }

    private IEnumerator Opening()
    {
        yield return new WaitForSeconds(openingDelay);
        Show(VRPlayerRig.IsActive ? openingVR : openingDesktop, VRPlayerRig.IsActive ? openingVREn : openingDesktopEn, openingSeconds);
    }

    private void OnCollected(int room, int count, int total) { roomTimer = 0f; callTimer = 0f; stuckShown = false; }
    private void OnRoomEntered(int room) { roomTimer = 0f; callTimer = 0f; stuckShown = false; fogTimer = 0f; fogShown = false; }

    void Update()
    {
        if (text != null) text.enabled = !PauseMenu.Paused && (jumpscare == null || !jumpscare.Playing);
        if (PauseMenu.Paused) return;
        bool chaseOn = chase != null && chase.ChaseStarted;

        if (!chaseOn && level.CurrentStage < level.stages.Count)
        {
            if (level.WaitingForNextRoom)
            {
                fogTimer += Time.deltaTime;
                if (!fogShown && fogTimer > fogWaitSeconds) { fogShown = true; Show(fogHint, fogHintEn, 6f); }
            }
            else
            {
                roomTimer += Time.deltaTime;
                if (roomTimer > stuckSeconds)
                {
                    if (!stuckShown) { stuckShown = true; Show(VRPlayerRig.IsActive ? stuckVR : stuckDesktop, stuckEn, 7f); callTimer = callEvery; }
                    callTimer += Time.deltaTime;
                    if (callTimer >= callEvery) { callTimer = 0f; CallFromNearest(); }
                }
            }
        }

        // 最後的房間：告訴玩家要進到房子裡，還沒進去就隔一陣子再提醒
        if (!chaseOn && level.InLastRoom)
        {
            float before = houseTimer;
            houseTimer += Time.deltaTime;
            float next = before <= houseHintDelay ? houseHintDelay : houseHintDelay + Mathf.Ceil((before - houseHintDelay) / houseHintEvery) * houseHintEvery;
            if (before <= next && houseTimer > next) Show(houseHint, houseHintEn, houseHintSeconds, houseHintSize, -330f);
        }

        if (chase != null)
        {
            if (!chaseShown && chase.IsRedPhase && !chase.fleeWarning) { chaseShown = true; StartCoroutine(Delayed(chaseHint, chaseHintEn, chaseHintDelay, 6f)); }
            if (!safeShown && chase.BackHome && !chase.IsRedPhase) { safeShown = true; StartCoroutine(Delayed(safeHint, safeHintEn, 3f, 6f)); }
        }
    }

    private IEnumerator Delayed(string zh, string en, float delay, float seconds)
    {
        yield return new WaitForSeconds(delay);
        Show(zh, en, seconds);
    }

    // 目前房間裡最近的那個東西發出聲音（3D 音效，玩家可以循聲找到）
    private void CallFromNearest()
    {
        if (callSound == null) return;
        int room = level.CurrentStage;
        if (room < 0 || room >= level.stages.Count) return;
        CollectibleItem best = null;
        float bestD = float.MaxValue;
        foreach (CollectibleItem c in level.stages[room].collectibles)
        {
            if (c == null || !c.gameObject.activeInHierarchy) continue;
            float d = Vector3.Distance(c.transform.position, player.position);
            if (d < bestD) { bestD = d; best = c; }
        }
        if (best == null) return;
        GameObject go = new GameObject("ItemCall");
        go.transform.position = best.transform.position + Vector3.up * 0.3f;
        AudioSource s = go.AddComponent<AudioSource>();
        s.clip = callSound;
        s.spatialBlend = 1f;
        s.minDistance = 1.5f;
        s.maxDistance = 25f;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.pitch = 1.35f * Random.Range(0.95f, 1.05f);
        s.volume = 0.6f;
        s.Play();
        Destroy(go, callSound.length / s.pitch + 0.2f);
    }

    // ---------- 顯示 ----------

    public void Show(string zh, string en, float seconds) { Show(zh, en, seconds, 46, -330f); }

    public void Show(string zh, string en, float seconds, int size, float y)
    {
        if (text == null) return;
        if (showing != null) StopCoroutine(showing);
        showing = StartCoroutine(ShowRoutine(zh, en, seconds, size, y));
    }

    private IEnumerator ShowRoutine(string zh, string en, float seconds, int size, float y)
    {
        text.fontSize = size;
        ((RectTransform)text.transform).anchoredPosition = new Vector2(0f, y);
        LocalizedText.Set(text, zh, en);
        text.gameObject.SetActive(true);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float a = Mathf.Min(1f, t / 0.4f, (seconds - t) / 0.6f);
            Color c = text.color; c.a = Mathf.Clamp01(a) * 0.92f; text.color = c;
            yield return null;
        }
        text.gameObject.SetActive(false);
        showing = null;
    }

    private void BuildText()
    {
        if (hudText == null) return;
        text = Instantiate(hudText, hudText.transform.parent);
        text.gameObject.name = "HintText";
        text.fontSize = 46;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.color = new Color(1f, 1f, 1f, 0f);
        RectTransform r = (RectTransform)text.transform;
        r.sizeDelta = new Vector2(1600f, 220f);
        r.anchoredPosition = new Vector2(0f, -330f);
        TextOutline.Apply(text);
        TextOutline.Apply(hudText);
        text.gameObject.SetActive(false);
    }
}
