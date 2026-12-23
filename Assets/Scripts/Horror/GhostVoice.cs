using UnityEngine;

/// <summary>
/// 追逐時鬼每隔幾秒笑一聲或低吟一聲，聲音從鬼的位置傳來：
/// 聽得出牠在背後多遠、從哪個方向追上來，也不會一直是同一個聲音。
/// </summary>
public class GhostVoice : MonoBehaviour
{
    public NextbotHybridChase ghost;
    [Tooltip("主要的笑聲（會隨機變換音高）")]
    public AudioClip[] laughs;
    [Tooltip("偶爾穿插的低吟")]
    public AudioClip[] moans;
    [Range(0f, 1f)] public float moanChance = 0.3f;
    [Tooltip("鬼身上原本一直循環的笑聲。追逐開始後讓它笑完這一次就停，改由這裡輪流換聲音")]
    public AudioSource loopingLaugh;
    [Tooltip("等現身時那聲笑完才開始")]
    public bool waitForRevealLaugh = true;
    public float firstDelay = 1f;
    [Tooltip("上一聲結束後，隔幾秒再出聲")]
    public float minGap = 1.5f;
    public float maxGap = 4.5f;
    [Range(0f, 1f)] public float volume = 0.85f;
    public float minDistance = 2f;
    public float maxDistance = 30f;

    /// <summary>追逐中已經出聲幾次（測試用）</summary>
    public int Voiced { get; private set; }

    private AudioSource source;
    private float next = -1f;
    private int lastLaugh = -1, lastMoan = -1;
    private bool wasChasing;

    void Awake()
    {
        if (ghost == null) ghost = GetComponent<NextbotHybridChase>();
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = minDistance;
        source.maxDistance = maxDistance;
        source.dopplerLevel = 0f;
    }

    void Update()
    {
        bool chasing = ghost != null && ghost.IsChasing && Time.timeScale > 0f;
        if (chasing && !wasChasing)
        {
            next = Time.time + firstDelay;
            if (loopingLaugh != null)
            {
                loopingLaugh.loop = false; // 同一段笑聲不再一直重複
                if (waitForRevealLaugh && loopingLaugh.isPlaying && loopingLaugh.clip != null)
                    next = Time.time + (loopingLaugh.clip.length - loopingLaugh.time) / Mathf.Max(0.1f, loopingLaugh.pitch) + Random.Range(minGap, maxGap);
            }
        }
        wasChasing = chasing;
        if (!chasing || Time.time < next) return;

        bool moan = moans != null && moans.Length > 0 && Random.value < moanChance;
        AudioClip clip = moan ? SfxPool.Pick(moans, null, ref lastMoan) : SfxPool.Pick(laughs, null, ref lastLaugh);
        if (clip != null)
        {
            source.pitch = moan ? Random.Range(0.8f, 1f) : Random.Range(0.85f, 1.12f);
            source.PlayOneShot(clip, volume * (moan ? 0.8f : 1f));
            Voiced++;
        }
        next = Time.time + (clip != null ? clip.length / source.pitch : 0f) + Random.Range(minGap, maxGap);
    }

    void OnDisable() { wasChasing = false; }
}
