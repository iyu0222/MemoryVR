using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 追逐時的回家路線：玩家探索時走過的路會被記下來，鬼現身後，
/// 膝蓋高度會浮現一串發光的小光點（草叢裡也看得到），沿著走過的路裡最短的一條，指向最一開始的房間。
/// 光點會一波一波往出口方向亮起來。不想要的話，把這個元件關掉就好。
/// </summary>
public class ChaseFootprints : MonoBehaviour
{
    [Header("系統引用")]
    public ChaseEventManager chase;
    public Transform player;

    [Header("記錄")]
    [Tooltip("每走多遠記一個點（公尺）")]
    public float recordSpacing = 0.8f;
    [Tooltip("兩個點之間超過這個距離就當作被傳送，不連在一起")]
    public float maxStep = 2.5f;
    [Tooltip("距離多近、中間又沒有牆的點，可以互相抄近路")]
    public float linkRadius = 3.5f;
    public LayerMask wallMask = ~0;

    [Header("光點")]
    [Tooltip("用 Custom/GlowDecal 的材質（形狀貼圖會自動產生）")]
    public Material footprintMaterial;
    public float stepSpacing = 1.4f;
    public float dotSize = 0.2f;
    [Tooltip("離地多高")]
    public float height = 0.45f;
    public Color color = new Color(0.75f, 0.95f, 1f, 1f);
    [Range(0f, 1f)] public float baseAlpha = 0.6f;
    [Tooltip("亮光往出口方向跑的速度（公尺 / 秒）")]
    public float waveSpeed = 7f;
    [Tooltip("只顯示玩家附近幾公尺內的腳印")]
    public float showRadius = 16f;

    [Header("逃回家之後")]
    [Tooltip("逃回最一開始的房間後，再亮一小段暖色光點，指向房間中間（結局觸發的地方）")]
    public bool guideToEnding = true;
    public float endingGuideDelay = 3f;
    public Color endingColor = new Color(1f, 0.62f, 0.18f, 1f);
    [Tooltip("回家光點比追逐的光點大幾倍（白天的房間比較亮）")]
    public float endingDotScale = 1.4f;
    /// <summary>現在亮的是指向房間中間的光點</summary>
    public bool GuidingToEnding { get { return endGuide && shown; } }
    private bool endGuide;

    [Header("中途記錄點")]
    [Tooltip("記錄點存好時，一道亮光沿著光點往前跑一次（不出現文字，玩家也知道存好了）")]
    public bool flashOnCheckpoint = true;
    public float flashSpeed = 16f;
    /// <summary>記錄點閃光一共閃了幾次（測試用）</summary>
    public int CheckpointFlashes { get; private set; }
    private float flashAt = -100f;

    public int FootprintCount { get { return prints.Count; } }
    public int RecordedCount { get { return points.Count; } }
    public float RouteLength { get; private set; }

    private readonly List<Vector3> points = new List<Vector3>();
    private readonly List<bool> linkedToPrev = new List<bool>();
    private readonly List<Renderer> prints = new List<Renderer>();
    private readonly List<float> printDist = new List<float>();
    private MaterialPropertyBlock block;
    private Material mat, endMat;
    private Mesh quad;
    private bool shown;
    private float fade;

    void Start()
    {
        if (chase != null)
        {
            chase.FleeWarningStarted += Build;
            chase.ChaseEnded += Clear;
            chase.ReturnedHome += OnReturnedHome;
            chase.CheckpointSaved += OnCheckpointSaved;
        }
        block = new MaterialPropertyBlock();
    }

    void OnDestroy()
    {
        if (chase == null) return;
        chase.FleeWarningStarted -= Build;
        chase.ChaseEnded -= Clear;
        chase.ReturnedHome -= OnReturnedHome;
        chase.CheckpointSaved -= OnCheckpointSaved;
    }

    private void OnCheckpointSaved()
    {
        if (!flashOnCheckpoint || !shown || endGuide) return;
        flashAt = Time.time;
        CheckpointFlashes++;
    }

    // 等玩家真的回到玩具房（白色房間之後）才開始指路
    private void OnReturnedHome() { if (guideToEnding && isActiveAndEnabled) StartCoroutine(GuideToEnding()); }

    private System.Collections.IEnumerator GuideToEnding()
    {
        yield return new WaitForSeconds(endingGuideDelay);
        if (chase == null || chase.EndingStarted || !chase.EndReached || player == null) yield break;
        Vector3 from = player.position, to = chase.EndingPosition;
        to.y = from.y;
        if (Vector3.Distance(from, to) < 2.5f) yield break;
        List<Vector3> route = points.Count >= 2 ? FindRoute(from, to) : null;
        if (route == null || route.Count < 2)
        {
            // 沒有走過的路可以參考：直線看得到才畫
            if (Physics.Linecast(from + Vector3.up * 0.5f, to + Vector3.up * 0.5f, wallMask, QueryTriggerInteraction.Ignore)) yield break;
            route = new List<Vector3> { from, to };
        }
        Clear();
        SpawnPrints(route, true);
        shown = true;
        endGuide = true;
        fade = 0f;
    }

    void Update()
    {
        if (player == null || chase == null) return;
        if (!chase.ChaseStarted)
        {
            if (shown) Clear();
            if (!GameFlowManager.InLobby) Record();
            return;
        }
        if (!shown) return;

        float target = endGuide ? (chase.EndingStarted ? 0f : 1f) : (chase.IsChaseRunning ? 1f : 0f);
        fade = Mathf.MoveTowards(fade, target, Time.deltaTime * (endGuide && target <= 0f ? 2f : 0.8f));
        if (fade <= 0f && target <= 0f) { Clear(); return; }

        // 找玩家目前在路線上的位置，波從那裡往出口跑
        float here = 0f, best = float.MaxValue;
        Vector3 pp = player.position;
        for (int i = 0; i < prints.Count; i++)
        {
            float d = (prints[i].transform.position - pp).sqrMagnitude;
            if (d < best) { best = d; here = printDist[i]; }
        }
        float wave = (Time.time * waveSpeed) % 14f;
        Transform cam = VRPlayerRig.Instance != null ? VRPlayerRig.Instance.headCamera.transform : (Camera.main != null ? Camera.main.transform : null);
        for (int i = 0; i < prints.Count; i++)
        {
            Renderer r = prints[i];
            float dist = Vector3.Distance(r.transform.position, pp);
            bool on = dist < showRadius && printDist[i] > here - 3f;
            if (r.enabled != on) r.enabled = on;
            if (!on) continue;
            if (cam != null) r.transform.rotation = Quaternion.LookRotation(r.transform.position - cam.position);
            float ahead = printDist[i] - here;
            float pulse = Mathf.Exp(-Mathf.Pow((ahead - wave) / 1.2f, 2f));
            float since = Time.time - flashAt, flash = 0f;
            if (since < 2.5f) flash = Mathf.Exp(-Mathf.Pow((ahead - since * flashSpeed) / 2.5f, 2f)) * (1f - since / 2.5f);
            if (flash > 0.01f) pulse = Mathf.Max(pulse, flash * 1.8f);
            if (!endGuide) r.transform.localScale = Vector3.one * dotSize * (1f + 1.2f * flash); // 閃過的光點變大一下
            float near = 1f - Mathf.Clamp01((dist - showRadius * 0.6f) / (showRadius * 0.4f));
            Color c = endGuide ? endingColor : color;
            float floor = endGuide ? Mathf.Max(baseAlpha, 0.85f) : baseAlpha;
            c.a = (floor + (1f - floor) * pulse) * near * fade;
            block.SetColor("_Color", c);
            r.SetPropertyBlock(block);
        }
    }

    // ---------- 記錄走過的路 ----------

    private void Record()
    {
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null && !cc.isGrounded) return;
        Vector3 p = player.position;
        if (points.Count > 0)
        {
            float d = Vector3.Distance(points[points.Count - 1], p);
            if (d < recordSpacing) return;
            linkedToPrev.Add(d <= maxStep);
        }
        else linkedToPrev.Add(false);
        points.Add(p);
        if (points.Count > 6000) { points.RemoveAt(0); linkedToPrev.RemoveAt(0); linkedToPrev[0] = false; }
    }

    /// <summary>測試用：直接指定走過的路</summary>
    public void SetRecordedPath(List<Vector3> path)
    {
        points.Clear(); linkedToPrev.Clear();
        for (int i = 0; i < path.Count; i++)
        {
            linkedToPrev.Add(i > 0 && Vector3.Distance(path[i - 1], path[i]) <= maxStep);
            points.Add(path[i]);
        }
    }

    // ---------- 找最短的回家路 ----------

    public void Build()
    {
        Clear();
        if (!enabled || chase == null || !chase.HasChaseEnd || points.Count < 2) return;
        List<Vector3> route = FindRoute(player.position, chase.ChaseEndPosition);
        if (route == null || route.Count < 2) return;
        SpawnPrints(route);
        shown = true;
        fade = 0f;
    }

    private static Vector3Int Cell(Vector3 p, float size) { return new Vector3Int(Mathf.FloorToInt(p.x / size), Mathf.FloorToInt(p.y / size), Mathf.FloorToInt(p.z / size)); }

    public List<Vector3> FindRoute(Vector3 from, Vector3 to)
    {
        int n = points.Count;
        List<Vector3> nodes = new List<Vector3>(points);
        nodes.Add(from); nodes.Add(to);
        int start = n, goal = n + 1;
        List<List<int>> adj = new List<List<int>>(n + 2);
        for (int i = 0; i < n + 2; i++) adj.Add(new List<int>());

        for (int i = 1; i < n; i++) if (linkedToPrev[i]) { adj[i].Add(i - 1); adj[i - 1].Add(i); }

        // 附近而且看得到的點互相連起來（抄近路）
        float cs = linkRadius;
        Dictionary<Vector3Int, List<int>> grid = new Dictionary<Vector3Int, List<int>>();
        for (int i = 0; i < n; i++)
        {
            Vector3Int c = Cell(nodes[i], cs);
            List<int> l; if (!grid.TryGetValue(c, out l)) { l = new List<int>(); grid[c] = l; }
            l.Add(i);
        }
        for (int i = 0; i < n; i++)
        {
            Vector3Int c = Cell(nodes[i], cs);
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) for (int dz = -1; dz <= 1; dz++)
            {
                List<int> l; if (!grid.TryGetValue(c + new Vector3Int(dx, dy, dz), out l)) continue;
                foreach (int j in l)
                {
                    if (j <= i + 1) continue;
                    if ((nodes[i] - nodes[j]).sqrMagnitude > linkRadius * linkRadius) continue;
                    if (Mathf.Abs(nodes[i].y - nodes[j].y) > 0.6f || !Clear(nodes[i], nodes[j])) continue;
                    adj[i].Add(j); adj[j].Add(i);
                }
            }
        }
        // 起點和終點接到附近看得到的點
        LinkEnd(start, nodes, adj, n, 5f);
        LinkEnd(goal, nodes, adj, n, 6f);

        // Dijkstra
        float[] dist = new float[n + 2];
        int[] prev = new int[n + 2];
        bool[] done = new bool[n + 2];
        for (int i = 0; i < dist.Length; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
        dist[start] = 0f;
        List<int> open = new List<int> { start };
        while (open.Count > 0)
        {
            int bi = 0;
            for (int k = 1; k < open.Count; k++) if (dist[open[k]] < dist[open[bi]]) bi = k;
            int u = open[bi];
            open[bi] = open[open.Count - 1]; open.RemoveAt(open.Count - 1);
            if (done[u]) continue;
            done[u] = true;
            if (u == goal) break;
            foreach (int v in adj[u])
            {
                float nd = dist[u] + Vector3.Distance(nodes[u], nodes[v]);
                if (nd < dist[v]) { dist[v] = nd; prev[v] = u; open.Add(v); }
            }
        }
        if (prev[goal] < 0) return null;
        RouteLength = dist[goal];
        List<Vector3> route = new List<Vector3>();
        for (int u = goal; u >= 0; u = prev[u]) route.Add(nodes[u]);
        route.Reverse();
        return route;
    }

    private void LinkEnd(int idx, List<Vector3> nodes, List<List<int>> adj, int n, float radius)
    {
        int linked = 0;
        for (int i = 0; i < n; i++)
        {
            if ((nodes[i] - nodes[idx]).sqrMagnitude > radius * radius || Mathf.Abs(nodes[i].y - nodes[idx].y) > 1.5f) continue;
            if (!Clear(nodes[i], nodes[idx])) continue;
            adj[idx].Add(i); adj[i].Add(idx); linked++;
        }
        if (linked > 0) return;
        // 都被擋住時，至少接到最近的點
        int best = -1; float bd = float.MaxValue;
        for (int i = 0; i < n; i++) { float d = (nodes[i] - nodes[idx]).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
        if (best >= 0 && bd < radius * radius * 4f) { adj[idx].Add(best); adj[best].Add(idx); }
    }

    private bool Clear(Vector3 a, Vector3 b)
    {
        Vector3 up = Vector3.up * 0.5f;
        return !Physics.Linecast(a + up, b + up, wallMask, QueryTriggerInteraction.Ignore);
    }

    // ---------- 腳印 ----------

    private void SpawnPrints(List<Vector3> route) { SpawnPrints(route, false); }

    private void SpawnPrints(List<Vector3> route, bool home)
    {
        EnsureAssets();
        float total = 0f, next = 0.8f;
        bool left = false;
        for (int i = 1; i < route.Count; i++)
        {
            Vector3 a = route[i - 1], b = route[i];
            float seg = Vector3.Distance(a, b);
            Vector3 dir = b - a; dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) { total += seg; continue; }
            dir.Normalize();
            while (next <= total + seg)
            {
                Vector3 p = Vector3.Lerp(a, b, (next - total) / seg);
                Vector3 at = p;
                RaycastHit hit;
                if (Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out hit, 2.5f, wallMask, QueryTriggerInteraction.Ignore)) at = hit.point;
                at += Vector3.up * (height + (left ? 0.05f : -0.03f));
                GameObject go = new GameObject("GuideLight");
                go.transform.SetParent(transform, true);
                go.transform.position = at;
                go.transform.localScale = Vector3.one * dotSize;
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                MeshRenderer r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = home ? endMat : mat;
                if (home) go.transform.localScale = Vector3.one * dotSize * endingDotScale;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.enabled = false;
                prints.Add(r);
                printDist.Add(next);
                left = !left;
                next += stepSpacing;
            }
            total += seg;
        }
    }

    public void Clear()
    {
        foreach (Renderer r in prints) if (r != null) Destroy(r.gameObject);
        prints.Clear();
        printDist.Clear();
        shown = false;
        endGuide = false;
    }

    private void EnsureAssets()
    {
        if (mat != null) return;
        mat = footprintMaterial != null ? new Material(footprintMaterial) : new Material(Shader.Find("Sprites/Default"));
        mat.enableInstancing = true;
        mat.mainTexture = MakeFootTexture();
        // 回家後的暖色光點在白天的房間裡：疊加發光看不出來，改用一般半透明
        endMat = new Material(mat);
        endMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        endMat.mainTexture = MakeSolidDotTexture();
        quad = new Mesh();
        quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0) };
        quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        quad.RecalculateNormals();
        quad.RecalculateBounds();
    }

    // 實心一點的圓點：亮的地方也看得清楚，邊緣柔和
    private static Texture2D MakeSolidDotTexture()
    {
        const int w = 64;
        Texture2D t = new Texture2D(w, w, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[w * w];
        for (int y = 0; y < w; y++) for (int x = 0; x < w; x++)
        {
            float dx = (x + 0.5f) / w - 0.5f, dy = (y + 0.5f) / w - 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
            float k = Mathf.Clamp01((r - 0.35f) / 0.4f);
            px[y * w + x] = new Color(1f, 1f, 1f, 1f - k * k * (3f - 2f * k)); // 0.35 以內實心，0.75 以外透明
        }
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    // 柔和的光點：中間很亮，往外慢慢淡掉
    private static Texture2D MakeFootTexture()
    {
        const int w = 64;
        Texture2D t = new Texture2D(w, w, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[w * w];
        for (int y = 0; y < w; y++) for (int x = 0; x < w; x++)
        {
            float dx = (x + 0.5f) / w - 0.5f, dy = (y + 0.5f) / w - 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
            float e = Mathf.Clamp01(r), s = e * e * (3f - 2f * e);
            // 整體只有 15% 的亮度、往外平滑淡掉（追逐時用疊加發光，在暗的迷宮裡這樣剛好）
            float a = Mathf.Clamp01(Mathf.Exp(-r * r * 9f) * 1.1f + Mathf.Exp(-r * r * 2.2f) * 0.35f) * 0.15f * (1f - s);
            px[y * w + x] = new Color(1f, 1f, 1f, a);
        }
        t.SetPixels(px);
        t.Apply();
        return t;
    }
}
