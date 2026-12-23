using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 遊玩大廳與新手教學。
/// 開啟遊戲（或回到主畫面）時，玩家站在一個安靜的暗房間裡，主選單浮在眼前；
/// 選「新手教學」可以在這個房間裡一步一步練習操作，完成後回到主選單。
/// 所有提示文字都是欄位，可以直接在 Inspector 修改。
/// </summary>
[DefaultExecutionOrder(100)]
public class LobbyTutorial : MonoBehaviour
{
    [Header("系統引用")]
    public GameFlowManager flow;
    public LevelCollectManager level;
    public Transform player;
    [Tooltip("遊戲中的進度文字，大廳裡隱藏")]
    public Text hudText;
    [Tooltip("複製樣式用的主選單按鈕")]
    public Button startButton;
    [Tooltip("主選單上原本的「縮小視野」按鈕")]
    public RectTransform vignetteButton;

    [Header("大廳房間")]
    public Vector3 origin = new Vector3(0f, -80f, 0f);
    public Material wallMaterial;
    public Material floorMaterial;
    public Color lampColor = new Color(1f, 0.78f, 0.55f);
    [Tooltip("大廳裡的鏡子，玩家可以看到自己扮演的主角（留空 = 沒有鏡子）")]
    public Material mirrorMaterial;
    public Material mirrorFrameMaterial;

    [Header("文字（可以直接改）")]
    public string tutorialButtonLabel = "新手教學";
    public string stepDoneText = "很好！";
    public string finishedText = "教學完成！\n在正式遊戲裡，伸手碰觸奇怪的東西就能撿起來。\n準備好了，就按「開始遊戲」。";
    [TextArea] public string[] vrSteps =
    {
        "轉頭看看四周",
        "推左搖桿，往前走幾步",
        "推右搖桿左右轉向",
        "按右手把的 A 鍵跳躍",
        "伸手碰觸台子上的東西，把它撿起來",
        "按左手把的選單鍵暫停\n再按一次繼續",
    };
    [TextArea] public string[] desktopSteps =
    {
        "移動滑鼠看看四周",
        "用 W A S D 走幾步",
        "",
        "按空白鍵跳躍",
        "走到台子旁邊，把上面的東西撿起來",
        "按 Esc 暫停，再按一次繼續",
    };

    [Header("英文")]
    public string tutorialButtonLabelEn = "Tutorial";
    public string stepDoneTextEn = "Good!";
    public string finishedTextEn = "Tutorial complete!\nIn the real game, reach out and touch strange things to pick them up.\nWhen you are ready, press \"Start Game\".";
    [TextArea] public string[] vrStepsEn =
    {
        "Turn your head and look around",
        "Push the left stick and walk a few steps",
        "Push the right stick left or right to turn",
        "Press A on the right controller to jump",
        "Reach out, touch the thing on the stand and pick it up",
        "Press the menu button on the left controller to pause\nPress it again to continue",
    };
    [TextArea] public string[] desktopStepsEn =
    {
        "Move the mouse to look around",
        "Walk a few steps with W A S D",
        "",
        "Press Space to jump",
        "Walk up to the stand and pick up the thing on it",
        "Press Esc to pause, then press it again to continue",
    };

    public bool TutorialRunning { get; private set; }
    public int Step { get; private set; }
    public GameObject PracticeItem { get { return practiceItem; } }

    private Text tutorialText;
    private GameObject room, practiceItem;
    private Vector3 spawn;
    private bool pausedOnce, resumedAfterPause;

    void Start()
    {
        if (!GameFlowManager.InLobby || flow == null || player == null) { enabled = false; return; }

        BuildRoom();
        MoveToSpawn();
        if (hudText != null) hudText.gameObject.SetActive(false);
        BuildMenuButtons();
        PauseMenu.PausedChanged += OnPausedChanged;
    }

    void OnDestroy() { PauseMenu.PausedChanged -= OnPausedChanged; }

    private void OnPausedChanged()
    {
        if (tutorialText != null) tutorialText.enabled = !PauseMenu.Paused;
        if (!TutorialRunning) return;
        if (PauseMenu.Paused) pausedOnce = true;
        else if (pausedOnce) resumedAfterPause = true;
    }

    // ---------- 房間 ----------

    private void BuildRoom()
    {
        room = new GameObject("Lobby");
        room.transform.position = origin;
        float w = 9f, d = 11f, h = 3.6f, t = 0.3f;
        Box("Floor", new Vector3(0f, -t / 2f, 0f), new Vector3(w, t, d), floorMaterial != null ? floorMaterial : wallMaterial);
        Box("Ceiling", new Vector3(0f, h + t / 2f, 0f), new Vector3(w, t, d), wallMaterial);
        Box("WallN", new Vector3(0f, h / 2f, d / 2f + t / 2f), new Vector3(w, h, t), wallMaterial);
        Box("WallS", new Vector3(0f, h / 2f, -d / 2f - t / 2f), new Vector3(w, h, t), wallMaterial);
        Box("WallE", new Vector3(w / 2f + t / 2f, h / 2f, 0f), new Vector3(t, h, d), wallMaterial);
        Box("WallW", new Vector3(-w / 2f - t / 2f, h / 2f, 0f), new Vector3(t, h, d), wallMaterial);

        // 練習用的台子和東西
        Vector3 pedestal = new Vector3(0f, 0f, 1.6f);
        Box("Pedestal", pedestal + Vector3.up * 0.3f, new Vector3(0.5f, 0.6f, 0.5f), wallMaterial);
        if (level != null && level.stages.Count > 0 && level.stages[0].collectibles.Count > 0)
        {
            CollectibleItem src = level.stages[0].collectibles[0];
            practiceItem = Instantiate(src.gameObject, room.transform);
            practiceItem.name = "PracticeItem";
            foreach (CollectibleItem c in practiceItem.GetComponentsInChildren<CollectibleItem>(true)) Destroy(c);
            foreach (Collider c in practiceItem.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            practiceItem.transform.position = origin + pedestal + Vector3.up * 0.62f;
            practiceItem.transform.rotation = Quaternion.Euler(0f, 180f, 0f) * src.transform.rotation;
            practiceItem.SetActive(false);
        }

        // 一面鏡子，轉頭就能看到主角的樣子
        if (mirrorMaterial != null)
        {
            Vector3 at = new Vector3(1.75f, 0f, -0.5f), eye = new Vector3(0f, 0f, -1.6f);
            PlanarMirror.Create(room.transform, origin + at, eye - at, new Vector2(0.9f, 1.5f), mirrorMaterial, mirrorFrameMaterial != null ? mirrorFrameMaterial : wallMaterial);
        }

        // 一盞暖色吊燈，房間其他地方很暗
        GameObject lamp = new GameObject("LobbyLamp");
        lamp.transform.SetParent(room.transform, false);
        lamp.transform.localPosition = new Vector3(0f, h - 0.4f, 0.6f);
        Light l = lamp.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = lampColor;
        l.range = 7f;
        l.intensity = 1.6f;
        l.shadows = LightShadows.None;

        spawn = origin + new Vector3(0f, 0.95f, -1.6f);
    }

    private void Box(string name, Vector3 local, Vector3 size, Material m)
    {
        GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        b.name = name;
        b.transform.SetParent(room.transform, false);
        b.transform.localPosition = local;
        b.transform.localScale = size;
        if (m != null) b.GetComponent<Renderer>().sharedMaterial = m;
    }

    private void MoveToSpawn()
    {
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.SetPositionAndRotation(spawn, Quaternion.identity);
        if (cc != null) cc.enabled = true;
        FPSController fps = player.GetComponent<FPSController>();
        if (fps != null) fps.SnapCamera();
        if (VRPlayerRig.IsActive) VRPlayerRig.Instance.AlignToPlayer();
    }

    // ---------- 主選單按鈕 ----------

    private void BuildMenuButtons()
    {
        if (startButton == null) return;
        RectTransform start = (RectTransform)startButton.transform;
        Vector2 basePos = start.anchoredPosition;
        start.anchoredPosition = basePos + new Vector2(0f, 140f);

        Button tutorial = Clone(startButton, tutorialButtonLabel, tutorialButtonLabelEn, basePos + new Vector2(0f, 0f), StartTutorial);
        tutorial.name = "TutorialButton";

        float y = basePos.y - 130f;
        Vector2 smallSize = vignetteButton != null ? vignetteButton.sizeDelta : new Vector2(900f, 100f);
        if (vignetteButton != null) { vignetteButton.anchoredPosition = new Vector2(basePos.x, y); y -= 115f; }
        if (VRPlayerRig.IsActive)
        {
            Button comfort = Clone(startButton, "", "", new Vector2(basePos.x, y), ToggleComfort);
            comfort.name = "ComfortToggle";
            ((RectTransform)comfort.transform).sizeDelta = smallSize;
            comfortLabel = comfort.GetComponentInChildren<Text>(true);
            if (comfortLabel != null) { comfortLabel.fontSize = 48; ComfortSettings.WriteLabel(comfortLabel); }
            y -= 115f;
        }
        else y = basePos.y - 130f; // 電腦版沒有上面兩個 VR 選項

        Button language = Clone(startButton, Lang.ButtonZh, Lang.ButtonEn, new Vector2(basePos.x, y), Lang.Toggle);
        language.name = "LanguageToggle";
        ((RectTransform)language.transform).sizeDelta = smallSize;
        Text languageLabel = language.GetComponentInChildren<Text>(true);
        if (languageLabel != null) languageLabel.fontSize = 48;
    }

    private Button Clone(Button template, string zh, string en, Vector2 pos, UnityEngine.Events.UnityAction action)
    {
        Button b = Instantiate(template, template.transform.parent);
        b.onClick = new Button.ButtonClickedEvent();
        b.onClick.AddListener(action);
        ((RectTransform)b.transform).anchoredPosition = pos;
        LocalizedText.Set(b.GetComponentInChildren<Text>(true), zh, en);
        return b;
    }

    private Text comfortLabel;

    private void ToggleComfort()
    {
        ComfortSettings.On = !ComfortSettings.On;
        ComfortSettings.WriteLabel(comfortLabel);
    }

    // ---------- 教學 ----------

    public void StartTutorial()
    {
        if (TutorialRunning) return;
        StartCoroutine(TutorialRoutine());
    }

    private IEnumerator TutorialRoutine()
    {
        TutorialRunning = true;
        bool vr = VRPlayerRig.IsActive;
        string[] steps = vr ? vrSteps : desktopSteps, stepsEn = vr ? vrStepsEn : desktopStepsEn;

        flow.startPanel.SetActive(false);
        Time.timeScale = 1f;
        flow.SetPlayerControl(true);
        MoveToSpawn();
        if (practiceItem != null) practiceItem.SetActive(true);
        EnsureText();

        int count = 0, shown = 0;
        foreach (string st in steps) if (!string.IsNullOrEmpty(st)) count++;
        for (Step = 0; Step < steps.Length; Step++)
        {
            if (string.IsNullOrEmpty(steps[Step])) continue;
            shown++;
            string en = Step < stepsEn.Length ? stepsEn[Step] : "";
            Show(steps[Step] + "\n<size=34>（" + shown + " / " + count + "）</size>",
                 string.IsNullOrEmpty(en) ? "" : en + "\n<size=34>(" + shown + " / " + count + ")</size>");
            yield return StartCoroutine(WaitForStep(Step, vr));
            Show(stepDoneText, stepDoneTextEn);
            Chime();
            yield return new WaitForSeconds(0.9f);
        }

        Show(finishedText, finishedTextEn);
        yield return new WaitForSeconds(4f);
        Show("", "");
        TutorialRunning = false;
        if (practiceItem != null) practiceItem.SetActive(false);

        // 回到主選單
        MoveToSpawn();
        flow.SetPlayerControl(false);
        Time.timeScale = 0f;
        flow.startPanel.SetActive(true);
    }

    private IEnumerator WaitForStep(int step, bool vr)
    {
        Transform head = vr ? VRPlayerRig.Instance.headCamera.transform : player;
        switch (step)
        {
            case 0: // 看四周
            {
                float total = 0f, last = Yaw(head, vr);
                while (total < 100f) { yield return null; float y = Yaw(head, vr); total += Mathf.Abs(Mathf.DeltaAngle(last, y)); last = y; }
                break;
            }
            case 1: // 走路
            {
                Vector3 start = player.position;
                while (Flat(player.position - start).magnitude < 1.2f) yield return null;
                break;
            }
            case 2: // 右搖桿轉向
            {
                float startTurn = VRPlayerRig.Instance.TurnedDegrees;
                while (VRPlayerRig.Instance.TurnedDegrees - startTurn < 55f) yield return null;
                break;
            }
            case 3: // 跳
            {
                float floor = player.position.y;
                while (player.position.y - floor < 0.15f) { floor = Mathf.Min(floor, player.position.y); yield return null; }
                break;
            }
            case 4: // 撿東西
            {
                while (practiceItem != null && practiceItem.activeSelf && !Touching(vr)) yield return null;
                if (practiceItem != null) practiceItem.SetActive(false);
                if (VRPlayerRig.IsActive) VRPlayerRig.Rumble(0.5f, 0.1f);
                break;
            }
            case 5: // 暫停再繼續
            {
                pausedOnce = resumedAfterPause = false;
                while (!resumedAfterPause) yield return null;
                break;
            }
        }
    }

    private bool Touching(bool vr)
    {
        Vector3 p = practiceItem.transform.position;
        if (vr)
            foreach (GameObject hand in VRPlayerRig.Instance.hands)
                if (hand != null && Vector3.Distance(hand.transform.position, p) < 0.22f) return true;
        return Flat(player.position - p).magnitude < 0.75f;
    }

    private static float Yaw(Transform t, bool vr)
    {
        if (vr) return VRPlayerRig.Instance.HeadYaw;
        return t.eulerAngles.y;
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    private void Chime()
    {
        if (level == null || level.collectSound == null) return;
        AudioSource s = GetComponent<AudioSource>();
        if (s == null) s = gameObject.AddComponent<AudioSource>();
        s.pitch = 1.25f;
        s.PlayOneShot(level.collectSound, 0.6f);
    }

    private void EnsureText()
    {
        if (tutorialText != null || hudText == null) return;
        tutorialText = Instantiate(hudText, hudText.transform.parent);
        tutorialText.gameObject.name = "TutorialText";
        tutorialText.gameObject.SetActive(true);
        tutorialText.supportRichText = true;
        tutorialText.fontSize = 60;
        tutorialText.alignment = TextAnchor.MiddleCenter;
        tutorialText.horizontalOverflow = HorizontalWrapMode.Wrap;
        tutorialText.verticalOverflow = VerticalWrapMode.Overflow;
        RectTransform r = (RectTransform)tutorialText.transform;
        r.sizeDelta = new Vector2(1700f, 400f);
        r.anchoredPosition = new Vector2(0f, 150f);
        TextOutline.Apply(tutorialText);
    }

    private void Show(string zh, string en) { LocalizedText.Set(tutorialText, zh, en); }
}
