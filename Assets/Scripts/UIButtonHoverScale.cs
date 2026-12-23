using UnityEngine;
using UnityEngine.EventSystems;

public class UIButtonHoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [Header("縮放比例設定")]
    [Tooltip("滑鼠移入時的放大倍率")]
    public float hoverScale = 1.08f;
    [Tooltip("滑鼠按下時的縮小倍率")]
    public float clickScale = 0.94f;
    [Tooltip("縮放動畫的平滑速度")]
    public float smoothSpeed = 15f;

    private Vector3 initialScale;
    private Vector3 targetScale;
    private bool isHovering = false;

    void Awake()
    {
        // 記住按鈕原本的尺寸
        initialScale = transform.localScale;
        targetScale = initialScale;
    }

    void OnEnable()
    {
        // 每次 Panel 重新開啟時，確保按鈕恢復原始大小，不會卡在放大狀態
        isHovering = false;
        transform.localScale = initialScale;
        targetScale = initialScale;
    }

    void Update()
    {
        // 使用 unscaledDeltaTime，確保在 Time.timeScale = 0（暫停狀態）下依然能平滑縮放
        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.unscaledDeltaTime * smoothSpeed);
    }

    // 滑鼠移入
    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovering = true;
        targetScale = initialScale * hoverScale;
    }

    // 滑鼠移出
    public void OnPointerExit(PointerEventData eventData)
    {
        isHovering = false;
        targetScale = initialScale;
    }

    // 滑鼠按下
    public void OnPointerDown(PointerEventData eventData)
    {
        targetScale = initialScale * clickScale;
    }

    // 滑鼠放開
    public void OnPointerUp(PointerEventData eventData)
    {
        // 若放開時滑鼠還在按鈕上就回到移入放大狀態，否則恢復原狀
        targetScale = isHovering ? (initialScale * hoverScale) : initialScale;
    }
}
