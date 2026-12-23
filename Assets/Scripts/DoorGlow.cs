using UnityEngine;

/// <summary>
/// 擋住下一關的霧牆，外框持續發光，而且隔著牆也看得到，玩家隨時知道下一扇門在哪裡。
/// 只有目前這一關的門會亮；收集完、霧散開後變得更亮，走過去之後換下一扇門亮。
/// 走進最後的房間後，換成房子的門亮，告訴玩家要進去。
/// 外框會自動貼合門洞的大小。
/// </summary>
public class DoorGlow : MonoBehaviour
{
    public LevelCollectManager level;
    public ChaseEventManager chase;
    [Tooltip("最後房間裡房子的門：放一個空物件在門的中心，X、Y 縮放 = 門的寬、高（留空 = 不亮）")]
    public Transform houseDoor;
    [Tooltip("房子的門比較小，光帶也細一點（公尺）")]
    public float houseDoorWidth = 0.13f;
    [Tooltip("用 Custom/DoorGlow 的材質")]
    public Material material;
    [Tooltip("還沒收集完時的亮度")]
    [Range(0f, 1.5f)] public float lockedIntensity = 0.75f;
    [Tooltip("收集完、可以通過時的亮度")]
    [Range(0f, 1.5f)] public float openIntensity = 1.15f;
    [Tooltip("亮度慢慢起伏的幅度")]
    [Range(0f, 0.5f)] public float pulse = 0.16f;
    [Tooltip("幾秒起伏一次")]
    public float pulseSeconds = 3.2f;
    [Tooltip("換門時，亮起來或暗下去花幾秒")]
    public float fadeSeconds = 1.2f;

    /// <summary>目前亮著的是第幾扇門（-1 = 都沒亮，測試用）</summary>
    public int GlowingDoor { get; private set; }
    /// <summary>房子的門是第幾扇</summary>
    public int HouseDoorIndex { get; private set; }
    public Renderer FrameOf(int i) { return frames != null && i >= 0 && i < frames.Length ? frames[i] : null; }
    public float IntensityOf(int i) { return amounts != null && i >= 0 && i < amounts.Length ? amounts[i] : 0f; }

    private Renderer[] frames;
    private float[] amounts;
    private MaterialPropertyBlock block;

    void Start()
    {
        GlowingDoor = -1;
        if (level == null || material == null) { enabled = false; return; }
        block = new MaterialPropertyBlock();
        // 最後一格是房子的門
        HouseDoorIndex = level.stages.Count;
        frames = new Renderer[HouseDoorIndex + 1];
        amounts = new float[HouseDoorIndex + 1];
        for (int i = 0; i < HouseDoorIndex; i++)
            if (level.stages[i].fogBarrier != null) frames[i] = BuildFrame(level.stages[i].fogBarrier.transform, i);
        if (houseDoor != null) frames[HouseDoorIndex] = BuildFrame(houseDoor, HouseDoorIndex);
    }

    private int DoorToShow()
    {
        if (GameFlowManager.InLobby || (chase != null && chase.ChaseStarted)) return -1;
        if (level.InLastRoom && frames[HouseDoorIndex] != null) return HouseDoorIndex; // 房子的門亮到追逐開始
        return Mathf.Min(level.CurrentStage, HouseDoorIndex - 1); // 全部收集完後，最後一扇霧門亮到玩家走過去
    }

    void Update()
    {
        GlowingDoor = DoorToShow();
        bool open = level.WaitingForNextRoom || level.CurrentStage >= HouseDoorIndex;
        float wave = 1f - pulse * (0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI * 2f / Mathf.Max(0.5f, pulseSeconds)));
        for (int i = 0; i < frames.Length; i++)
        {
            if (frames[i] == null) continue;
            float target = i == GlowingDoor ? (open ? openIntensity : lockedIntensity) : 0f;
            amounts[i] = Mathf.MoveTowards(amounts[i], target, Time.deltaTime / Mathf.Max(0.05f, fadeSeconds));
            bool on = amounts[i] > 0.001f;
            if (frames[i].enabled != on) frames[i].enabled = on;
            if (!on) continue;
            block.SetFloat("_Intensity", amounts[i] * wave);
            block.SetFloat("_Width", i == HouseDoorIndex ? houseDoorWidth : material.GetFloat("_Width"));
            frames[i].SetPropertyBlock(block);
        }
    }

    // 從門的中心往四邊量，外框剛好貼在看得到的門洞上
    private Renderer BuildFrame(Transform fog, int index)
    {
        Vector3 c = fog.position, right = fog.right, up = Vector3.up;
        float hw = fog.lossyScale.x * 0.5f, hh = fog.lossyScale.y * 0.5f;
        const float inset = 0.05f;
        float r = Room(c, right, hw) - inset, l = Room(c, -right, hw) - inset, t = Room(c, up, hh) - inset, b = Room(c, -up, hh) - inset;

        Vector3[] corner = { c - right * l - up * b, c + right * r - up * b, c + right * r + up * t, c - right * l + up * t };
        Vector3[] vertices = new Vector3[32];
        Vector3[] directions = new Vector3[32];
        Vector2[] uvs = new Vector2[32];
        int[] triangles = new int[4 * 18];
        int vi = 0, ti = 0;
        for (int e = 0; e < 4; e++)
        {
            Vector3 a = corner[e] - c, z = corner[(e + 1) % 4] - c, dir = (z - a).normalized;
            int start = vi;
            // 沿著邊四排：外端、端點、端點、外端
            for (int row = 0; row < 4; row++)
                for (int s = -1; s <= 1; s += 2)
                {
                    vertices[vi] = row < 2 ? a : z;
                    directions[vi] = dir;
                    uvs[vi] = new Vector2(s, row == 0 ? -1f : row == 3 ? 1f : 0f);
                    vi++;
                }
            for (int row = 0; row < 3; row++)
            {
                int q = start + row * 2;
                triangles[ti++] = q; triangles[ti++] = q + 2; triangles[ti++] = q + 1;
                triangles[ti++] = q + 1; triangles[ti++] = q + 2; triangles[ti++] = q + 3;
            }
        }
        Mesh mesh = new Mesh { name = "DoorGlowFrame", vertices = vertices, normals = directions, uv = uvs, triangles = triangles };
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(hw * 2f + 3f, hh * 2f + 3f, hw * 2f + 3f));

        GameObject go = new GameObject("DoorGlow_" + (index + 1));
        go.layer = PlayerBodyVR.HeadOnlyLayer; // 不出現在倒影和鏡子裡
        go.transform.SetParent(transform, false);
        go.transform.position = c;
        go.transform.rotation = Quaternion.identity;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.allowOcclusionWhenDynamic = false; // 被牆擋住時也要畫
        mr.enabled = false;
        return mr;
    }

    private static float Room(Vector3 from, Vector3 dir, float max)
    {
        RaycastHit h;
        return Physics.Raycast(from, dir, out h, max, ~0, QueryTriggerInteraction.Ignore) && h.distance > max * 0.5f ? h.distance : max;
    }
}
