using UnityEngine;

/// <summary>
/// VR 裡主角的身體：自己低頭看不到（不然會有兩雙手），但是水面倒影和鏡子裡看得到。
/// 做法是把身體放到自己的圖層，頭盔的攝影機不畫這一層，倒影和鏡子的攝影機才畫。
/// 身體會跟著頭轉、跟著頭微微傾斜和蹲下，照鏡子時看得出來那就是自己。
/// </summary>
[DefaultExecutionOrder(50)]
public class PlayerBodyVR : MonoBehaviour
{
    /// <summary>只出現在倒影和鏡子裡的東西（主角的身體）</summary>
    public const int BodyLayer = 10;
    /// <summary>只有頭盔看得到、不進倒影和鏡子的東西（手、淡出面片、縮小視野的黑圈、門框光）</summary>
    public const int HeadOnlyLayer = 11;
    /// <summary>倒影和鏡子不該畫的圖層：水、介面、玩家的膠囊、只給頭盔看的東西</summary>
    public const int NeverReflect = (1 << 4) | (1 << 5) | (1 << 6) | (1 << HeadOnlyLayer);

    public static bool Active { get; private set; }

    public VRPlayerRig rig;
    public Renderer body;
    [Tooltip("身體模型的最上層物件（會被轉向和傾斜）")]
    public Transform bodyRoot;
    [Tooltip("模型的臉和正前方差幾度")]
    public float faceYawOffset = 0f;
    [Tooltip("身體轉向跟上頭部所需的大約秒數")]
    public float turnSmoothTime = 0.12f;
    [Tooltip("頭歪或低頭時，身體跟著傾斜的比例")]
    [Range(0f, 1f)] public float leanAmount = 0.35f;

    private Vector3 basePos, baseScale, eyeLocal;
    private Quaternion baseRot;
    private float yaw, yawVelocity, standingEye;
    private bool placed;

    void Awake() { Active = false; }
    void OnDestroy() { Active = false; }

    void Start()
    {
        if (!VRPlayerRig.IsActive || rig == null || body == null || bodyRoot == null) { enabled = false; return; }

        body.gameObject.layer = BodyLayer;
        rig.headCamera.cullingMask &= ~(1 << BodyLayer);
        foreach (Transform t in rig.headCamera.transform) if (t.GetComponent<Renderer>() != null) SetLayer(t, HeadOnlyLayer);
        foreach (GameObject hand in rig.hands) if (hand != null) SetLayer(hand.transform, HeadOnlyLayer);

        basePos = bodyRoot.localPosition;
        baseRot = bodyRoot.localRotation;
        baseScale = bodyRoot.localScale;
        eyeLocal = rig.EyeLocal;
        body.enabled = true;
        SkinnedMeshRenderer skin = body as SkinnedMeshRenderer;
        if (skin != null) skin.updateWhenOffscreen = true; // 身體不在頭盔畫面裡，動畫也要繼續
        Active = true;
    }

    private static void SetLayer(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform c in t) SetLayer(c, layer);
    }

    void LateUpdate()
    {
        if (!rig.IsCalibrated) return;
        Transform head = rig.headCamera.transform, player = rig.transform;
        float headYaw = rig.HeadYaw;
        if (!placed || Mathf.Abs(Mathf.DeltaAngle(yaw, headYaw)) > 100f) { yaw = headYaw; yawVelocity = 0f; placed = true; }
        else yaw = Mathf.SmoothDampAngle(yaw, headYaw, ref yawVelocity, turnSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);

        // 腳踩在地上，臉對準頭盔的位置
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        float scale = player.lossyScale.y;
        Vector3 feet = new Vector3(head.position.x, player.position.y, head.position.z) - turn * new Vector3(eyeLocal.x, 0f, eyeLocal.z) * scale;

        // 蹲下時身體跟著壓低，頭歪時跟著傾斜
        float height = head.position.y - player.position.y;
        float squash = Mathf.Clamp((height / scale + 1f) / (eyeLocal.y + 1f), 0.55f, 1.12f);
        Vector3 local = Quaternion.Inverse(turn) * head.up;
        Quaternion lean = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, new Vector3(local.x, Mathf.Max(local.y, 0.3f), local.z * 0.5f).normalized), leanAmount);

        Vector3 ground = feet - Vector3.up * scale; // 膠囊的最底部
        Vector3 offset = basePos + Vector3.up;      // 模型相對於腳底
        bodyRoot.position = ground + turn * (lean * Vector3.Scale(offset, new Vector3(1f, squash, 1f))) * scale;
        bodyRoot.rotation = turn * lean * Quaternion.Euler(0f, faceYawOffset, 0f) * baseRot;
        bodyRoot.localScale = baseScale * squash;
    }
}
