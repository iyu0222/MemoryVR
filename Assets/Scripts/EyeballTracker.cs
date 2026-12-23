using UnityEngine;

public class EyeballTracker : MonoBehaviour
{
    [Header("追蹤目標設定")]
    [Tooltip("把玩家角色（或玩家攝影機）拖進這裡")]
    public Transform targetPlayer;

    [Tooltip("玩家高度偏移（例如把追蹤點從腳底抬高到玩家胸口或眼睛高度）")]
    public float targetHeightOffset = 1.2f;

    [Header("轉動速度與角度限制")]
    [Tooltip("眼球轉動跟隨的平滑速度")]
    public float turnSpeed = 6.0f;

    [Tooltip("最大轉動角度限制（防止眼球轉過頭翻白眼）")]
    [Range(10f, 85f)]
    public float maxLookAngle = 45.0f;

    [Header("Blender 模型軸向修正（若瞳孔沒對準玩家時調整）")]
    [Tooltip("若瞳孔朝上/下/側邊，可在此輸入 90 或 -90 修正")]
    public Vector3 modelRotationOffset = Vector3.zero;

    private Quaternion initialLocalRotation;
    private Renderer[] renderers;

    void Start()
    {
        renderers = GetComponentsInChildren<Renderer>();
        // 記住眼球一開始看著正前方的原始角度
        initialLocalRotation = transform.localRotation;
    }

    void LateUpdate()
    {
        if (targetPlayer == null) return;
        if (!AnyVisible()) return;   // 沒有任何攝影機看到時不用轉（眼睛房有近兩百顆）

        // 1. 計算玩家目標點（加上高度偏移，避免眼球一直盯著玩家腳底看）
        Vector3 targetPoint = targetPlayer.position + Vector3.up * targetHeightOffset;

        // 2. 計算從眼球指向玩家的方向向量
        Vector3 directionToPlayer = targetPoint - transform.position;
        if (directionToPlayer.sqrMagnitude < 0.001f) return;

        // 3. 算出理想的世界旋轉角度，並套用 Blender 模型軸向修正
        Quaternion lookRotation = Quaternion.LookRotation(directionToPlayer) * Quaternion.Euler(modelRotationOffset);

        // 4. 轉成相對於眼皮（父物件）的局部旋轉，方便限制轉動角度
        Quaternion targetLocalRotation = transform.parent != null
            ? Quaternion.Inverse(transform.parent.rotation) * lookRotation
            : lookRotation;

        // 5. 限制最大轉動角度（超出範圍時停在眼角極限，不會轉到背面去）
        float angleFromCenter = Quaternion.Angle(initialLocalRotation, targetLocalRotation);
        if (angleFromCenter > maxLookAngle)
        {
            targetLocalRotation = Quaternion.Slerp(initialLocalRotation, targetLocalRotation, maxLookAngle / angleFromCenter);
        }

        // 6. 平滑轉動眼球
        transform.localRotation = Quaternion.Slerp(transform.localRotation, targetLocalRotation, Time.deltaTime * turnSpeed);
    }

    private bool AnyVisible()
    {
        if (renderers == null || renderers.Length == 0) return true;
        foreach (Renderer r in renderers) if (r != null && r.isVisible) return true;
        return false;
    }
}
