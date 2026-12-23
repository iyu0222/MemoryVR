using System.Collections;
using UnityEngine;

/// <summary>被鬼抓到時，臉從黑暗中衝到眼前，加上叫聲和手把震動。不會強制轉動玩家的頭。</summary>
public class Jumpscare : MonoBehaviour
{
    public Camera viewCamera;
    public Renderer face;
    public AudioClip scream;
    [Tooltip("疊在叫聲下面的低音重擊，每次隨機挑一個，讓被抓的聲音不會每次都一樣")]
    public AudioClip[] hits;
    [Range(0f, 1f)] public float hitVolume = 0.7f;
    private int lastHit = -1;
    [Range(0f, 1f)] public float volume = 0.85f;
    [Tooltip("整段持續幾秒，結束後接黑屏")]
    public float duration = 0.8f;
    [Tooltip("衝到眼前花幾秒")]
    public float lungeSeconds = 0.16f;
    public float farDistance = 1.5f;
    public float nearDistance = 0.5f;
    public float shake = 0.012f;

    public bool Playing { get; private set; }

    void Awake() { face.enabled = false; }

    public IEnumerator Play()
    {
        Playing = true;
        Transform cam = viewCamera.transform;
        Vector3 dir = cam.forward;
        if (scream != null)
        {
            AudioSource s = GetComponent<AudioSource>();
            if (s == null) s = gameObject.AddComponent<AudioSource>();
            s.spatialBlend = 0f;
            s.pitch = Random.Range(0.9f, 1.1f);
            s.PlayOneShot(scream, volume);
            AudioClip hit = SfxPool.Pick(hits, null, ref lastHit);
            if (hit != null) s.PlayOneShot(hit, hitVolume);
        }
        if (VRPlayerRig.IsActive) VRPlayerRig.Rumble(0.9f, duration);

        face.enabled = true;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            // 臉慢半拍跟著視線，轉頭也躲不掉
            dir = Vector3.Slerp(dir, cam.forward, 8f * Time.deltaTime).normalized;
            float k = Mathf.Clamp01(t / lungeSeconds);
            float distance = Mathf.Lerp(farDistance, nearDistance, 1f - (1f - k) * (1f - k));
            Vector3 jitter = (cam.right * (Mathf.PerlinNoise(t * 30f, 0f) - 0.5f) + cam.up * (Mathf.PerlinNoise(0f, t * 30f) - 0.5f)) * 2f * shake * ComfortSettings.ShakeScale;
            face.transform.position = cam.position + dir * distance + jitter;
            face.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            yield return null;
        }
    }

    /// <summary>黑屏完全蓋住後再收起來，中間不會露出場景。</summary>
    public void Hide()
    {
        face.enabled = false;
        Playing = false;
    }
}
