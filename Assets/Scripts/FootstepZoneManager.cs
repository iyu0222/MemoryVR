using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class FootstepZoneManager : MonoBehaviour
{
    [System.Serializable]
    public class SurfaceGroup
    {
        public string surfaceName = "草地";
        public List<GameObject> targetObjects = new List<GameObject>();
        public AudioClip[] footstepSounds;
        [Tooltip("一步一步的單步音效（有的話就一步播一個，隨機挑，不再循環同一段錄音）")]
        public AudioClip[] stepClips;
        [Range(0f, 1f)] public float volume = 0.8f;
        public float heightTolerance = 2.0f;
        public float fallbackRadius = 2.0f;
    }

    [Header("玩家設定")]
    public Transform playerTransform;
    public float minMoveSpeed = 0.1f;

    [Header("離地判定設定")]
    [Tooltip("勾選後，跳躍在空中時不會播放走路音效")]
    public bool checkGrounded = true;
    [Tooltip("若玩家沒有 CharacterController，改用腳底向下射線偵測地面的距離")]
    public float groundRayDistance = 0.25f;

    [Header("預設一般走路音效（未接觸任何清單物體時播放）")]
    public AudioClip[] defaultFootstepSounds;
    [Range(0f, 1f)] public float defaultVolume = 0.8f;
    public AudioClip[] defaultStepClips;

    [Header("一步一步播放")]
    [Tooltip("有單步音效時，依照走過的距離一步播一個，音高和音量每步都有一點不同")]
    public bool stepByStep = true;
    [Tooltip("走多遠算一步（公尺）")]
    public float strideLength = 1.35f;
    public float minStepInterval = 0.22f;
    [Range(0f, 0.2f)] public float pitchJitter = 0.07f;
    [Range(0f, 0.4f)] public float volumeJitter = 0.15f;

    [Header("走路速度")]
    [Tooltip("走得慢時腳步聲變慢、變輕；跑起來恢復原本的速度")]
    public bool pitchBySpeed = true;
    public float slowSpeed = 2.5f;
    public float fastSpeed = 6f;
    [Range(0.5f, 1f)] public float slowPitch = 0.84f;
    [Range(0.5f, 1f)] public float slowVolume = 0.75f;

    [Header("特殊地表材質與音效清單")]
    public List<SurfaceGroup> surfaceGroups = new List<SurfaceGroup>();

    private AudioSource audioSource;
    private Collider playerCollider;
    private CharacterController characterController;
    private Vector3 lastPlayerPos;

    private int currentState = -2;
    private bool isPaused = false;
    private float smoothSpeed;
    private float baseVolume = 1f;
    private bool ready = false;
    private float strideAccum, lastStepTime;
    private int lastStepClip = -1;
    private bool wasMoving;
    private float stepPitch = 1f;
    private float lastGroundedTime = -10f, idleFor = 10f;

    /// <summary>目前一共播過幾步（測試用）</summary>
    public int StepsPlayed { get; private set; }

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.Stop();
    }

    void Start()
    {
        audioSource.Stop();
        Invoke(nameof(EnableDetection), 0.3f);
    }

    void EnableDetection()
    {
        if (playerTransform != null)
        {
            playerCollider = playerTransform.GetComponentInChildren<Collider>();
            characterController = playerTransform.GetComponentInChildren<CharacterController>();
            lastPlayerPos = playerTransform.position;
            ready = true;
        }
    }

    void Update()
    {
        if (!ready || playerTransform == null || Time.deltaTime <= 0f) return;

        Vector3 currentPos = playerTransform.position;
        float speed = new Vector3(currentPos.x - lastPlayerPos.x, 0f, currentPos.z - lastPlayerPos.z).magnitude / Time.deltaTime;
        lastPlayerPos = currentPos;
        smoothSpeed = Mathf.Lerp(smoothSpeed, Mathf.Min(speed, 9f), Time.deltaTime * 6f);
        if (pitchBySpeed)
        {
            float k = Mathf.InverseLerp(slowSpeed, fastSpeed, smoothSpeed);
            audioSource.pitch = Mathf.Lerp(slowPitch, 1f, k);
            audioSource.volume = baseVolume * Mathf.Lerp(slowVolume, 1f, k);
        }

        Vector3 footPos = playerCollider != null
            ? new Vector3(playerCollider.bounds.center.x, playerCollider.bounds.min.y, playerCollider.bounds.center.z)
            : currentPos;

        // 1. 偵測目前踩在哪個狀態（-1 代表一般地面，0 以上代表清單中的特殊材質）
        int targetState = -1;
        AudioClip[] targetClips = defaultFootstepSounds;
        AudioClip[] targetSteps = defaultStepClips;
        float targetVol = defaultVolume;

        int hitIndex = FindTouchedGroupIndex(footPos);
        if (hitIndex >= 0)
        {
            targetState = hitIndex;
            targetClips = surfaceGroups[hitIndex].footstepSounds;
            targetSteps = surfaceGroups[hitIndex].stepClips;
            targetVol = surfaceGroups[hitIndex].volume;
        }

        if (stepByStep && targetSteps != null && targetSteps.Length > 0)
        {
            if (currentState != -2) StopAndReset(); // 從循環錄音切過來時先停掉（一步一步的音效不會被停）
            // 上面依速度調的音高、音量是給循環錄音用的；一步一步播放時音量放在每一步裡
            audioSource.volume = 1f;
            audioSource.pitch = stepPitch;
            // CharacterController 的著地判定走路時偶爾會閃一下，所以 0.2 秒內著地過都算在地上
            if (!checkGrounded || CheckIsGrounded(footPos)) lastGroundedTime = Time.time;
            bool moving = Time.time - lastGroundedTime < 0.2f && speed > minMoveSpeed;
            if (moving && !wasMoving && idleFor > 0.35f) strideAccum = strideLength * 0.65f; // 停下來再起步，很快就有第一步
            wasMoving = moving;
            idleFor = moving ? 0f : idleFor + Time.deltaTime;
            if (moving)
            {
                strideAccum += speed * Time.deltaTime;
                if (strideAccum >= strideLength && Time.time - lastStepTime >= minStepInterval) PlayStep(targetSteps, targetVol);
            }
            return;
        }

        // 2. 若目標狀態沒有設定任何音效，則停止播放
        if (targetClips == null || targetClips.Length == 0)
        {
            StopAndReset();
            return;
        }

        // 3. 檢查是否在地面上（跳躍在空中時視為未接觸地面）
        bool isGrounded = !checkGrounded || CheckIsGrounded(footPos);

        // 4. 必須「在地面上」且「有水平移動」才播放或繼續；停下或跳起時暫停
        if (isGrounded && speed > minMoveSpeed)
        {
            if (currentState != targetState)
            {
                StartNewStateSound(targetState, targetClips, targetVol);
            }
            else if (isPaused)
            {
                audioSource.UnPause();
                isPaused = false;
            }
            else if (!audioSource.isPlaying)
            {
                StartNewStateSound(targetState, targetClips, targetVol);
            }
        }
        else
        {
            if (audioSource.isPlaying && !isPaused)
            {
                audioSource.Pause();
                isPaused = true;
            }
        }
    }

    private bool CheckIsGrounded(Vector3 footPos)
    {
        // 優先使用 CharacterController 內建的著地狀態
        if (characterController != null)
        {
            return characterController.isGrounded;
        }

        // 若沒有 CharacterController，從腳底稍微上方往正下方發射短射線偵測地面
        Vector3 rayOrigin = footPos + Vector3.up * 0.05f;
        return Physics.Raycast(rayOrigin, Vector3.down, groundRayDistance + 0.05f);
    }

    private void StartNewStateSound(int state, AudioClip[] clips, float vol)
    {
        currentState = state;
        isPaused = false;
        audioSource.loop = clips.Length == 1;
        audioSource.clip = clips[Random.Range(0, clips.Length)];
        baseVolume = vol;
        audioSource.volume = vol;
        audioSource.Play();
    }

    private void PlayStep(AudioClip[] clips, float vol)
    {
        strideAccum = 0f;
        lastStepTime = Time.time;
        int i = Random.Range(0, clips.Length);
        if (clips.Length > 1 && i == lastStepClip) i = (i + 1 + Random.Range(0, clips.Length - 1)) % clips.Length;
        lastStepClip = i;
        float k = pitchBySpeed ? Mathf.InverseLerp(slowSpeed, fastSpeed, smoothSpeed) : 1f;
        stepPitch = Mathf.Lerp(slowPitch + 0.08f, 1f, k) * (1f + Random.Range(-pitchJitter, pitchJitter));
        audioSource.pitch = stepPitch;
        float v = vol * Mathf.Lerp(slowVolume, 1f, k) * (1f + Random.Range(-volumeJitter, volumeJitter * 0.5f));
        audioSource.PlayOneShot(clips[i], Mathf.Clamp01(v));
        StepsPlayed++;
    }

    private void StopAndReset()
    {
        if (audioSource.isPlaying || isPaused)
        {
            audioSource.Stop();
        }
        isPaused = false;
        currentState = -2;
    }

    private int FindTouchedGroupIndex(Vector3 footPos)
    {
        for (int i = 0; i < surfaceGroups.Count; i++)
        {
            var group = surfaceGroups[i];
            if (group.targetObjects == null) continue;

            foreach (var obj in group.targetObjects)
            {
                if (obj == null || !obj.activeInHierarchy) continue;

                foreach (var col in obj.GetComponentsInChildren<Collider>())
                {
                    if (!col.enabled) continue;
                    Bounds b = col.bounds;
                    b.Expand(new Vector3(0.5f, group.heightTolerance * 2f, 0.5f));
                    if (b.Contains(footPos)) return i;
                }

                foreach (var rend in obj.GetComponentsInChildren<Renderer>())
                {
                    if (!rend.enabled) continue;
                    Bounds b = rend.bounds;
                    b.Expand(new Vector3(0.5f, group.heightTolerance * 2f, 0.5f));
                    if (b.Contains(footPos)) return i;
                }

                float dist = Vector2.Distance(new Vector2(footPos.x, footPos.z), new Vector2(obj.transform.position.x, obj.transform.position.z));
                if (dist <= group.fallbackRadius && Mathf.Abs(footPos.y - obj.transform.position.y) <= group.heightTolerance)
                {
                    return i;
                }
            }
        }
        return -1;
    }
}
