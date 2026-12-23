using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 追逐時一進到泳池，水裡會再浮出幾隻鬼一起追。
/// 牠們比主要的鬼慢一點：一直跑就甩得掉，猶豫就會被抓。
/// 被抓到後全部消失，重新進泳池時會再出現。
/// </summary>
public class ChaseExtraGhosts : MonoBehaviour
{
    public ChaseEventManager chase;
    [Tooltip("複製這隻鬼的外觀與設定")]
    public NextbotHybridChase template;
    public Transform player;

    [Header("泳池範圍（玩家進入就觸發）")]
    public Vector3 zoneCenter = new Vector3(-3.5f, 2f, 15.5f);
    public Vector3 zoneSize = new Vector3(19.5f, 9f, 22f);

    [Header("額外的鬼")]
    [Tooltip("從水裡浮出來的位置（水面下）；數量 = 會出現幾隻")]
    public Vector3[] spawnPoints = { new Vector3(3.5f, -3.2f, 20f), new Vector3(4.5f, -3.2f, 10.5f) };
    [Tooltip("浮出水面後停在多高")]
    public float surfaceY = -0.6f;
    [Tooltip("玩家進入後等幾秒才開始浮出")]
    public float delay = 0.6f;
    [Tooltip("浮出水面花幾秒，之後才開始追")]
    public float riseSeconds = 2.2f;
    [Tooltip("相對主要的鬼的速度")]
    [Range(0.3f, 1.2f)] public float speedScale = 0.75f;
    [Tooltip("每隻鬼之間間隔幾秒出現")]
    public float stagger = 0.9f;

    [Header("聲音")]
    public AudioClip splash;
    [Range(0f, 1f)] public float splashVolume = 0.9f;
    public AudioClip sting;
    [Tooltip("更多驚嚇音效，隨機挑一個")]
    public AudioClip[] stings;
    [Tooltip("每隻從水裡冒出來的鬼各自的叫聲（循環），不會全部都是同一個笑聲")]
    public AudioClip[] moans;
    private int lastSting = -1, lastMoan = -1;

    public int ActiveCount { get { return ghosts.Count; } }

    private readonly List<NextbotHybridChase> ghosts = new List<NextbotHybridChase>();
    private bool spawned;

    void Start()
    {
        if (chase == null) return;
        chase.PlayerCaught += Clear;
        chase.ChaseEnded += Clear;
    }

    void OnDestroy()
    {
        if (chase == null) return;
        chase.PlayerCaught -= Clear;
        chase.ChaseEnded -= Clear;
    }

    void Update()
    {
        if (chase == null || player == null || spawned || !chase.IsChaseRunning) return;
        if (!chase.nextbotGhost.gameObject.activeInHierarchy || !chase.nextbotGhost.IsChasing) return;  // 還在過場、鬼還沒開始追，或剛被抓到
        if (new Bounds(zoneCenter, zoneSize).Contains(player.position)) StartCoroutine(Spawn());
    }

    private IEnumerator Spawn()
    {
        spawned = true;
        yield return new WaitForSeconds(delay);
        if (!chase.nextbotGhost.IsChasing) { spawned = false; yield break; }
        AudioClip s = SfxPool.Pick(stings, sting, ref lastSting);
        if (s != null) AudioSource.PlayClipAtPoint(s, player.position + Vector3.up, 0.7f);

        for (int i = 0; i < spawnPoints.Length; i++)
        {
            if (!spawned || !chase.IsChaseRunning) yield break;
            StartCoroutine(Rise(spawnPoints[i]));
            yield return new WaitForSeconds(stagger);
        }
    }

    private IEnumerator Rise(Vector3 from)
    {
        NextbotHybridChase g = Instantiate(template, from, template.transform.rotation);
        g.name = "Nextbot_Ghost_Pool";
        g.waitForTrigger = true;
        g.speedScale = speedScale;
        g.maxTrailDistance = 0f;
        // 主鬼的輪流笑聲只給主鬼用；複製出來的鬼改回循環的低吟
        GhostVoice voice = g.GetComponent<GhostVoice>();
        if (voice != null) { if (voice.loopingLaugh != null) voice.loopingLaugh.loop = true; Destroy(voice); }
        AudioClip moan = SfxPool.Pick(moans, null, ref lastMoan);
        foreach (AudioSource a in g.GetComponentsInChildren<AudioSource>())
        {
            a.volume *= 0.6f;
            if (a.loop && moan != null) { a.clip = moan; a.pitch = Random.Range(0.8f, 1.1f); }
            else if (a.loop) a.pitch = Random.Range(0.85f, 1.15f);
        }
        g.gameObject.SetActive(true);
        foreach (AudioSource a in g.GetComponentsInChildren<AudioSource>())
            if (a.loop && a.clip != null) { a.time = Random.Range(0f, a.clip.length * 0.9f); if (!a.isPlaying) a.Play(); }
        ghosts.Add(g);

        if (splash != null) AudioSource.PlayClipAtPoint(splash, new Vector3(from.x, surfaceY, from.z), splashVolume);
        Vector3 to = new Vector3(from.x, surfaceY, from.z);
        for (float t = 0f; t < riseSeconds; t += Time.deltaTime)
        {
            if (g == null) yield break;
            g.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / riseSeconds));
            Vector3 face = player.position - g.transform.position; face.y = 0f;
            if (face.sqrMagnitude > 0.01f) g.transform.rotation = Quaternion.LookRotation(face);
            yield return null;
        }
        // 從玩家走過的路上找一個直直過得去的地方上岸，找不到就先浮在水面上等，不會穿過牆
        while (g != null && spawned && chase.IsChaseRunning && !g.StartChasingAlong(chase.ChasePath)) yield return new WaitForSeconds(0.25f);
    }

    // 被抓到或逃到終點：全部消失，下次進泳池再出現
    private void Clear()
    {
        StopAllCoroutines();
        foreach (NextbotHybridChase g in ghosts) if (g != null) Destroy(g.gameObject);
        ghosts.Clear();
        spawned = false;
    }
}
