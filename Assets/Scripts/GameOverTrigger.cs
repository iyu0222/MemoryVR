using UnityEngine;

public class GameOverTrigger : MonoBehaviour
{
    [Tooltip("玩家的 Tag 名稱，預設為 Player")]
    public string playerTag = "Player";

    private bool hasTriggered = false;

    // 情況 1：如果物件的 Collider 有勾選 "Is Trigger"（適合終點線、感應區）
    private void OnTriggerEnter(Collider other)
    {
        if (!hasTriggered && other.CompareTag(playerTag))
        {
            TriggerEnd();
        }
    }

    // 情況 2：如果物件是實體碰撞，沒有勾選 "Is Trigger"（適合追逐的鬼、障礙物）
    private void OnCollisionEnter(Collision collision)
    {
        if (!hasTriggered && collision.gameObject.CompareTag(playerTag))
        {
            TriggerEnd();
        }
    }

    private void TriggerEnd()
    {
        hasTriggered = true; // 防止重複觸發

        GameFlowManager manager = FindFirstObjectByType<GameFlowManager>();
        if (manager != null)
        {
            manager.TriggerGameOver();
        }
        else
        {
            Debug.LogWarning("場景中找不到 GameFlowManager！");
        }
    }
}
