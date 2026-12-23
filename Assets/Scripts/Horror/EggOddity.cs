using UnityEngine;

/// <summary>
/// 越後面的房間，蛋越不對勁：花廊的蛋會自己晃動；泳池的蛋有心跳，會趁玩家沒看時轉過臉來；
/// 後室的蛋會一直盯著玩家，靠近時還會往前傾。
/// </summary>
public class EggOddity : MonoBehaviour
{
    public enum Kind { Wobble, Heartbeat, Stare }

    public Kind kind;
    public Transform player;
    public Camera viewCamera;
    public AudioClip heartbeat;
    public float wakeDistance = 6f;

    private Vector3 baseScale;
    private Quaternion baseRotation;
    private float nextWobble, wobbleTime = 99f, seed, lean;
    private AudioSource source;

    void Start()
    {
        baseScale = transform.localScale;
        baseRotation = transform.rotation;
        seed = Random.value * 10f;
        if (kind == Kind.Wobble || heartbeat == null) return;

        source = gameObject.AddComponent<AudioSource>();
        source.clip = heartbeat;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 0.8f;
        source.maxDistance = wakeDistance + 2f;
        source.volume = kind == Kind.Stare ? 0.75f : 0.5f;
        source.pitch = kind == Kind.Stare ? 0.85f : 1f;
    }

    void Update()
    {
        if (player == null) return;
        float distance = Vector3.Distance(player.position, transform.position);

        if (source != null)
        {
            bool near = distance < source.maxDistance;
            if (near && !source.isPlaying) source.Play();
            else if (!near && source.isPlaying) source.Pause();
        }

        if (kind == Kind.Wobble) Wobble(distance < wakeDistance);
        else
        {
            Beat(distance);
            FacePlayer(distance);
        }
    }

    // 偶爾自己晃一下，像裡面有東西
    private void Wobble(bool awake)
    {
        if (awake && Time.time > nextWobble)
        {
            wobbleTime = 0f;
            nextWobble = Time.time + Random.Range(2.5f, 5f);
        }
        wobbleTime += Time.deltaTime;
        float angle = wobbleTime < 1f ? Mathf.Sin(wobbleTime * 28f) * 9f * (1f - wobbleTime) : 0f;
        transform.rotation = baseRotation * Quaternion.Euler(0f, 0f, angle);
    }

    // 兩段式心跳，越靠近跳得越明顯
    private void Beat(float distance)
    {
        float t = Mathf.Repeat(Time.time * 1.1f + seed, 1f);
        float beat = Mathf.Exp(-240f * (t - 0.12f) * (t - 0.12f)) + 0.6f * Mathf.Exp(-240f * (t - 0.36f) * (t - 0.36f));
        float amount = Mathf.Lerp(0.08f, 0.02f, distance / wakeDistance) * beat;
        transform.localScale = Vector3.Scale(baseScale, new Vector3(1f + amount, 1f + amount * 0.4f, 1f + amount));
    }

    // 蛋的臉在 Z 軸正向
    private void FacePlayer(float distance)
    {
        Vector3 to = player.position - transform.position;
        to.y = 0f;
        if (distance > wakeDistance * 2f || to.sqrMagnitude < 0.01f) return;

        bool watched = viewCamera != null && Vector3.Angle(viewCamera.transform.forward, transform.position - viewCamera.transform.position) < 60f;
        float targetYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        float yaw = transform.eulerAngles.y;
        if (!watched) yaw = targetYaw;                                      // 回頭時已經面向你
        else if (kind == Kind.Stare) yaw = Mathf.MoveTowardsAngle(yaw, targetYaw, 55f * Time.deltaTime); // 直接在眼前慢慢轉過來

        float wantLean = kind == Kind.Stare && distance < 3f ? 14f : 0f;
        lean = Mathf.MoveTowards(lean, wantLean, 10f * Time.deltaTime);
        transform.rotation = Quaternion.Euler(lean, yaw, 0f);
    }
}
