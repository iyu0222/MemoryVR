using UnityEngine;

public class StageBarrierTrigger : MonoBehaviour
{
    private LevelCollectManager manager;
    private int stageIndex;
    private bool hasTriggered = false;

    public void Initialize(LevelCollectManager collectManager, int index)
    {
        manager = collectManager;
        stageIndex = index;
    }

    // 3D 專案觸發判定
    private void OnTriggerEnter(Collider other)
    {
        if (hasTriggered || manager == null) return;

        if (other.CompareTag(manager.playerTag))
        {
            hasTriggered = true;
            manager.OnPlayerEnterNextRoom(stageIndex);
        }
    }

    // 2D 專案觸發判定
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasTriggered || manager == null) return;

        if (other.CompareTag(manager.playerTag))
        {
            hasTriggered = true;
            manager.OnPlayerEnterNextRoom(stageIndex);
        }
    }
}
