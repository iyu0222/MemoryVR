using UnityEngine;

/// <summary>
/// 逃回玩具房之前，先進到的純白房間：很安靜，什麼都沒有，可以轉頭、走動，
/// 過幾秒再被白光吞沒，回到玩具房。房間在執行時才建立，平常不佔效能。
/// </summary>
public class WhiteRoom : MonoBehaviour
{
    [Tooltip("用 Custom/WhiteRoom 的材質")]
    public Material material;
    [Tooltip("房間放在哪裡（遠離其他場景）")]
    public Vector3 origin = new Vector3(0f, -160f, 0f);
    [Tooltip("房間大小：寬、高、深（公尺）")]
    public Vector3 size = new Vector3(8f, 3.4f, 11f);

    [Header("時間（秒）")]
    [Tooltip("碰到終點後，畫面變全白")]
    public float enterFade = 0.7f;
    [Tooltip("從全白浮現出白色房間")]
    public float revealFade = 1.1f;
    [Tooltip("在白色房間裡停留")]
    public float stay = 4.5f;
    [Tooltip("離開時再變全白")]
    public float leaveFade = 1.3f;
    [Tooltip("回到玩具房時，白光退去")]
    public float homeFade = 1.8f;

    [Header("聲音")]
    [Tooltip("進到白色房間時的耳鳴聲，慢慢消失（0 = 完全安靜）")]
    [Range(0f, 0.3f)] public float ringVolume = 0.07f;

    private GameObject room;
    private AudioSource ring;

    public bool Visible { get { return room != null && room.activeSelf; } }
    /// <summary>玩家站的位置（地板上方，膠囊中心的高度）</summary>
    public Vector3 Spawn { get { return origin + new Vector3(0f, 0.65f, -size.z * 0.25f); } }

    public void Show()
    {
        if (room == null) Build();
        room.SetActive(true);
        if (ringVolume > 0f)
        {
            if (ring == null) { ring = gameObject.AddComponent<AudioSource>(); ring.spatialBlend = 0f; ring.playOnAwake = false; ring.clip = MakeRing(); }
            ring.volume = ringVolume;
            ring.Play();
        }
    }

    public void Hide()
    {
        if (room != null) room.SetActive(false);
        if (ring != null) ring.Stop();
    }

    private void Build()
    {
        room = new GameObject("WhiteRoom");
        room.transform.position = origin;
        Material m = new Material(material);
        m.SetVector("_Center", origin + Vector3.up * size.y * 0.5f);
        m.SetVector("_Half", size * 0.5f);
        const float t = 0.4f;
        float w = size.x, h = size.y, d = size.z;
        Box("Floor", new Vector3(0f, -t / 2f, 0f), new Vector3(w + 2f * t, t, d + 2f * t), m);
        Box("Ceiling", new Vector3(0f, h + t / 2f, 0f), new Vector3(w + 2f * t, t, d + 2f * t), m);
        Box("WallN", new Vector3(0f, h / 2f, d / 2f + t / 2f), new Vector3(w, h, t), m);
        Box("WallS", new Vector3(0f, h / 2f, -d / 2f - t / 2f), new Vector3(w, h, t), m);
        Box("WallE", new Vector3(w / 2f + t / 2f, h / 2f, 0f), new Vector3(t, h, d), m);
        Box("WallW", new Vector3(-w / 2f - t / 2f, h / 2f, 0f), new Vector3(t, h, d), m);
    }

    private void Box(string name, Vector3 local, Vector3 scale, Material m)
    {
        GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        b.name = name;
        b.transform.SetParent(room.transform, false);
        b.transform.localPosition = local;
        b.transform.localScale = scale;
        Renderer r = b.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // 很輕的高音，像巨響之後的耳鳴，四秒內消失
    private static AudioClip MakeRing()
    {
        const int rate = 22050;
        float[] s = new float[rate * 4];
        for (int i = 0; i < s.Length; i++)
        {
            float t = (float)i / rate, env = Mathf.Min(1f, t * 4f) * Mathf.Pow(1f - t / 4f, 2f);
            s[i] = env * (0.6f * Mathf.Sin(2f * Mathf.PI * 3150f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 3158f * t));
        }
        AudioClip c = AudioClip.Create("WhiteRoomRing", s.Length, 1, rate, false);
        c.SetData(s, 0);
        return c;
    }
}
