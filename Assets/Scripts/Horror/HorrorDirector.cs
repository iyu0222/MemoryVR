using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 追逐開始前的恐怖鋪陳：每個房間的環境音，以及撿蛋時觸發的異狀。
/// 追逐開始後完全停手，交給 ChaseEventManager。
/// </summary>
public class HorrorDirector : MonoBehaviour
{
    [Header("系統引用")]
    public LevelCollectManager level;
    public ChaseEventManager chase;
    public Transform player;
    public Camera viewCamera;
    public Light sun;

    [Header("環境音（依房間順序）")]
    public AudioClip[] roomAmbience;
    [Range(0f, 1f)] public float ambienceVolume = 0.4f;
    public float ambienceFadeSeconds = 3f;
    [Tooltip("每個房間的環境光強度，越後面越暗")]
    public float[] roomLight = { 0.9f, 0.76f, 0.6f, 0.46f };

    [Header("異狀音效")]
    public AudioClip laugh;
    [Tooltip("背後的笑聲隨機從這裡挑（例如原本的和倒放的；空的就只用上面那個）")]
    public AudioClip[] laughs;
    private int lastLaugh = -1;
    public AudioClip sting;
    [Tooltip("更多的驚嚇音效，隨機輪流播放（空的就只用上面那個）")]
    public AudioClip[] stings;
    public AudioClip followSteps;
    [Tooltip("跟蹤的腳步改成一步一步播（有的話就不用上面那段循環錄音）")]
    public AudioClip[] followStepClips;
    public float followStepInterval = 0.5f;
    [Range(0f, 1f)] public float followStepVolume = 0.7f;
    private float followTimer;
    /// <summary>跟蹤的腳步一共響了幾步（測試用）</summary>
    public int FollowStepsPlayed { get; private set; }
    private int lastFollowStep = -1;

    [Header("遊戲室：會看著玩家的玩具熊")]
    public Transform teddy;
    [Tooltip("收集到第 2 顆蛋後，玩具熊趁玩家沒看時移動到這裡")]
    public Vector3 teddySpot = new Vector3(9.9f, 0.03f, -30.2f);

    [Header("花廊與泳池：遠處的人影")]
    public GameObject figure;
    public Vector3[] corridorSpots;
    public Vector3[] poolSpots;
    [Tooltip("玩家靠近到這個距離，人影就消失")]
    public float figureVanishDistance = 7f;

    [Header("後室：牆上的眼睛")]
    public GameObject eyeBall;
    public GameObject eyeLid;
    public float eyeScale = 0.16f;

    [Header("越來越詭異的蛋")]
    public AudioClip heartbeat;

    [Header("隨機的怪聲（耳邊細語、敲牆）")]
    public AudioClip whisper;
    public AudioClip knock;
    [Tooltip("更多耳邊細語，隨機輪流播放")]
    public AudioClip[] whispers;
    [Tooltip("更多敲牆、木頭聲、門軸聲，隨機輪流播放")]
    public AudioClip[] knocks;
    private int lastWhisper = -1, lastKnock = -1, lastSting = -1;
    [Tooltip("兩次怪聲之間至少隔幾秒（越後面的房間越頻繁）")]
    public float scareMinGap = 28f;
    public float scareMaxGap = 50f;

    public int Room { get; private set; }
    public bool Running { get { return chase != null && !chase.ChaseStarted && !GameFlowManager.InLobby; } }

    private readonly AudioSource[] ambience = new AudioSource[2];
    private int activeSource;
    private AudioSource stepSource;
    private readonly List<GameObject> spawnedEyes = new List<GameObject>();
    private bool teddyWatching, flickering, following, blinking, stopped;
    private Vector3 lastPlayerPos;
    private float movedRecently;
    private Coroutine figureRoutine;
    private float nextScare;

    void Start()
    {
        for (int i = 0; i < 2; i++)
        {
            ambience[i] = gameObject.AddComponent<AudioSource>();
            ambience[i].loop = true;
            ambience[i].playOnAwake = false;
            ambience[i].volume = 0f;
        }
        GameObject steps = new GameObject("FollowSteps");
        steps.transform.SetParent(transform);
        stepSource = steps.AddComponent<AudioSource>();
        stepSource.clip = followSteps;
        stepSource.loop = true;
        stepSource.playOnAwake = false;
        stepSource.spatialBlend = 1f;
        stepSource.minDistance = 1.5f;
        stepSource.pitch = 0.82f;

        if (figure != null) figure.SetActive(false);
        lastPlayerPos = player.position;
        SetupEggs();
        level.ItemCollected += OnItemCollected;
        level.RoomEntered += EnterRoom;
        EnterRoom(0);
        nextScare = Time.time + scareMaxGap;
    }

    void OnDestroy()
    {
        if (level == null) return;
        level.ItemCollected -= OnItemCollected;
        level.RoomEntered -= EnterRoom;
    }

    void Update()
    {
        if (!Running)
        {
            if (!stopped) StopEverything();
            FadeAmbience(-1);
            return;
        }
        if (stopped) { stopped = false; EnterRoom(Room); }

        FadeAmbience(activeSource);

        if (!blinking && !flickering)
        {
            float target = roomLight[Mathf.Clamp(Room, 0, roomLight.Length - 1)];
            RenderSettings.ambientIntensity = Mathf.MoveTowards(RenderSettings.ambientIntensity, target, Time.deltaTime * 0.15f);
        }

        Vector3 moved = player.position - lastPlayerPos;
        moved.y = 0f;
        lastPlayerPos = player.position;
        // 玩家停下後，跟蹤的腳步聲會多走一小段
        if (Time.deltaTime > 0f && moved.magnitude / Time.deltaTime > 0.5f) movedRecently = 0.9f;
        else movedRecently -= Time.deltaTime;

        UpdateTeddy();
        UpdateFollowSteps();
        UpdateRandomScares();
    }

    // 每隔一段時間在玩家身邊發出怪聲：耳邊細語（很近、偏左或偏右）或背後的敲牆聲
    private void UpdateRandomScares()
    {
        if (Time.time < nextScare) return;
        float pace = Mathf.Lerp(1f, 0.55f, Room / 3f);
        nextScare = Time.time + Random.Range(scareMinGap, scareMaxGap) * pace;
        if (blinking || flickering || figureRoutine != null) return;

        Transform cam = viewCamera.transform;
        Vector3 flat = cam.forward; flat.y = 0f; flat.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, flat) * (Random.value < 0.5f ? -1f : 1f);
        if (Room >= 1 && whisper != null && Random.value < 0.6f)
            PlayAt(SfxPool.Pick(whispers, whisper, ref lastWhisper), cam.position + side * 0.7f - flat * 0.3f, 0.5f, Random.Range(0.85f, 1.05f), 0.4f);
        else if (knock != null || (knocks != null && knocks.Length > 0))
            PlayAt(SfxPool.Pick(knocks, knock, ref lastKnock), cam.position - flat * Random.Range(2.5f, 4.5f) + side * 1.5f, 0.7f, Random.Range(0.8f, 1.05f), 2f);
    }

    // 第一個房間的蛋保持正常，之後每個房間更怪一點
    private void SetupEggs()
    {
        for (int room = 1; room < level.stages.Count; room++)
        {
            foreach (CollectibleItem egg in level.stages[room].collectibles)
            {
                if (egg == null) continue;
                EggOddity odd = egg.gameObject.AddComponent<EggOddity>();
                odd.kind = (EggOddity.Kind)Mathf.Min(room - 1, 2);
                odd.player = player;
                odd.heartbeat = heartbeat;
                odd.viewCamera = viewCamera;
            }
        }
    }

    // ---------- 環境音 ----------

    private void EnterRoom(int room)
    {
        Room = room;
        if (roomAmbience == null || room >= roomAmbience.Length || roomAmbience[room] == null) return;
        activeSource = 1 - activeSource;
        ambience[activeSource].clip = roomAmbience[room];
        ambience[activeSource].Play();
    }

    private void FadeAmbience(int target)
    {
        for (int i = 0; i < 2; i++)
        {
            float goal = i == target ? ambienceVolume : 0f;
            ambience[i].volume = Mathf.MoveTowards(ambience[i].volume, goal, ambienceVolume / Mathf.Max(0.1f, ambienceFadeSeconds) * Time.deltaTime);
            if (goal == 0f && ambience[i].volume == 0f && ambience[i].isPlaying) ambience[i].Stop();
        }
    }

    // ---------- 異狀 ----------

    private void OnItemCollected(int room, int count, int total)
    {
        if (!Running) return;

        if (room == 0)
        {
            if (count == 1) teddyWatching = true;
            if (count == 2) StartCoroutine(MoveTeddy());
        }
        else if (room == 1)
        {
            if (count == 1) ShowFigure(corridorSpots);
            if (count == total) StartCoroutine(LaughBehind(1.5f, 3f, 0.5f));
        }
        else if (room == 2)
        {
            if (count == 1 || count == 3) ShowFigure(poolSpots);
            if (count == total) StartCoroutine(LaughBehind(2f, 4f, 0.6f));
        }
        else if (room == 3)
        {
            if (count == 1) following = true;
            if (count == 2) StartCoroutine(Flicker(1.6f));
            if (count == 3) StartCoroutine(OpenEyes(6));
            if (count == 4) { StartCoroutine(Flicker(2.4f)); StartCoroutine(LaughBehind(2.6f, 2.5f, 0.7f)); }
            if (count == total) StartCoroutine(OpenEyes(12));
        }
    }

    private void UpdateTeddy()
    {
        if (!teddyWatching || teddy == null || Room > 1 || CanSee(teddy.position, 1f)) return;
        FaceTeddy();
    }

    private void FaceTeddy()
    {
        Vector3 to = player.position - teddy.position;
        float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        PlaceTeddy(teddy.position, yaw);
    }

    private void PlaceTeddy(Vector3 pos, float yaw)
    {
        // 模型的上方是 Z 軸，所以先立起來再轉向
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-90f, 0f, 0f);
        Rigidbody rb = teddy.GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        teddy.SetPositionAndRotation(pos, rot);
    }

    private IEnumerator MoveTeddy()
    {
        // 只在舊位置和新位置都看不到時移動，玩家回頭才會發現
        for (float t = 0f; t < 60f && Running; t += Time.deltaTime)
        {
            bool clear = (player.position - teddySpot).magnitude > 2f;
            if (clear && !CanSee(teddy.position, 1f) && !CanSee(teddySpot, 1f))
            {
                PlaceTeddy(teddySpot, 0f);
                FaceTeddy();
                PlayAt(laugh, teddySpot + Vector3.up * 0.5f, 0.35f, 1.15f, 2.5f);
                yield break;
            }
            yield return null;
        }
    }

    private void ShowFigure(Vector3[] spots)
    {
        if (figure == null || spots == null || spots.Length == 0) return;
        if (figureRoutine != null) StopCoroutine(figureRoutine);
        figureRoutine = StartCoroutine(FigureRoutine(spots));
    }

    private IEnumerator FigureRoutine(Vector3[] spots)
    {
        figure.SetActive(false);
        int spot = -1;
        for (float t = 0f; t < 40f && spot < 0; t += 0.25f)
        {
            yield return new WaitForSeconds(0.25f);
            if (!Running) yield break;
            spot = BestSpot(spots);
        }
        if (spot < 0) yield break;

        // 燈光暗一下，人影就站在那裡
        yield return StartCoroutine(Blink(0.18f, () =>
        {
            figure.transform.position = spots[spot];
            FaceFigure();
            figure.SetActive(true);
        }));

        float seen = 0f;
        for (float t = 0f; t < 20f && Running; t += Time.deltaTime)
        {
            FaceFigure();
            bool visible = CanSee(figure.transform.position + Vector3.up, 0f);
            if (visible) seen += Time.deltaTime;
            bool close = Vector3.Distance(player.position, figure.transform.position) < figureVanishDistance;
            // 看夠久、靠太近，或看過後移開視線就消失
            if (seen > 3.5f || close || (seen > 0.6f && !visible)) break;
            yield return null;
        }
        if (seen > 0.6f)
        {
            PlayAt(SfxPool.Pick(stings, sting, ref lastSting), viewCamera.transform.position, 0.6f, Random.Range(0.92f, 1.05f), 0f);
            yield return StartCoroutine(Blink(0.22f, () => figure.SetActive(false)));
        }
        figure.SetActive(false);
        figureRoutine = null;
    }

    private void FaceFigure()
    {
        Vector3 to = player.position - figure.transform.position;
        figure.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 0f);
    }

    // 找一個在視線範圍內、沒有被擋住，而且夠遠的位置
    private int BestSpot(Vector3[] spots)
    {
        int best = -1;
        float bestAngle = 35f;
        Transform cam = viewCamera.transform;
        for (int i = 0; i < spots.Length; i++)
        {
            Vector3 chest = spots[i] + Vector3.up * 1.2f;
            Vector3 dir = chest - cam.position;
            if (dir.magnitude < figureVanishDistance + 2f) continue;
            float angle = Vector3.Angle(cam.forward, dir);
            if (angle < bestAngle && !Physics.Raycast(cam.position + dir.normalized * 0.7f, dir.normalized, dir.magnitude - 1f, ~0, QueryTriggerInteraction.Ignore))
            {
                best = i;
                bestAngle = angle;
            }
        }
        return best;
    }

    private IEnumerator LaughBehind(float delay, float distance, float volume)
    {
        yield return new WaitForSeconds(delay);
        if (!Running) yield break;
        Vector3 back = -viewCamera.transform.forward;
        back.y = 0f;
        PlayAt(SfxPool.Pick(laughs, laugh, ref lastLaugh), viewCamera.transform.position + back.normalized * distance, volume, Random.Range(0.8f, 0.92f), 2f);
    }

    private void UpdateFollowSteps()
    {
        bool on = following && Room == 3 && movedRecently > 0f;
        if (on)
        {
            Vector3 back = -viewCamera.transform.forward;
            back.y = 0f;
            stepSource.transform.position = player.position + back.normalized * 3.5f;
        }
        if (followStepClips != null && followStepClips.Length > 0)
        {
            if (stepSource.loop) { stepSource.Stop(); stepSource.loop = false; stepSource.clip = null; } // 不用循環錄音
            if (!on) { followTimer = 0.15f; return; }
            followTimer -= Time.deltaTime;
            if (followTimer <= 0f)
            {
                followTimer = followStepInterval * Random.Range(0.9f, 1.1f);
                stepSource.pitch = Random.Range(0.76f, 0.88f);
                stepSource.PlayOneShot(SfxPool.Pick(followStepClips, null, ref lastFollowStep), followStepVolume * Random.Range(0.85f, 1f));
                FollowStepsPlayed++;
            }
            return;
        }
        if (on && !stepSource.isPlaying) stepSource.Play();
        else if (!on && stepSource.isPlaying) stepSource.Pause();
    }

    private IEnumerator OpenEyes(int count)
    {
        yield return new WaitForSeconds(1.2f);
        if (!Running || eyeBall == null || eyeLid == null) yield break;
        ClearEyes();

        // 在玩家背後的牆上張開眼睛
        Vector3 origin = viewCamera.transform.position;
        Vector3 back = -viewCamera.transform.forward;
        back.y = 0f;
        for (int i = 0; i < count; i++)
        {
            float yaw = Mathf.Lerp(-75f, 75f, count > 1 ? (float)i / (count - 1) : 0.5f) + Random.Range(-5f, 5f);
            Vector3 dir = Quaternion.Euler(Random.Range(-14f, 8f), yaw, 0f) * back.normalized;
            RaycastHit hit;
            if (!Physics.Raycast(origin, dir, out hit, 14f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (hit.distance < 1f || Mathf.Abs(hit.normal.y) > 0.3f) continue;
            SpawnEye(hit.point + hit.normal * 0.05f, hit.normal);
        }
        float opened = 0f, seen = 0f;
        while (Running && opened < 25f && seen < 4f)
        {
            opened += Time.deltaTime;
            foreach (GameObject e in spawnedEyes) if (CanSee(e.transform.position, 0f)) { seen += Time.deltaTime; break; }
            yield return null;
        }
        if (seen > 0f) yield return StartCoroutine(Blink(0.25f, ClearEyes));
        else ClearEyes();
    }

    private void SpawnEye(Vector3 pos, Vector3 normal)
    {
        GameObject root = new GameObject("WallEye");
        root.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(normal));
        float s = eyeScale * Random.Range(0.7f, 1.3f);
        foreach (GameObject part in new[] { eyeLid, eyeBall })
        {
            GameObject copy = Instantiate(part, root.transform);
            EyeballTracker tracker = copy.GetComponent<EyeballTracker>();
            copy.transform.localPosition = Vector3.zero;
            copy.transform.localRotation = Quaternion.Euler(tracker != null ? tracker.modelRotationOffset : Vector3.zero);
            copy.transform.localScale = Vector3.one * s;
            if (tracker != null)
            {
                tracker.maxLookAngle = part == eyeLid ? 10f : 35f;
                tracker.targetHeightOffset = 0.4f; // 牆上的眼睛很近，要看著玩家的臉
            }
            foreach (Collider c in copy.GetComponentsInChildren<Collider>()) c.enabled = false;
            copy.SetActive(true);
        }
        spawnedEyes.Add(root);
    }

    private void ClearEyes()
    {
        foreach (GameObject e in spawnedEyes) if (e != null) Destroy(e);
        spawnedEyes.Clear();
    }

    // ---------- 燈光 ----------

    // 單次短暫變暗（不連續閃爍）
    private IEnumerator Blink(float seconds, System.Action inTheDark)
    {
        blinking = true;
        float old = RenderSettings.ambientIntensity;
        bool sunOn = sun != null && sun.enabled;
        RenderSettings.ambientIntensity = 0.05f;
        if (sun != null) sun.enabled = false;
        yield return new WaitForSeconds(seconds * 0.5f);
        inTheDark();
        yield return new WaitForSeconds(seconds * 0.5f);
        if (sun != null) sun.enabled = sunOn;
        if (Running) RenderSettings.ambientIntensity = old;
        blinking = false;
    }

    // 日光燈不穩：每秒變化不超過 3 次，避免刺激光敏感的玩家
    private IEnumerator Flicker(float seconds)
    {
        if (flickering) yield break;
        flickering = true;
        float normal = roomLight[Mathf.Clamp(Room, 0, roomLight.Length - 1)];
        for (float t = 0f; t < seconds && Running;)
        {
            float step = Random.Range(0.34f, 0.5f);
            RenderSettings.ambientIntensity = RenderSettings.ambientIntensity < normal * 0.9f ? normal : normal * (1f - 0.8f * ComfortSettings.LightPulseScale);
            yield return new WaitForSeconds(step);
            t += step;
        }
        if (Running) RenderSettings.ambientIntensity = normal;
        flickering = false;
    }

    // ---------- 共用 ----------

    private bool CanSee(Vector3 point, float radius)
    {
        Transform cam = viewCamera.transform;
        Vector3 dir = point - cam.position;
        float margin = Mathf.Atan2(radius, Mathf.Max(0.1f, dir.magnitude)) * Mathf.Rad2Deg;
        if (Vector3.Angle(cam.forward, dir) > 58f + margin) return false;
        // radius > 0 用在「確定沒看到才動手」的情況，不考慮遮擋，寧可保守
        if (radius > 0f) return true;
        return !Physics.Raycast(cam.position + dir.normalized * 0.7f, dir.normalized, Mathf.Max(0f, dir.magnitude - 1f), ~0, QueryTriggerInteraction.Ignore);
    }

    private void PlayAt(AudioClip clip, Vector3 pos, float volume, float pitch, float minDistance)
    {
        if (clip == null) return;
        GameObject go = new GameObject("HorrorSound");
        go.transform.position = pos;
        AudioSource s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.volume = volume;
        s.pitch = pitch;
        s.spatialBlend = minDistance > 0f ? 1f : 0f;
        s.minDistance = Mathf.Max(0.1f, minDistance);
        s.Play();
        Destroy(go, clip.length / pitch + 0.2f);
    }

    private void StopEverything()
    {
        stopped = true;
        StopAllCoroutines();
        figureRoutine = null;
        if (blinking && sun != null) sun.enabled = true;
        teddyWatching = flickering = following = blinking = false;
        if (stepSource.isPlaying) stepSource.Stop();
        if (figure != null) figure.SetActive(false);
        ClearEyes();
    }
}
