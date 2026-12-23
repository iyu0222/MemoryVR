using System.Collections.Generic;
using UnityEngine;

public class NextbotHybridChase : MonoBehaviour
{
    [Header("系統串接")]
    [Tooltip("將場景中的 ChaseEventManager 拖進這裡")]
    public ChaseEventManager eventManager;
    [Tooltip("勾選代表一開始先不動，等起點觸發後才開始追")]
    public bool waitForTrigger = true;

    [Header("目標設定")]
    public Transform targetPlayer;

    [Header("移動與暴衝速度")]
    public float normalSpeed = 7.0f;
    public float sprintSpeed = 10.5f;

    [Header("依距離調整速度（以玩家目前的跑速為準）")]
    [Tooltip("打勾 = 使用下面的倍率；不打勾 = 使用上面的固定速度")]
    public bool adaptiveSpeed = true;
    [Tooltip("玩家的移動腳本，用來取得目前跑速")]
    public FPSController targetController;
    [Tooltip("貼近時的倍率，小於 1 讓玩家有機會逃掉")]
    public float nearMultiplier = 0.88f;
    [Tooltip("落後時的倍率，大於 1 才追得上")]
    public float farMultiplier = 1.3f;
    public float nearDistance = 3f;
    public float farDistance = 12f;
    [Tooltip("整體速度倍率（泳池額外出現的鬼會比較慢）")]
    public float speedScale = 1f;
    [Tooltip("每次抓到玩家後放慢的比例，避免一直卡關")]
    public float easePerCatch = 0.05f;
    public float minEase = 0.8f;
    private float ease = 1f;

    [Header("起跑")]
    [Tooltip("剛開始追的幾秒內速度較慢，讓玩家有時間轉身逃跑")]
    public float rampSeconds = 3f;
    [Tooltip("剛開始追時的速度比例")]
    [Range(0.1f, 1f)] public float rampStartScale = 0.55f;
    private float chaseStartTime = -100f;

    [Header("視線偵測 (Line of Sight) 設定")]
    public float sightRange = 25f;
    public float eyeHeight = 1.2f;
    public LayerMask obstacleMask;

    [Header("不穿牆")]
    [Tooltip("鬼的身體半徑（公尺）。直接衝過去或抄近路之前，要確認這麼寬的路整條是通的，否則就沿著玩家走過的路走")]
    public float bodyRadius = 0.42f;
    [Tooltip("檢查的高度範圍，相對鬼的中心（公尺）")]
    public float bodyLow = 0f, bodyHigh = 0.55f;
    [Tooltip("高低差超過這個值就不直走（樓梯、不同樓層），改沿著玩家走過的路")]
    public float maxLevelDifference = 0.25f;
    [Tooltip("鬼的圖片（貼著牆走時往旁邊讓開，圖片不會插進牆裡）")]
    public Transform visual;
    [Tooltip("圖片的一半寬度（公尺）")]
    public float visualHalfWidth = 0.48f;

    [Header("麵包屑軌跡參數")]
    public float recordDistance = 0.4f;
    public float reachThreshold = 0.15f;
    [Tooltip("看不到玩家時，最多往前找幾個腳印，看得到就直接走過去（少繞路，但不會穿牆）")]
    public int shortcutLookAhead = 8;
    [Tooltip("沿著腳印落後超過這個距離時，趁玩家看不到把鬼往前移，保持壓迫感（0 = 關閉）")]
    public float maxTrailDistance = 24f;
    [Tooltip("距離小於這個值也算抓到（以防碰撞沒有觸發）")]
    public float catchDistance = 0.45f;

    [Header("Nextbot 視覺設定")]
    public bool alwaysFacePlayer = true;
    public float heightOffset = 0f;

    [Header("除錯顯示")]
    public bool showDebugGizmos = true;

    private List<Vector3> breadcrumbs = new List<Vector3>();
    private Vector3 lastRecordedPosition;
    private bool isChasing = false;
    private float nextShortcut;
    private readonly RaycastHit[] sightHits = new RaycastHit[32];
    private bool recordingTrail;   // 還沒開始追，先記下玩家走過的路
    private bool touchingPlayer;
    private GhostBreath breath;
    private float visualShift, visualWidth = 1f;
    private bool canSeePlayer = false;
    private Vector3 initialSpawnPos;
    private Quaternion initialSpawnRot;

    void Start()
    {
        initialSpawnPos = transform.position;
        initialSpawnRot = transform.rotation;
        if (visual == null) { Renderer r = GetComponentInChildren<Renderer>(true); if (r != null && r.transform != transform) visual = r.transform; }
        if (visual != null) breath = visual.GetComponent<GhostBreath>();

        if (targetPlayer == null)
        {
            Debug.LogError("【Nextbot錯誤】請在 Inspector 中指定 Target Player！");
            return;
        }

        if (!waitForTrigger)
        {
            StartChasing();
        }
    }

    public void StartChasing()
    {
        // 已經先記下玩家走過的路就沿著走；沒有的話從玩家現在的位置開始
        if (!recordingTrail || breadcrumbs.Count == 0)
        {
            breadcrumbs.Clear();
            lastRecordedPosition = GetAdjustedPlayerPos();
            breadcrumbs.Add(lastRecordedPosition);
        }
        recordingTrail = false;
        isChasing = true;
        chaseStartTime = Time.time;
    }

    /// <summary>
    /// 鬼還沒開始追，先從這裡開始記玩家走過的路。玩家在等待的幾秒內就算已經轉過牆角，
    /// 鬼開始追時也是沿著同一條路，不會直直穿過牆。
    /// </summary>
    public void BeginTrail(Vector3 from)
    {
        breadcrumbs.Clear();
        lastRecordedPosition = new Vector3(from.x, from.y + heightOffset, from.z);
        breadcrumbs.Add(lastRecordedPosition);
        recordingTrail = true;
    }

    /// <summary>先給一段走過的路，再繼續記玩家之後走的路</summary>
    public void BeginTrail(List<Vector3> trail)
    {
        if (trail == null || trail.Count == 0) { BeginTrail(targetPlayer.position); return; }
        breadcrumbs.Clear();
        foreach (Vector3 p in trail) breadcrumbs.Add(new Vector3(p.x, p.y + heightOffset, p.z));
        lastRecordedPosition = breadcrumbs[breadcrumbs.Count - 1];
        recordingTrail = true;
    }

    /// <summary>正在記玩家走過的路，準備開始追</summary>
    public bool RecordingTrail { get { return recordingTrail; } }

    /// <summary>
    /// 從離開玩家路線的地方開始追（例如泳池裡冒出來的鬼）：找玩家走過的路上最近、中間沒有東西擋住的一點，
    /// 先過去那裡，再沿著路追。找不到就回傳 false，先不要動。
    /// </summary>
    public bool StartChasingAlong(List<Vector3> path)
    {
        Vector3 now = GetAdjustedPlayerPos();
        if (path == null) path = new List<Vector3>();
        for (int i = path.Count; i >= 0; i--)
        {
            Vector3 p = i == path.Count ? now : new Vector3(path[i].x, path[i].y + heightOffset, path[i].z);
            float rise = p.y - transform.position.y;
            if (rise < -maxLevelDifference || rise > 1.8f) continue;
            // 先浮到那一點的高度再橫著過去，所以用那個高度檢查
            Vector3 from = new Vector3(transform.position.x, p.y, transform.position.z);
            if (!PathClear(from, p, bodyRadius)) continue;
            BeginTrail(p);
            for (int k = i + 1; k < path.Count; k++) breadcrumbs.Add(new Vector3(path[k].x, path[k].y + heightOffset, path[k].z));
            if (i < path.Count) breadcrumbs.Add(now);
            lastRecordedPosition = now;
            StartChasing();
            return true;
        }
        return false;
    }

    public void StopChasing()
    {
        isChasing = false;
        recordingTrail = false;
        touchingPlayer = false;
        breadcrumbs.Clear();
    }

    public void ResetGhost(bool resumeChaseAfterReset = true)
    {
        StopChasing();
        transform.position = initialSpawnPos;
        transform.rotation = initialSpawnRot;

        if (resumeChaseAfterReset)
        {
            StartChasing();
        }
    }

    /// <summary>抓到玩家後稍微放慢下一次的速度</summary>
    public void EaseAfterCatch() { ease = Mathf.Max(minEase, ease - easePerCatch); }

    /// <summary>目前追逐速度；看得到或看不到玩家都跟著距離變化</summary>
    public float ChaseSpeed(float fixedSpeed)
    {
        float ramp = rampSeconds > 0f ? Mathf.Lerp(rampStartScale, 1f, (Time.time - chaseStartTime) / rampSeconds) : 1f;
        if (!adaptiveSpeed || targetController == null) return fixedSpeed * speedScale * ramp;
        float t = Mathf.InverseLerp(nearDistance, farDistance, Vector3.Distance(transform.position, targetPlayer.position));
        return targetController.CurrentSpeed * Mathf.Lerp(nearMultiplier, farMultiplier, t) * ease * speedScale * ramp;
    }

    /// <summary>目前是否正在追</summary>
    public bool IsChasing { get { return isChasing; } }

    void Update()
    {
        if (targetPlayer == null) return;
        if (!isChasing) { if (recordingTrail) RecordPlayerPath(); return; }

        RecordPlayerPath();
        canSeePlayer = CheckLineOfSight();

        if (canSeePlayer)
        {
            DirectSprintToPlayer();
        }
        else
        {
            TakeShortcuts();
            CatchUpAlongTrail();
            MoveAlongBreadcrumbs();
        }

        HandleRotation();

        Vector3 gap = targetPlayer.position - transform.position;
        if (touchingPlayer || (new Vector2(gap.x, gap.z).magnitude < catchDistance && Mathf.Abs(gap.y) < 1.2f)) CheckCatchPlayer(targetPlayer);
    }

    void LateUpdate() { FitBetweenWalls(); }

    // 圖片比玩家寬，貼著牆或過窄門時往空的那一邊讓，兩邊都窄就縮一點，不會插進牆裡
    private void FitBetweenWalls()
    {
        if (visual == null) return;
        float right = SideRoom(transform.right), left = SideRoom(-transform.right);
        float shift = (right - left) * 0.5f, width = Mathf.Clamp((right + left) / (2f * visualHalfWidth), 0.5f, 1f);
        float k = 1f - Mathf.Exp(-14f * Time.deltaTime);
        visualShift = Mathf.Lerp(visualShift, shift, k);
        visualWidth = Mathf.Lerp(visualWidth, width, k);
        Vector3 local = visual.localPosition;
        local.x = visualShift / Mathf.Max(0.01f, transform.lossyScale.x);
        visual.localPosition = local;
        if (breath != null) breath.widthScale = visualWidth;
    }

    private float SideRoom(Vector3 dir)
    {
        const float r = 0.06f;
        int n = Physics.SphereCastNonAlloc(transform.position + Vector3.up * 0.15f, r, dir, sightHits, visualHalfWidth - r, obstacleMask, QueryTriggerInteraction.Ignore);
        float room = visualHalfWidth;
        for (int i = 0; i < n; i++)
            if (!Ignored(sightHits[i].transform) && sightHits[i].distance > 0f) room = Mathf.Min(room, sightHits[i].distance + r);
        return room;
    }

    private bool CheckLineOfSight()
    {
        Vector3 to = GetAdjustedPlayerPos();
        if ((to - transform.position).magnitude > sightRange) return false;
        return PathClear(transform.position, to, bodyRadius, true);
    }

    private bool Ignored(Transform t)
    {
        return t == transform || t.IsChildOf(transform) || t == targetPlayer || t.IsChildOf(targetPlayer);
    }

    // 整個身體能不能從 from 直直走到 to：用和身體一樣寬、一樣高的膠囊掃過去，
    // 碰到任何實體的東西（牆、柱子、欄杆、家具）都不算通。忽略觸發區（例如已散開的霧）。
    private bool PathClear(Vector3 from, Vector3 to, float radius, bool endsAtPlayer = false)
    {
        if (Mathf.Abs(to.y - from.y) > maxLevelDifference) return false;
        from.y = to.y = Mathf.Max(from.y, to.y);
        Vector3 d = to - from;
        float len = d.magnitude;
        if (len < 0.01f) return true;
        int n = Physics.CapsuleCastNonAlloc(from + Vector3.up * bodyLow, from + Vector3.up * bodyHigh, radius, d / len, sightHits, len, obstacleMask, QueryTriggerInteraction.Ignore);
        if (n >= sightHits.Length) return false;
        for (int i = 0; i < n; i++)
        {
            if (Ignored(sightHits[i].transform)) continue;
            // 玩家自己貼著牆時，最後一小段一定會碰到那面牆，不算擋住
            if (endsAtPlayer && sightHits[i].distance > 0f && sightHits[i].distance > len - 0.25f) continue;
            return false; // 包含一開始就碰到牆的情況：貼著牆時不直衝，沿著玩家走過的路走
        }
        return true;
    }

    // 鬼和玩家之間沒有隔著牆，才算真的抓到
    private bool CanTouchPlayer()
    {
        Vector3 from = transform.position + Vector3.up * 0.2f, d = targetPlayer.position + Vector3.up * 0.2f - from;
        float len = d.magnitude;
        if (len < 0.05f) return true;
        int n = Physics.RaycastNonAlloc(from, d / len, sightHits, len, obstacleMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!Ignored(sightHits[i].transform)) return false;
        return true;
    }

    // 看不到玩家時，如果前面幾個腳印已經看得到，就略過中間的腳印，不會一格一格繞
    private void TakeShortcuts()
    {
        if (breadcrumbs.Count < 3 || Time.time < nextShortcut) return;
        nextShortcut = Time.time + 0.2f;
        int limit = Mathf.Min(shortcutLookAhead, breadcrumbs.Count - 1);
        for (int i = limit; i >= 1; i--)
        {
            if (PathClear(transform.position, breadcrumbs[i], bodyRadius))
            {
                breadcrumbs.RemoveRange(0, i);
                return;
            }
        }
    }

    // 落後太遠時，沿著玩家走過的路往前移（只在玩家看不到的位置），避免鬼永遠追不上
    private void CatchUpAlongTrail()
    {
        if (maxTrailDistance <= 0f || breadcrumbs.Count < 2) return;
        float total = Vector3.Distance(transform.position, breadcrumbs[0]);
        for (int i = 1; i < breadcrumbs.Count; i++) total += Vector3.Distance(breadcrumbs[i - 1], breadcrumbs[i]);
        if (total <= maxTrailDistance) return;

        Camera cam = VRPlayerRig.Instance != null ? VRPlayerRig.Instance.headCamera : Camera.main;
        float skip = total - maxTrailDistance;
        while (breadcrumbs.Count > 1 && skip > 0f)
        {
            float step = Vector3.Distance(transform.position, breadcrumbs[0]);
            Vector3 next = Vector3.MoveTowards(transform.position, breadcrumbs[0], skip); // 只往前移需要的距離，不會一下跳到玩家旁邊
            if (cam != null && Visible(cam, next)) return;
            transform.position = next;
            if (step <= skip) breadcrumbs.RemoveAt(0);
            skip -= step;
        }
    }

    private static bool Visible(Camera cam, Vector3 p)
    {
        Vector3 v = cam.WorldToViewportPoint(p + Vector3.up);
        if (v.z <= 0f || v.x < -0.1f || v.x > 1.1f || v.y < -0.1f || v.y > 1.1f) return false;
        Vector3 d = p + Vector3.up - cam.transform.position;
        return !Physics.Raycast(cam.transform.position, d.normalized, d.magnitude - 0.3f, ~0, QueryTriggerInteraction.Ignore);
    }

    private void DirectSprintToPlayer()
    {
        breadcrumbs.Clear();
        lastRecordedPosition = GetAdjustedPlayerPos();
        breadcrumbs.Add(lastRecordedPosition);

        StepTowards(GetAdjustedPlayerPos(), ChaseSpeed(sprintSpeed) * Time.deltaTime);
    }

    // 往目標走一步，回傳還剩多少步伐；目標比自己高很多時（從泳池上岸）先快速浮上去，不會從地板裡穿出來
    private float StepTowards(Vector3 target, float distance)
    {
        Vector3 p = transform.position;
        if (target.y - p.y > 0.5f)
        {
            p.y = Mathf.MoveTowards(p.y, target.y, 2.5f * Time.deltaTime);
            Vector3 flat = Vector3.MoveTowards(new Vector3(p.x, 0f, p.z), new Vector3(target.x, 0f, target.z), distance);
            transform.position = new Vector3(flat.x, p.y, flat.z);
            return 0f;
        }
        float gap = Vector3.Distance(p, target);
        transform.position = Vector3.MoveTowards(p, target, distance);
        return Mathf.Max(0f, distance - gap);
    }

    private void MoveAlongBreadcrumbs()
    {
        // 一格一格沿著玩家真的走過的路；玩家走得過去的地方，鬼就不會穿牆
        float left = ChaseSpeed(normalSpeed) * Time.deltaTime;
        while (left > 0f)
        {
            Vector3 targetPoint = breadcrumbs.Count > 0 ? breadcrumbs[0] : GetAdjustedPlayerPos();
            left = StepTowards(targetPoint, left);
            if (breadcrumbs.Count == 0) return;
            if (Vector3.Distance(transform.position, targetPoint) <= reachThreshold) breadcrumbs.RemoveAt(0);
            else return;
        }
    }

    private void RecordPlayerPath()
    {
        Vector3 currentPlayerPos = GetAdjustedPlayerPos();
        if (Vector3.Distance(currentPlayerPos, lastRecordedPosition) >= recordDistance)
        {
            lastRecordedPosition = currentPlayerPos;
            breadcrumbs.Add(lastRecordedPosition);
        }
    }

    private void HandleRotation()
    {
        if (!alwaysFacePlayer) return;

        Vector3 directionToPlayer = targetPlayer.position - transform.position;
        directionToPlayer.y = 0f;

        if (directionToPlayer.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(directionToPlayer);
        }
    }

    private Vector3 GetAdjustedPlayerPos()
    {
        return new Vector3(targetPlayer.position.x, targetPlayer.position.y + heightOffset, targetPlayer.position.z);
    }

    // 同時支援 Trigger 與一般實體 Collision 碰撞
    private void OnTriggerEnter(Collider other)
    {
        if (IsPlayer(other.transform)) touchingPlayer = true;
        CheckCatchPlayer(other.transform);
    }

    private void OnTriggerExit(Collider other) { if (IsPlayer(other.transform)) touchingPlayer = false; }

    private bool IsPlayer(Transform t)
    {
        return targetPlayer != null && (t == targetPlayer || t.IsChildOf(targetPlayer) || t.CompareTag("Player"));
    }

    private void OnCollisionEnter(Collision collision)
    {
        CheckCatchPlayer(collision.transform);
    }

    private void CheckCatchPlayer(Transform hitTransform)
    {
        if (!isChasing || targetPlayer == null) return;

        // 支援直接碰撞 Player 本體、Player 的子物件，或是 Tag 為 Player 的物件；隔著牆不算
        if (IsPlayer(hitTransform) && CanTouchPlayer())
        {
            if (eventManager != null)
            {
                Debug.Log("【成功】鬼抓到玩家，正在呼叫 EventManager 轉場！");
                eventManager.OnPlayerCaught();
            }
            else
            {
                Debug.LogError("【錯誤】鬼抓到玩家了，但鬼身上的 Event Manager 欄位是空的！");
            }
        }
    }

    private void OnDrawGizmos()
    {
        if (!showDebugGizmos || targetPlayer == null) return;

        Vector3 eyeOrigin = transform.position + Vector3.up * eyeHeight;
        Vector3 playerCenter = targetPlayer.position + Vector3.up * eyeHeight;

        if (canSeePlayer)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(eyeOrigin, playerCenter);
        }
        else if (breadcrumbs != null && breadcrumbs.Count > 0)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawLine(transform.position, breadcrumbs[0]);
            for (int i = 0; i < breadcrumbs.Count - 1; i++)
            {
                Gizmos.DrawSphere(breadcrumbs[i], 0.12f);
                Gizmos.DrawLine(breadcrumbs[i], breadcrumbs[i + 1]);
            }
        }
    }
}
