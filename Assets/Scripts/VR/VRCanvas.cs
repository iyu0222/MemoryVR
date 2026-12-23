using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// VR 模式下把原本的螢幕 UI 改成浮在眼前的面板，並在選單開啟時顯示手把射線。
/// 沒有接頭盔時不做任何事，UI 維持原樣。
/// </summary>
[RequireComponent(typeof(Canvas))]
public class VRCanvas : MonoBehaviour
{
    [Tooltip("需要用手把點選的面板（開始、結束畫面）")]
    public GameObject[] menuPanels;
    [Tooltip("左右手的 UI 射線物件")]
    public GameObject[] uiRays;
    [Tooltip("面板距離眼睛幾公尺（會依玩家縮放換算）")]
    public float distance = 2f;
    [Tooltip("面板寬度幾公尺")]
    public float width = 2.4f;
    [Tooltip("遊玩中 UI 跟上視線所需的大約秒數（越大越慢、越平順）")]
    public float followSmoothTime = 0.35f;
    [Tooltip("視線偏離 UI 超過這個角度，UI 才開始跟過來（避免一直晃動）")]
    public float followDeadZone = 12f;
    [Tooltip("選單偏離視線超過這個角度，就平順地移回眼前")]
    public float menuRecenterAngle = 40f;
    [Tooltip("在大廳時的角度：要大一點，玩家轉頭看旁邊的鏡子時，選單才不會跟過來擋住")]
    public float lobbyRecenterAngle = 80f;
    [Tooltip("選單移回眼前所需的大約秒數")]
    public float menuSmoothTime = 0.25f;

    /// <summary>需要用手把點選的面板；暫停選單等程式建立的面板會自己加進來。</summary>
    public void AddMenuPanel(GameObject panel)
    {
        if (panel == null || System.Array.IndexOf(menuPanels, panel) >= 0) return;
        System.Array.Resize(ref menuPanels, menuPanels.Length + 1);
        menuPanels[menuPanels.Length - 1] = panel;
    }

    private bool vrReady;
    private bool menuWasOpen;
    private bool placed;
    private bool following;
    private float yaw, yawVelocity;
    private float height, heightVelocity;
    private float lastHeadYaw;

    void Start()
    {
        vrReady = VRPlayerRig.IsActive;
        if (!vrReady) return;

        Canvas canvas = GetComponent<Canvas>();
        CanvasScaler scaler = GetComponent<CanvasScaler>();
        Vector2 size = scaler != null ? scaler.referenceResolution : new Vector2(1920f, 1080f);

        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = VRPlayerRig.Instance.headCamera;

        RectTransform rt = (RectTransform)transform;
        rt.sizeDelta = size;
        rt.localScale = Vector3.one * (width * WorldScale / size.x);

        // UI 永遠畫在最前面，靠近牆壁時才不會被擋住
        Material onTop = new Material(Canvas.GetDefaultCanvasMaterial());
        onTop.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
        foreach (Graphic g in GetComponentsInChildren<Graphic>(true)) g.material = onTop;
    }

    private static float WorldScale { get { return VRPlayerRig.Instance.cameraOffset.lossyScale.x; } }

    void LateUpdate()
    {
        if (!vrReady || !VRPlayerRig.IsActive) return;

        bool menuOpen = false;
        foreach (GameObject p in menuPanels) if (p != null && p.activeInHierarchy) menuOpen = true;
        foreach (GameObject r in uiRays) if (r != null && r.activeSelf != menuOpen) r.SetActive(menuOpen);

        Transform head = VRPlayerRig.Instance.headCamera.transform;
        float headYaw = VRPlayerRig.Instance.HeadYaw;
        float dt = Time.unscaledDeltaTime;
        float off = Mathf.Abs(Mathf.DeltaAngle(yaw, headYaw));

        // 剛出現、選單剛打開、或是被傳送到很遠的地方：直接擺到眼前
        // 過場剪接：一幀內轉很多，文字直接跟過來，不然會落在背後看不到
        bool cut = Mathf.Abs(Mathf.DeltaAngle(lastHeadYaw, headYaw)) > 90f;
        lastHeadYaw = headYaw;
        bool snap = !placed || cut || (menuOpen && !menuWasOpen) || Vector3.Distance(Flat(transform.position), Flat(head.position)) > distance * WorldScale * 2.5f;
        if (snap)
        {
            yaw = headYaw; yawVelocity = 0f;
            height = head.position.y; heightVelocity = 0f;
            following = false;
        }
        else
        {
            // 繞著頭部轉，距離固定；只有偏離夠多才跟過來，跟上後停下，不會一直漂
            float start = menuOpen ? (GameFlowManager.InLobby ? lobbyRecenterAngle : menuRecenterAngle) : followDeadZone;
            if (off > start) following = true;
            if (following)
            {
                yaw = Mathf.SmoothDampAngle(yaw, headYaw, ref yawVelocity, menuOpen ? menuSmoothTime : followSmoothTime, Mathf.Infinity, dt);
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, headYaw)) < 1.5f) following = false;
            }
            height = Mathf.SmoothDamp(height, head.position.y, ref heightVelocity, menuOpen ? menuSmoothTime : followSmoothTime, Mathf.Infinity, dt);
        }

        Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 center = new Vector3(head.position.x, height, head.position.z);
        transform.position = center + dir * distance * WorldScale;
        transform.rotation = Quaternion.LookRotation(dir);

        placed = VRPlayerRig.Instance.IsCalibrated;
        menuWasOpen = menuOpen;
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
}
