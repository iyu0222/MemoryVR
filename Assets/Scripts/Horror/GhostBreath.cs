using UnityEngine;

/// <summary>讓平面的鬼看起來是活的：慢慢呼吸、偶爾抽動一下。掛在鬼的圖片上。</summary>
public class GhostBreath : MonoBehaviour
{
    [Range(0f, 0.15f)] public float breath = 0.05f;
    public float breathPerSecond = 0.9f;
    [Tooltip("平均幾秒抽動一次")]
    public float twitchEvery = 2.5f;
    [Range(0f, 20f)] public float twitchDegrees = 7f;

    /// <summary>貼著牆時圖片縮窄的比例（由追人的程式控制）</summary>
    [System.NonSerialized] public float widthScale = 1f;

    private Vector3 baseScale;
    private Quaternion baseRot;
    private float seed, twitchT = 1f, nextTwitch, twitchSign = 1f;

    void Awake()
    {
        baseScale = transform.localScale;
        baseRot = transform.localRotation;
        seed = Random.value * 10f;
    }

    void Update()
    {
        float t = Time.time + seed;
        float b = Mathf.Sin(t * Mathf.PI * 2f * breathPerSecond);
        // Unity 的 Plane 是 XZ 平面：x 是寬、z 是高
        transform.localScale = new Vector3(baseScale.x * widthScale * (1f - breath * 0.4f * b), baseScale.y, baseScale.z * (1f + breath * b));

        if (Time.time > nextTwitch)
        {
            nextTwitch = Time.time + twitchEvery * Random.Range(0.5f, 1.5f);
            twitchT = 0f;
            twitchSign = Random.value < 0.5f ? -1f : 1f;
        }
        twitchT += Time.deltaTime / 0.18f;
        float k = twitchT < 1f ? Mathf.Sin(twitchT * Mathf.PI) : 0f;
        transform.localRotation = baseRot * Quaternion.Euler(0f, k * twitchDegrees * twitchSign, 0f);
    }
}
