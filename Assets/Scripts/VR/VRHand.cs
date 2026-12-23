using UnityEngine;

/// <summary>
/// 手碰到收集物時直接撿起，並讓手把震動。
/// 用範圍偵測而不是碰撞體，避免手被鬼或場景觸發器當成玩家。
/// </summary>
public class VRHand : MonoBehaviour
{
    [Tooltip("撿取範圍（公尺，會依玩家縮放換算）")]
    public float grabRadius = 0.15f;

    private readonly Collider[] hits = new Collider[16];

    void Update()
    {
        if (Time.timeScale == 0f) return;

        int n = Physics.OverlapSphereNonAlloc(transform.position, grabRadius * transform.lossyScale.x, hits,
                                              ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            CollectibleItem item = hits[i].GetComponentInParent<CollectibleItem>();
            if (item != null && item.Collect()) VRPlayerRig.Rumble(0.5f, 0.1f);
        }
    }
}
