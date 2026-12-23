using UnityEngine;

/// <summary>
/// 追逐時，鬼越近心跳越快越大聲，手把也會跟著心跳震動。
/// 不看畫面也知道牠在背後。
/// </summary>
public class ChaseDread : MonoBehaviour
{
    public ChaseEventManager chase;
    public Transform player;
    public AudioClip heartbeat;
    [Tooltip("鬼在這個距離外完全聽不到心跳")]
    public float farDistance = 14f;
    [Tooltip("鬼在這個距離內心跳最大聲最快")]
    public float nearDistance = 2.5f;
    [Range(0f, 1f)] public float maxVolume = 0.9f;
    [Tooltip("手把跟著心跳震動")]
    public bool haptics = true;

    /// <summary>0 = 很安全，1 = 鬼就在旁邊</summary>
    public float Intensity { get; private set; }

    private AudioSource source;
    private NextbotHybridChase[] ghosts = new NextbotHybridChase[0];
    private float nextScan, nextBeat;

    void Start()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.clip = heartbeat;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 0f;
    }

    void Update()
    {
        bool on = chase != null && chase.IsChaseRunning && !PauseMenu.Paused;
        float target = 0f;
        if (on)
        {
            if (Time.time >= nextScan)
            {
                nextScan = Time.time + 0.5f;
                ghosts = FindObjectsByType<NextbotHybridChase>(FindObjectsSortMode.None);
            }
            float nearest = float.MaxValue;
            foreach (NextbotHybridChase g in ghosts)
                if (g != null && g.isActiveAndEnabled && g.IsChasing)
                    nearest = Mathf.Min(nearest, Vector3.Distance(g.transform.position, player.position));
            target = Mathf.InverseLerp(farDistance, nearDistance, nearest);
        }
        Intensity = Mathf.MoveTowards(Intensity, target, Time.deltaTime * 1.5f);

        if (source.clip != null)
        {
            source.volume = Intensity * maxVolume;
            source.pitch = 0.9f + 0.55f * Intensity;
            if (Intensity > 0.01f && !source.isPlaying) source.Play();
            else if (Intensity <= 0.01f && source.isPlaying) source.Stop();
        }

        if (haptics && VRPlayerRig.IsActive && Intensity > 0.15f && Time.time >= nextBeat)
        {
            float bpm = Mathf.Lerp(70f, 150f, Intensity);
            nextBeat = Time.time + 60f / bpm;
            VRPlayerRig.Rumble(0.12f + 0.45f * Intensity, 0.07f);
        }
    }
}
