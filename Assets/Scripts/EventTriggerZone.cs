using UnityEngine;

public class EventTriggerZone : MonoBehaviour
{
    public enum TriggerType
    {
        StartPoint, // 起點觸發
        EndPoint,   // 終點觸發
        Ending      // 結局觸發
    }

    [Header("觸發設定")]
    public TriggerType triggerType = TriggerType.StartPoint;
    public ChaseEventManager eventManager;
    [Tooltip("玩家的 Tag 名稱（請確認玩家物件的 Tag 已設為 Player）")]
    public string playerTag = "Player";

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(playerTag))
        {
            if (eventManager == null)
            {
                Debug.LogError("請在 EventTriggerZone 中指定 Event Manager！");
                return;
            }

            if (triggerType == TriggerType.StartPoint)
            {
                eventManager.TriggerStartEvent();
            }
            else if (triggerType == TriggerType.EndPoint)
            {
                eventManager.TriggerEndEvent();
            }
            else if (triggerType == TriggerType.Ending)
            {
                // 鏡頭會站在這個觸發器的水平位置
                eventManager.TriggerEndingEvent(GetComponent<Collider>().bounds.center);
            }
        }
    }
}
